// StubInstaller/Core/ThisPc.cs
using System;
using System.Runtime.InteropServices;

namespace StubInstaller.Core
{
    /// <summary>What the packager can limit an app to. The processor is the real one, also while this x64 program runs on an ARM64 PC.</summary>
    internal record ThisPc(bool Arm64, int WindowsBuild)
    {
        private const int Windows11 = 22000;

        public static readonly ThisPc Current = new(RuntimeInformation.OSArchitecture == Architecture.Arm64, Environment.OSVersion.Version.Build);

        /// <summary>Why the app is not for this PC, in English; null when it is. Its translation is in Russian.cs.</summary>
        public string? WhyNot(ManifestFile file) =>
            file.OnlyFor is { } processor && processor != (Arm64 ? "arm64" : "x64") ? (processor == "arm64" ? "Only for ARM64 PCs" : "Only for x64 PCs")
            : file.NeedsWindows11 == true && WindowsBuild < Windows11 ? "Needs Windows 11" : null;
    }
}
