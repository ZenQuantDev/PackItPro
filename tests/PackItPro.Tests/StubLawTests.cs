using System.IO.Compression;
using System.Text.RegularExpressions;
using PackItPro.Services;
using ManifestFile = StubInstaller.ManifestFile;
using PackageManifest = StubInstaller.PackageManifest;
using StubInstaller.Core;

namespace PackItPro.Tests;

/// <summary>Rules of StubInstaller, checked for whole ranges of input. The reasons are in docs/TESTING.md.</summary>
public class StubLawTests
{
    /// <summary>Size = installer + ZIP + 50. Unpacking is the reverse of packing, and no single changed, missing or extra byte behind the installer gets through.</summary>
    [Fact]
    public void Every_changed_byte_of_a_package_is_noticed()
    {
        var random = new Random(1);
        string dir = TestHome.NewDir(), stub = Path.Combine(dir, "stub"), zip = Path.Combine(dir, "zip"), exe = Path.Combine(dir, "x.exe");
        var content = random.Bytes(100);
        File.WriteAllBytes(stub, random.Bytes(10 << 20)); // the smallest the packager takes
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        using (var entry = archive.CreateEntry("a.bin").Open()) entry.Write(content);

        ResourceInjector.InjectPayload(stub, zip, exe);
        var package = File.ReadAllBytes(exe);
        int start = 10 << 20;
        Assert.Equal(start + new FileInfo(zip).Length + 50, package.Length);
        Assert.True(package.AsSpan(0, start).SequenceEqual(File.ReadAllBytes(stub)));

        void Refused(string what) => Assert.True(Record.Exception(() => PayloadExtractor.ExtractAndDecompressPayload(exe)) is InvalidOperationException, what);
        void Write(long at, params ReadOnlySpan<byte> bytes)
        {
            using var file = new FileStream(exe, FileMode.Open, FileAccess.Write);
            file.Position = at;
            file.Write(bytes);
        }
        void Resize(long length)
        {
            using var file = new FileStream(exe, FileMode.Open, FileAccess.Write);
            file.SetLength(length);
        }

        for (int at = start; at < package.Length; at++)
        {
            Write(at, (byte)(package[at] ^ random.Next(1, 256)));
            Refused($"byte {at - start} of {package.Length - start}");
            Write(at, package[at]);
        }
        foreach (int change in Enumerable.Range(-60, 121).Where(n => n != 0))
        {
            Resize(package.Length + change);
            Refused($"{change} bytes");
            Resize(package.Length);
            Write(package.Length - 60, package.AsSpan(package.Length - 60));
        }

        var extracted = PayloadExtractor.ExtractAndDecompressPayload(exe); // all changes were taken back
        try { Assert.Equal(content, File.ReadAllBytes(Path.Combine(extracted, "a.bin"))); }
        finally { Directory.Delete(extracted, true); }
    }

    /// <summary>A window on a file behaves like a copy of that part, wherever somebody jumps and however much is read.</summary>
    [Fact]
    public void The_window_on_the_payload_equals_a_copy_of_it() => Law.ForRandom(300, random =>
    {
        var all = random.Bytes(random.Next(1, 200));
        int start = random.Next(all.Length), length = random.Next(all.Length - start + 1);
        var window = new SubStream(new MemoryStream(all) { Position = start }, length);
        var copy = new MemoryStream(all[start..(start + length)]);
        Assert.Equal(copy.Length, window.Length);
        for (int step = 0; step < 40; step++)
        {
            if (random.Next(2) == 0)
            {
                int to = random.Next(length + 1); // the same place, said in three ways
                var origin = random.Pick(Enum.GetValues<SeekOrigin>());
                long offset = origin switch { SeekOrigin.Begin => to, SeekOrigin.Current => to - copy.Position, _ => to - length };
                Assert.Equal(copy.Seek(offset, origin), window.Seek(offset, origin));
            }
            byte[] a = new byte[random.Next(60)], b = new byte[a.Length];
            Assert.Equal(copy.Read(a, 0, a.Length), window.Read(b, 0, b.Length));
            Assert.Equal(a, b);
            Assert.Equal(copy.Position, window.Position);
        }
        Assert.Equal((0L, (long)length), (window.Seek(-1000, SeekOrigin.Begin), window.Seek(1000, SeekOrigin.End))); // never outside
    });

    /// <summary>Both programs get the same number for the same files in any order, and another one after any change.</summary>
    [Fact]
    public void Both_programs_hash_the_files_alike() => Law.ForRandom(60, random =>
    {
        var dir = TestHome.NewDir();
        var names = Enumerable.Range(0, random.Next(2, 7)).Select(i => $"{random.Text("aZй _-", 6)}{i}.exe").ToArray();
        foreach (var name in names) File.WriteAllBytes(Path.Combine(dir, name), random.Bytes(random.Next(1, 50)));
        File.WriteAllText(Path.Combine(dir, "packitmeta.json"), "holds the number itself, so it does not count");

        string Installer() => Convert.ToHexString(IntegrityChecker.ComputeDirectoryHash(dir));
        string Packager()
        {
            var files = Directory.GetFiles(dir);
            random.Shuffle(files);
            return Convert.ToHexString(FileHasher.ComputeFileListHash(files, Path.Combine(dir, "packitmeta.json")));
        }

        HashSet<string> seen = [Installer()];
        string one = Path.Combine(dir, names[0]), two = Path.Combine(dir, names[1]);
        foreach (var change in new Action[]
        {
            () => { var bytes = File.ReadAllBytes(one); bytes[random.Next(bytes.Length)] ^= (byte)random.Next(1, 256); File.WriteAllBytes(one, bytes); },
            () => File.AppendAllText(one, "\0"),
            () => { File.Move(one, one + "x"); File.Move(two, one); File.Move(one + "x", two); }, // the same contents under swapped names
            () => File.Move(one, one + ".exe"),
            () => File.WriteAllText(Path.Combine(dir, "new.exe"), ""),
            () => File.Delete(two),
        })
        {
            Assert.Equal(Installer(), Packager());
            change();
            Assert.True(seen.Add(Installer()), "a change was not noticed");
        }
        Assert.Equal(Installer(), Packager());
    });

    /// <summary>Allowed is exactly what ends below the folder. The path is walked by hand here, one part after the other.</summary>
    [Fact]
    public void No_name_leads_out_of_the_package_folder()
    {
        string dir = TestHome.NewDir(), own = Path.GetFileName(dir);
        var folder = dir.Split('\\');
        int inside = 0;
        Law.ForRandom(3000, random =>
        {
            var parts = Enumerable.Range(0, random.Next(1, 7)).Select(_ => random.Pick("..", "..", ".", "a", "b c.exe", "й", own, own + "x")).ToArray();
            var walked = folder.ToList();
            foreach (var part in parts)
                if (part == "..") walked.RemoveAt(walked.Count - 1);
                else if (part != ".") walked.Add(part);
            bool allowed = walked.Count > folder.Length && walked.Take(folder.Length).SequenceEqual(folder);

            string name = parts.Aggregate((a, b) => a + random.Pick("\\", "/") + b);
            Assert.True(allowed == InstallerRunner.TryResolveSafePath(dir, name, out string path, out _), name);
            if (!allowed) return;
            inside++;
            Assert.Equal(string.Join('\\', walked), path);
        });
        Assert.InRange(inside, 300, 2700); // both answers were really tried
    }

    /// <summary>All command lines of up to five words. The rule as one pattern: (quiet | log file | own-switch anything)*.</summary>
    [Fact]
    public void Exactly_the_documented_command_lines_are_accepted()
    {
        var words = new Dictionary<char, string> { ['q'] = "/quiet", ['l'] = "-LOG", ['f'] = "a b.log", ['t'] = "--temp-dir", ['x'] = "/quite" };
        IEnumerable<string> lines = [""];
        for (int length = 0; length <= 5; length++, lines = lines.SelectMany(line => words.Keys.Select(word => line + word)).ToList())
            foreach (var line in lines)
            {
                var steps = Regex.Matches(line, @"\G(?:q|lf|t.)").Select(m => m.Value).ToList();
                var expected = string.Concat(steps) == line ? new StubOptions(steps.Contains("q"), steps.Contains("lf") ? "a b.log" : null) : null;
                Assert.True(expected == StubOptions.Parse([.. line.Select(c => words[c])]), line);
            }
    }

    /// <summary>Everything but the listed codes is a failure, for every kind of installer.</summary>
    [Fact]
    public void Only_the_listed_exit_codes_are_a_success()
    {
        foreach (var type in new[] { "msi", "msp", "msix", "inno", "nsis", "squirrel", "burn", "vcredist", "vcredist-ms", "exe", "file" })
        {
            HashSet<int> expected = [0, 1641, 3010, .. type switch { "vcredist" => [8, 1638], "burn" or "vcredist-ms" => [1638], _ => Array.Empty<int>() }];
            foreach (int code in Enumerable.Range(-70_000, 140_000).Append(int.MinValue).Append(int.MaxValue))
                if (expected.Contains(code) != ExitCodeClassifier.IsSuccess(ExitCodeClassifier.Classify(code, type))) Assert.Fail($"{type} {code}");
        }
    }

    /// <summary>Twice the size and 512 MB are enough; two MB less are not. (The program counts in whole MB.)</summary>
    [Fact]
    public void The_disk_check_changes_its_mind_at_one_size() => Law.ForRandom(500, random =>
    {
        const long mb = 1 << 20;
        long size = 50 * mb + random.NextInt64(1L << random.Next(20, 43)), enough = 2 * size + 512 * mb;
        Exception? Check(long free) => Record.Exception(() => PrerequisiteChecker.CheckDiskSpace(@"C:\", size, _ => { }, free));
        Assert.Null(Check(enough));
        Assert.Null(Check(enough + random.NextInt64(1L << 45)));
        Assert.IsType<IOException>(Check(enough - 2 * mb));
        Assert.IsType<IOException>(Check(random.NextInt64(enough - 2 * mb)));
    });

    /// <summary>
    /// All 216 packages of three apps that each work, need a restart or fail, with and without "must work". Expected: the apps run in
    /// order up to the first "must work" app that fails, and the result counts exactly those.
    /// </summary>
    [Fact]
    public async Task Every_mix_of_results_is_counted_right()
    {
        var dir = TestHome.NewDir();
        var codes = new[] { 0, 3010, 5 };
        foreach (int code in codes) TestHome.File(dir, $"{code}.bat", $"@exit /b {code}");
        await Parallel.ForEachAsync(Enumerable.Range(0, 6 * 6 * 6), async (mix, _) =>
        {
            var apps = new[] { mix % 6, mix / 6 % 6, mix / 36 }.Select((n, i) => new ManifestFile
            {
                Name = $"{codes[n % 3]}.bat", InstallType = "file", InstallOrder = i, TimeoutMinutes = 1, MustWork = n >= 3,
            }).ToList();
            int stop = apps.FindIndex(a => a.Name == "5.bat" && a.MustWork == true);
            var expected = stop < 0 ? apps : apps.Take(stop + 1).ToList();

            List<ManifestFile> ran = [];
            var result = await InstallRun.RunAsync(new PackageManifest { Files = apps }, dir, apps, null, app => ran.Add(app.File), default, (_, _) => false);
            Assert.Equal(expected, ran);
            Assert.Equal(new RunResult(expected.Count, expected.Count(a => a.Name == "5.bat"), false, expected.Any(a => a.Name == "3010.bat"),
                expected.Count < 3 ? apps[stop] : null), result);
        });
    }
}
