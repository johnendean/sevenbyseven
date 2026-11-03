using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SevenBySeven.Modules.Catalogue;
using SevenBySeven.Modules.Catalogue.Domain;
using SevenBySeven.Modules.Identification.Contracts;

namespace SevenBySeven.Modules.Identification.Discogs;

internal sealed class DiscogsCatalogue(
    HttpClient http,
    IOptions<DiscogsOptions> options,
    ILogger<DiscogsCatalogue> logger) : IDiscogsCatalogue, ICatalogueSource
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly DiscogsOptions _options = options.Value;

    public async Task<DiscogsSearch> SearchAsync(
        DiscogsQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.IsEmpty)
        {
            return DiscogsSearch.Found([]);
        }

        if (!_options.IsConfigured)
        {
            logger.LogWarning("No Discogs token is configured, so no search was attempted.");
            return DiscogsSearch.Failure;
        }

        var uri = BuildSearchUri(query, _options.CandidatesPerSearch);

        HttpResponseMessage response;
        try
        {
            response = await http.GetAsync(uri, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "The Discogs search request failed.");
            return DiscogsSearch.Failure;
        }

        using (response)
        {
            if (response.StatusCode is HttpStatusCode.TooManyRequests)
            {
                // The resilience handler already retried; arriving here means Discogs is
                // still refusing, so report nothing rather than block the user.
                logger.LogWarning("Discogs is rate limiting us despite the local limiter.");
                return DiscogsSearch.Failure;
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogError("Discogs search returned {Status}.", (int)response.StatusCode);
                return DiscogsSearch.Failure;
            }

            var payload = await response.Content.ReadFromJsonAsync<DiscogsSearchResponse>(Json, cancellationToken);

            return DiscogsSearch.Found(payload?.Results is { Count: > 0 } results
                ? [.. results.Select(ToCandidate)]
                : []);
        }
    }

    public async Task<Release?> FetchAsync(
        int discogsReleaseId,
        CancellationToken cancellationToken = default)
    {
        var (detail, _) = await FetchDetailAsync(discogsReleaseId, cancellationToken);

        return detail is null ? null : DiscogsReleaseMapper.ToRelease(detail);
    }

    public async Task<DiscogsSearch> LookUpAsync(
        int discogsReleaseId,
        CancellationToken cancellationToken = default)
    {
        var (detail, failed) = await FetchDetailAsync(discogsReleaseId, cancellationToken);

        if (failed)
        {
            return DiscogsSearch.Failure;
        }

        return DiscogsSearch.Found(detail is null ? [] : [DiscogsReleaseMapper.ToCandidate(detail)]);
    }

    /// <summary>
    /// One release in full. No detail and not failed means Discogs answered that it has no
    /// such release; failed means it was not really asked.
    /// </summary>
    private async Task<(DiscogsReleaseDetail? Detail, bool Failed)> FetchDetailAsync(
        int discogsReleaseId,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(discogsReleaseId);

        if (!_options.IsConfigured)
        {
            logger.LogWarning("No Discogs token is configured, so release {DiscogsReleaseId} cannot be fetched.",
                discogsReleaseId);

            return (null, true);
        }

        HttpResponseMessage response;
        try
        {
            response = await http.GetAsync($"releases/{discogsReleaseId}", cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Fetching Discogs release {DiscogsReleaseId} failed.", discogsReleaseId);
            return (null, true);
        }

        using (response)
        {
            if (response.StatusCode is HttpStatusCode.NotFound)
            {
                // From a confirmation, the candidate came from Discogs moments ago, so the
                // release was deleted or merged since. From a release I named, I named one
                // that is not there.
                logger.LogWarning("Discogs has no release {DiscogsReleaseId}.", discogsReleaseId);
                return (null, false);
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogError(
                    "Fetching Discogs release {DiscogsReleaseId} returned {Status}.",
                    discogsReleaseId,
                    (int)response.StatusCode);

                return (null, true);
            }

            DiscogsReleaseDetail? detail;
            try
            {
                detail = await response.Content.ReadFromJsonAsync<DiscogsReleaseDetail>(Json, cancellationToken);
            }
            catch (JsonException ex)
            {
                logger.LogError(ex, "Discogs release {DiscogsReleaseId} could not be read.", discogsReleaseId);
                return (null, true);
            }

            return detail is null or { Id: <= 0 } ? (null, true) : (detail, false);
        }
    }

    internal static string BuildSearchUri(DiscogsQuery query, int perPage)
    {
        var parameters = new List<KeyValuePair<string, string>>
        {
            new("type", "release"),
            // Vinyl only: this catalogues records, and the CD pressing is never the answer.
            new("format", FormatTerm(query.Format)),
            new("per_page", perPage.ToString()),
        };

        void Add(string name, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                parameters.Add(new KeyValuePair<string, string>(name, value.Trim()));
            }
        }

        Add("barcode", query.Barcode);
        Add("catno", query.CatalogueNumber);
        Add("label", query.LabelName);
        Add("artist", query.ArtistName);
        Add("release_title", query.Title);

        if (query.Year is { } year)
        {
            Add("year", year.ToString());
        }

        var encoded = string.Join('&', parameters.Select(p =>
            $"{Uri.EscapeDataString(p.Key)}={Uri.EscapeDataString(p.Value)}"));

        return $"database/search?{encoded}";
    }

    /// <summary>
    /// Discogs matches <c>format</c> against a release's format name and its descriptions
    /// both, and takes several terms in one comma-separated value; a second
    /// <c>format</c> parameter is ignored. A bare size such as <c>7"</c> also catches
    /// reel-to-reel tape at "7 ½ ips", so every term keeps Vinyl in front of it.
    /// </summary>
    internal static string FormatTerm(Format format) => format switch
    {
        Format.SevenInch => "Vinyl, 7\"",
        Format.LP => "Vinyl, LP",
        Format.TwelveInch => "Vinyl, 12\"",
        Format.TenInch => "Vinyl, 10\"",
        _ => "Vinyl",
    };

    private static MatchCandidate ToCandidate(DiscogsSearchResult result)
    {
        var (artist, title) = SplitTitle(result.Title);

        return new MatchCandidate(
            DiscogsReleaseId: result.Id,
            Title: title,
            ArtistName: DiscogsReleaseMapper.WithoutDisambiguator(artist),
            LabelName: result.Labels?.FirstOrDefault(),
            CatalogueNumber: result.CatalogueNumber,
            Country: result.Country,
            Year: ParseYear(result.Year),
            FormatDescription: result.Formats is { Count: > 0 } f ? string.Join(", ", f) : null,
            ThumbnailUrl: string.IsNullOrWhiteSpace(result.Thumb) ? null : result.Thumb,
            DiscogsMasterId: result.MasterId);
    }

    /// <summary>
    /// Discogs packs artist and title into one string separated by " - ". Titles contain
    /// hyphens too, so only the first separator counts.
    /// </summary>
    internal static (string Artist, string Title) SplitTitle(string? combined)
    {
        if (string.IsNullOrWhiteSpace(combined))
        {
            return (string.Empty, string.Empty);
        }

        var separator = combined.IndexOf(" - ", StringComparison.Ordinal);

        return separator < 0
            ? (string.Empty, combined.Trim())
            : (combined[..separator].Trim(), combined[(separator + 3)..].Trim());
    }

    /// <summary>Discogs years arrive as strings and are sometimes blank or partial.</summary>
    internal static int? ParseYear(string? year) =>
        int.TryParse(year, out var parsed) && DiscogsReleaseMapper.IsPlausibleYear(parsed) ? parsed : null;
}
