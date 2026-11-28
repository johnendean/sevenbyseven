namespace SevenBySeven.Modules.Identification.Contracts;

/// <summary>
/// Searching Discogs again for a Scan that found nothing, or nothing right, on details I have
/// corrected or filled in. The search goes the way one from a photograph does, without reading
/// the photograph. A Discogs release named outright is looked up instead, and the details are
/// only carried along, so they are still there to correct if it turns out wrong.
/// </summary>
public sealed record SearchAgainRequest(SleeveDetails Details, int? DiscogsReleaseId = null);
