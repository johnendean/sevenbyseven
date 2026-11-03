using FluentValidation;

namespace SevenBySeven.Modules.Identification.Contracts;

/// <summary>
/// Nothing here is stored, so the limits are only there to keep a mistyped paste from becoming
/// a search Discogs would refuse.
/// </summary>
public sealed class SearchAgainRequestValidator : AbstractValidator<SearchAgainRequest>
{
    public SearchAgainRequestValidator()
    {
        RuleFor(request => request.Details)
            .NotNull()
            .WithMessage("The details to search on are missing.");

        RuleFor(request => request.DiscogsReleaseId)
            .GreaterThan(0)
            .When(request => request.DiscogsReleaseId is not null)
            .WithMessage("A Discogs release number is a whole number above zero.");

        When(request => request.Details is not null, () =>
        {
            RuleFor(request => request.Details.Barcode).MaximumLength(64)
                .WithMessage("A barcode can be at most 64 characters.");
            RuleFor(request => request.Details.ArtistName).MaximumLength(500)
                .WithMessage("An artist can be at most 500 characters.");
            RuleFor(request => request.Details.Title).MaximumLength(500)
                .WithMessage("A title can be at most 500 characters.");
            RuleFor(request => request.Details.LabelName).MaximumLength(300)
                .WithMessage("A label can be at most 300 characters.");
            RuleFor(request => request.Details.CatalogueNumber).MaximumLength(100)
                .WithMessage("A catalogue number can be at most 100 characters.");
            RuleFor(request => request.Details.Year).InclusiveBetween(1850, 2200)
                .When(request => request.Details.Year is not null)
                .WithMessage("That is not a year a record came out.");
        });
    }
}
