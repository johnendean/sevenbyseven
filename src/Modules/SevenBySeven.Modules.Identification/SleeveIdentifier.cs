using Microsoft.Extensions.Logging;
using SevenBySeven.Modules.Identification.Barcodes;
using SevenBySeven.Modules.Identification.Contracts;
using SevenBySeven.Modules.Identification.Discogs;
using SevenBySeven.Modules.Identification.Vision;

namespace SevenBySeven.Modules.Identification;

/// <summary>
/// The pipeline from docs/adr/0002: decode a barcode when there is one, otherwise read
/// the sleeve and search on whatever was legible. Each step is tried only when the one
/// before it produced nothing, so the cheapest and most exact evidence wins.
/// </summary>
internal sealed class SleeveIdentifier(
    IBarcodeScanner barcodes,
    ISleeveReader sleeves,
    IDiscogsCatalogue catalogue,
    ILogger<SleeveIdentifier> logger) : ISleeveIdentifier
{
    public async Task<IdentificationResult> IdentifyAsync(
        ReadOnlyMemory<byte> image,
        string contentType,
        Format format = Format.Vinyl,
        CancellationToken cancellationToken = default)
    {
        if (image.IsEmpty)
        {
            return IdentificationResult.Nothing();
        }

        var searches = new Searches(catalogue, cancellationToken);

        // 1. A barcode is exact. Free to attempt, and decisive when it works.
        if (barcodes.TryRead(image) is { } barcode)
        {
            logger.LogInformation("Read barcode {Barcode} from the sleeve.", barcode);

            var byBarcode = await searches.RunAsync(new DiscogsQuery { Barcode = barcode });
            if (byBarcode.Candidates.Count > 0)
            {
                var found = new SleeveDetails { Barcode = barcode };
                return new IdentificationResult(byBarcode.Candidates, found, IdentificationRoute.Barcode);
            }

            logger.LogInformation("Barcode {Barcode} matched nothing; falling back to reading the sleeve.", barcode);
        }

        // 2. Read whatever is printed and search on that.
        SleeveDetails details;

        try
        {
            details = await sleeves.ReadAsync(image, contentType, cancellationToken);
        }
        catch (SleeveReadException ex)
        {
            // The reader has already logged it. What reaches the caller is the reason, so
            // it can say what went wrong rather than blame the photograph.
            return IdentificationResult.Nothing() with { SearchFailed = searches.Failed, ReadFailure = ex.Message };
        }

        if (details.IsEmpty)
        {
            logger.LogInformation("Nothing legible was read from the sleeve.");
        }

        return await SearchOnAsync(searches, details, format);
    }

    public async Task<IdentificationResult> SearchAgainAsync(
        SearchAgainRequest request,
        Format format = Format.Vinyl,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var searches = new Searches(catalogue, cancellationToken);

        if (request.DiscogsReleaseId is not { } discogsReleaseId)
        {
            return await SearchOnAsync(searches, request.Details, format);
        }

        // Named outright, so there is nothing to narrow or fall back from: it is this one or
        // nothing. The details ride along so they are still there if it is the wrong one.
        var named = await catalogue.LookUpAsync(discogsReleaseId, cancellationToken);

        return named.Candidates.Count > 0
            ? new IdentificationResult(named.Candidates, request.Details, IdentificationRoute.DiscogsRelease)
            : IdentificationResult.Nothing(request.Details) with { SearchFailed = named.Failed };
    }

    /// <summary>
    /// Searches on what is known of a sleeve, strongest evidence first, whether it was read off
    /// a photograph or typed in by me.
    /// </summary>
    private async Task<IdentificationResult> SearchOnAsync(Searches searches, SleeveDetails details, Format format)
    {
        if (details.IsEmpty)
        {
            return IdentificationResult.Nothing(details) with { SearchFailed = searches.Failed };
        }

        // a. A barcode the scanner missed but the model could read, or that I typed.
        if (!string.IsNullOrWhiteSpace(details.Barcode))
        {
            var byBarcode = await searches.RunAsync(new DiscogsQuery { Barcode = details.Barcode });

            if (byBarcode.Candidates.Count > 0)
            {
                return new IdentificationResult(byBarcode.Candidates, details, IdentificationRoute.Barcode);
            }
        }

        // b. Catalogue number plus label: the vinyl collector's identifying pair.
        if (!string.IsNullOrWhiteSpace(details.CatalogueNumber))
        {
            var byCatalogueNumber = await SearchWithinFormatAsync(
                searches.RunAsync,
                new DiscogsQuery { CatalogueNumber = details.CatalogueNumber, LabelName = details.LabelName },
                format,
                details,
                IdentificationRoute.CatalogueNumber);

            if (byCatalogueNumber is not null)
            {
                return byCatalogueNumber;
            }
        }

        // c. Artist and title. Broad, and the case where confirmation matters most.
        if (!string.IsNullOrWhiteSpace(details.ArtistName) || !string.IsNullOrWhiteSpace(details.Title))
        {
            var byName = await SearchWithinFormatAsync(
                searches.RunAsync,
                new DiscogsQuery { ArtistName = details.ArtistName, Title = details.Title },
                format,
                details,
                IdentificationRoute.ArtistAndTitle);

            if (byName is not null)
            {
                return byName;
            }
        }

        return IdentificationResult.Nothing(details) with { SearchFailed = searches.Failed };
    }

    /// <summary>
    /// Searches within the chosen Format, then as any vinyl when that finds nothing.
    /// Discogs entries do not all record their size, so a strict Format would hide the
    /// right Release; the wider answer is marked instead, and Confirmation still decides.
    /// The fallback stays on the same evidence before moving to weaker evidence: a
    /// catalogue number matched as any vinyl is a better answer than an artist and
    /// title matched within the Format.
    /// </summary>
    private async Task<IdentificationResult?> SearchWithinFormatAsync(
        Func<DiscogsQuery, Task<DiscogsSearch>> search,
        DiscogsQuery query,
        Format format,
        SleeveDetails details,
        IdentificationRoute route)
    {
        var within = await search(query with { Format = format });
        if (within.Candidates.Count > 0)
        {
            return new IdentificationResult(within.Candidates, details, route);
        }

        // Only an answer of "nothing" says the Format was too narrow. A search that failed
        // says nothing about what Discogs holds, and widening after it would mark a
        // successful retry as outside the Format when it may not be.
        if (format is Format.Vinyl || !within.MatchedNothing)
        {
            return null;
        }

        logger.LogInformation("Nothing matched as {Format}; searching any vinyl.", format);

        var anyVinyl = await search(query with { Format = Format.Vinyl });

        return anyVinyl.Candidates.Count > 0
            ? new IdentificationResult(anyVinyl.Candidates, details, route) { IsOutsideFormat = true }
            : null;
    }

    /// <summary>
    /// The searches made for one answer, and whether any of them could not be made. That only
    /// matters when nothing is found: then it decides between "Discogs had nothing" and
    /// "Discogs was not really asked".
    /// </summary>
    private sealed class Searches(IDiscogsCatalogue catalogue, CancellationToken cancellationToken)
    {
        public bool Failed { get; private set; }

        public async Task<DiscogsSearch> RunAsync(DiscogsQuery query)
        {
            var search = await catalogue.SearchAsync(query, cancellationToken);
            Failed |= search.Failed;
            return search;
        }
    }
}
