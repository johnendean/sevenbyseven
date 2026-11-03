extern alias web;

using SevenBySeven.Modules.Identification.Contracts;
using web::SevenBySeven.Web.Identification;

namespace SevenBySeven.Tests.Identification;

public class SearchFormTests
{
    [Fact]
    public void The_form_starts_from_what_was_read()
    {
        var form = SearchForm.For(new SleeveDetails
        {
            Barcode = "5099749494220",
            ArtistName = "Pink Floyd",
            Title = "Meddle",
            LabelName = "Harvest",
            CatalogueNumber = "SHVL 795",
            Year = 1971,
        });

        Assert.Equal("5099749494220", form.Barcode);
        Assert.Equal("Pink Floyd", form.ArtistName);
        Assert.Equal("Meddle", form.Title);
        Assert.Equal("Harvest", form.LabelName);
        Assert.Equal("SHVL 795", form.CatalogueNumber);
        Assert.Equal(1971, form.Year);
        Assert.Null(form.DiscogsLink);
    }

    [Fact]
    public void Blank_fields_are_left_out_and_the_rest_trimmed()
    {
        var request = new SearchForm { ArtistName = "  Pink Floyd ", Title = "   ", CatalogueNumber = "" }.ToRequest(out var problem);

        Assert.Null(problem);
        Assert.NotNull(request);
        Assert.Equal("Pink Floyd", request.Details.ArtistName);
        Assert.Null(request.Details.Title);
        Assert.Null(request.Details.CatalogueNumber);
        Assert.Null(request.DiscogsReleaseId);
    }

    [Fact]
    public void A_discogs_link_names_the_release_and_the_details_ride_along()
    {
        var request = new SearchForm
        {
            Title = "Meddle",
            DiscogsLink = "https://www.discogs.com/release/249504-Miles-Davis-Kind-Of-Blue",
        }.ToRequest(out var problem);

        Assert.Null(problem);
        Assert.Equal(249504, request?.DiscogsReleaseId);
        Assert.Equal("Meddle", request?.Details.Title);
    }

    [Fact]
    public void A_link_that_names_no_release_is_not_searched_on()
    {
        var request = new SearchForm
        {
            Title = "Meddle",
            DiscogsLink = "https://www.discogs.com/master/5460",
        }.ToRequest(out var problem);

        Assert.Null(request);
        Assert.NotNull(problem);
    }

    [Fact]
    public void Nothing_worth_searching_on_is_not_searched_on()
    {
        // A label alone is not something the search uses.
        var request = new SearchForm { LabelName = "Harvest", Year = 1971 }.ToRequest(out var problem);

        Assert.Null(request);
        Assert.NotNull(problem);
    }
}
