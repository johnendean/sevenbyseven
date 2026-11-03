using System.Text.RegularExpressions;

namespace SevenBySeven.Modules.Identification.Contracts;

/// <summary>
/// A Discogs release as I might paste it: its page's address, the number alone, or the
/// "[r12345]" Discogs writes in its own text. A master's address is not one: a Master is the
/// album, and the question is which pressing.
/// </summary>
public static partial class DiscogsLink
{
    public static bool TryParseReleaseId(string? text, out int discogsReleaseId)
    {
        discogsReleaseId = 0;

        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var trimmed = text.Trim();
        var match = Bare().Match(trimmed);

        // An address copied without its scheme still names the page.
        var address = trimmed.Contains("://", StringComparison.Ordinal) ? trimmed : $"https://{trimmed}";

        if (!match.Success && Uri.TryCreate(address, UriKind.Absolute, out var uri)
            && (uri.Host.Equals("discogs.com", StringComparison.OrdinalIgnoreCase)
                || uri.Host.EndsWith(".discogs.com", StringComparison.OrdinalIgnoreCase)))
        {
            match = ReleasePath().Match(uri.AbsolutePath);
        }

        return match.Success
            && int.TryParse(match.Groups["id"].Value, out discogsReleaseId)
            && discogsReleaseId > 0;
    }

    [GeneratedRegex(@"^\[?r?(?<id>\d{1,9})\]?$", RegexOptions.IgnoreCase)]
    private static partial Regex Bare();

    // "/release/12345-Artist-Title", and the same under a language or the marketplace:
    // "/fr/release/12345", "/sell/release/12345".
    [GeneratedRegex(@"/release/(?<id>\d{1,9})(?:-|/|$)", RegexOptions.IgnoreCase)]
    private static partial Regex ReleasePath();
}
