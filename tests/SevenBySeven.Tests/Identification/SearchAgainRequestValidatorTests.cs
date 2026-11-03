using SevenBySeven.Modules.Identification.Contracts;

namespace SevenBySeven.Tests.Identification;

public class SearchAgainRequestValidatorTests
{
    private static readonly SearchAgainRequestValidator Validator = new();

    [Fact]
    public void Details_up_to_the_limits_are_fine()
    {
        var details = new SleeveDetails
        {
            Barcode = new string('1', 64),
            ArtistName = new string('x', 500),
            Title = new string('x', 500),
            LabelName = new string('x', 300),
            CatalogueNumber = new string('x', 100),
            Year = 1959,
        };

        Assert.True(Validator.Validate(new SearchAgainRequest(details, 249504)).IsValid);
        Assert.True(Validator.Validate(new SearchAgainRequest(new SleeveDetails())).IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_release_number_that_could_not_exist_is_refused(int discogsReleaseId)
    {
        Assert.False(Validator.Validate(new SearchAgainRequest(new SleeveDetails(), discogsReleaseId)).IsValid);
    }

    [Fact]
    public void Missing_details_are_refused()
    {
        Assert.False(Validator.Validate(new SearchAgainRequest(null!)).IsValid);
    }

    [Fact]
    public void Details_past_the_limits_are_refused()
    {
        Assert.False(Validator.Validate(new SearchAgainRequest(new SleeveDetails { CatalogueNumber = new string('x', 101) })).IsValid);
        Assert.False(Validator.Validate(new SearchAgainRequest(new SleeveDetails { Year = 59 })).IsValid);
    }
}
