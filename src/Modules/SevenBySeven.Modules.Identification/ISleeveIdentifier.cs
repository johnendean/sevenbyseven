using SevenBySeven.Modules.Identification.Contracts;

namespace SevenBySeven.Modules.Identification;

/// <summary>
/// Turns a photograph into Match Candidates, or failing that, what I know of the record.
/// This is the module's entire public surface: callers get candidates back, and never see
/// the barcode, vision or catalogue machinery behind it.
/// </summary>
public interface ISleeveIdentifier
{
    /// <param name="format">
    /// Narrows the catalogue number and artist-and-title searches. A barcode names one
    /// Release exactly, so it is never narrowed.
    /// </param>
    Task<IdentificationResult> IdentifyAsync(
        ReadOnlyMemory<byte> image,
        string contentType,
        Format format = Format.Vinyl,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Searches again on details I corrected or filled in, by the same route a photograph's
    /// details take, or looks up the one Discogs release I named.
    /// </summary>
    /// <param name="format">Narrows the search as for a photograph. A named release is never narrowed.</param>
    Task<IdentificationResult> SearchAgainAsync(
        SearchAgainRequest request,
        Format format = Format.Vinyl,
        CancellationToken cancellationToken = default);
}
