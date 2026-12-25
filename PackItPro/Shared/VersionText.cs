// PackItPro/Shared/VersionText.cs
// Also compiled into StubInstaller, in its own namespace so that the tests can use both.
using System;
using System.Linq;

#if STUB
namespace StubInstaller.Shared
#else
namespace PackItPro.Shared
#endif
{
    internal static class VersionText
    {
        /// <summary>Compares "26.06" and "26.06.00.0" number by number (equal). Null when one of them is not made of numbers and dots only.</summary>
        public static int? Compare(string? a, string? b)
        {
            if (Parse(a) is not { } x || Parse(b) is not { } y) return null;
            for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
            {
                int c = (i < x.Length ? x[i] : 0).CompareTo(i < y.Length ? y[i] : 0);
                if (c != 0) return c;
            }
            return 0;
        }

        private static ulong[]? Parse(string? text)
        {
            var parts = (text ?? "").Trim().Split('.').Select(p => ulong.TryParse(p, System.Globalization.NumberStyles.None, null, out ulong n) ? n : (ulong?)null).ToArray();
            return parts.Any(p => p == null) ? null : parts.Select(p => p!.Value).ToArray();
        }
    }
}
