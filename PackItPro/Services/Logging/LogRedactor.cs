// PackItPro/Services/Logging/LogRedactor.cs
using System;
using System.Text.RegularExpressions;

namespace PackItPro.Services.Logging;

/// <summary>Takes keys and the user's name out of text that ends up in logs and crash reports, which people attach to bug reports.</summary>
internal static class LogRedactor
{
    private static readonly string UserProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    // Credentials in the query of an address.
    private static readonly Regex QueryCredential = new(
        @"([?&](?:key|api_?key|token|access_token|secret|password)=)[^&#\s""']+",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static string? _apiKey;

    /// <summary>
    /// The VirusTotal key. It has to be known here: it looks exactly like a SHA-256 hash, and hashes must stay readable.
    /// A deleted key stays hidden until the app closes.
    /// </summary>
    public static void HideApiKey(string? key)
    {
        if (!string.IsNullOrWhiteSpace(key)) _apiKey = key.Trim();
    }

    public static string Redact(string text)
    {
        if (_apiKey is { } key) text = text.Replace(key, "[REDACTED_API_KEY]", StringComparison.OrdinalIgnoreCase);
        if (text.Contains('=')) text = QueryCredential.Replace(text, "$1[REDACTED]");
        if (UserProfile.Length > 0) text = text.Replace(UserProfile, "%UserProfile%", StringComparison.OrdinalIgnoreCase);
        return text;
    }
}
