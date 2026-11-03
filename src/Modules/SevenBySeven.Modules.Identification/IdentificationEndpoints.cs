using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using SevenBySeven.Modules.Identification.Contracts;
using SevenBySeven.Shared.Http;

namespace SevenBySeven.Modules.Identification;

internal static class IdentificationEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        // Stateless: the photograph is read, searched on and let go within the request. A
        // Scan that stands alone is held by whoever is looking at it (docs/adr/0010).
        endpoints.MapPost("/identifications", IdentifyAsync)
            .WithTags("Identification")
            .Accepts<byte[]>(JpegBody.ContentType)
            .WithSummary("Match Candidates for a photographed sleeve or centre label, sent as the raw JPEG body.");

        endpoints.MapPost("/identifications/searches", SearchAgainAsync)
            .WithTags("Identification")
            .Validates<SearchAgainRequest>()
            .WithSummary("Match Candidates for details I corrected or filled in, or for the one Discogs release I named.");
    }

    private static async Task<Results<Ok<IdentificationResult>, StatusCodeHttpResult>> IdentifyAsync(
        HttpRequest request,
        ISleeveIdentifier identifier,
        CancellationToken cancellationToken,
        Format format = Format.Vinyl)
    {
        var (photograph, refusal) = await JpegBody.ReadAsync(request, cancellationToken);

        if (refusal is not null)
        {
            return refusal;
        }

        return TypedResults.Ok(await identifier.IdentifyAsync(photograph!, JpegBody.ContentType, format, cancellationToken));
    }

    private static async Task<Ok<IdentificationResult>> SearchAgainAsync(
        SearchAgainRequest request,
        ISleeveIdentifier identifier,
        CancellationToken cancellationToken,
        Format format = Format.Vinyl) =>
        TypedResults.Ok(await identifier.SearchAgainAsync(request, format, cancellationToken));
}
