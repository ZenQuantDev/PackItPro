using Xunit.Sdk;

namespace PackItPro.Tests;

/// <summary>For rules that must hold for every input. The seeds are fixed, so every run tests the same cases.</summary>
internal static class Law
{
    public static void ForRandom(int cases, Action<Random> law)
    {
        for (int seed = 0; seed < cases; seed++)
        {
            try { law(new Random(seed)); }
            catch (Exception ex) { throw new XunitException($"Broken with new Random({seed}): {ex.Message}", ex); }
        }
    }

    public static T Pick<T>(this Random random, params T[] from) => from[random.Next(from.Length)];

    public static string Text(this Random random, string characters, int maxLength) =>
        new([.. Enumerable.Range(0, random.Next(maxLength + 1)).Select(_ => characters[random.Next(characters.Length)])]);

    public static byte[] Bytes(this Random random, int length)
    {
        var bytes = new byte[length];
        random.NextBytes(bytes);
        return bytes;
    }
}
