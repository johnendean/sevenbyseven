using SevenBySeven.Modules.Identification.Contracts;

namespace SevenBySeven.Web.Identification;

/// <summary>
/// The details of a Scan as a page shows them for correcting, so Discogs can be searched again
/// on what I know rather than what was read. Bound fields need setters, which
/// <see cref="SleeveDetails"/> does not have. A Discogs link, when I give one, names the
/// release outright and the details only ride along.
/// </summary>
public sealed class SearchForm
{
    public string? Barcode { get; set; }

    public string? ArtistName { get; set; }

    public string? Title { get; set; }

    public string? LabelName { get; set; }

    public string? CatalogueNumber { get; set; }

    public int? Year { get; set; }

    /// <summary>A Discogs release page's address, or its number, pasted in.</summary>
    public string? DiscogsLink { get; set; }

    /// <summary>Filled in from what the last search was made on, so I correct it rather than retype it.</summary>
    public static SearchForm For(SleeveDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);

        return new SearchForm
        {
            Barcode = details.Barcode,
            ArtistName = details.ArtistName,
            Title = details.Title,
            LabelName = details.LabelName,
            CatalogueNumber = details.CatalogueNumber,
            Year = details.Year,
        };
    }

    public SleeveDetails ToDetails() => new()
    {
        Barcode = Tidy(Barcode),
        ArtistName = Tidy(ArtistName),
        Title = Tidy(Title),
        LabelName = Tidy(LabelName),
        CatalogueNumber = Tidy(CatalogueNumber),
        Year = Year,
    };

    /// <summary>
    /// The search to make, or null when there is nothing it could be made on, or a link was
    /// given that names no Discogs release. Then <paramref name="problem"/> says which.
    /// </summary>
    public SearchAgainRequest? ToRequest(out string? problem)
    {
        var details = ToDetails();
        problem = null;

        if (Tidy(DiscogsLink) is { } link)
        {
            if (Modules.Identification.Contracts.DiscogsLink.TryParseReleaseId(link, out var discogsReleaseId))
            {
                return new SearchAgainRequest(details, discogsReleaseId);
            }

            problem = "That isn't a Discogs release. Paste the address of the release's page, or its number.";
            return null;
        }

        if (details.IsEmpty)
        {
            problem = "Give a barcode, a catalogue number, or an artist or title to search on. A label alone is too broad.";
            return null;
        }

        return new SearchAgainRequest(details);
    }

    private static string? Tidy(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
