using SevenBySeven.Modules.Identification.Contracts;

namespace SevenBySeven.Tests.Identification;

public class DiscogsLinkTests
{
    [Theory]
    [InlineData("249504")]
    [InlineData(" 249504 ")]
    [InlineData("r249504")]
    [InlineData("[r249504]")]
    [InlineData("https://www.discogs.com/release/249504-Miles-Davis-Kind-Of-Blue")]
    [InlineData("https://www.discogs.com/release/249504")]
    [InlineData("https://www.discogs.com/fr/release/249504-Miles-Davis-Kind-Of-Blue")]
    [InlineData("https://www.discogs.com/sell/release/249504?ev=rb")]
    [InlineData("discogs.com/release/249504")]
    public void A_release_however_it_is_pasted_is_read_as_its_number(string text)
    {
        Assert.True(DiscogsLink.TryParseReleaseId(text, out var id));
        Assert.Equal(249504, id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("0")]
    [InlineData("CS 8163")]
    [InlineData("https://www.discogs.com/master/5460-Miles-Davis-Kind-Of-Blue")]
    [InlineData("https://www.example.com/release/249504")]
    [InlineData("https://notdiscogs.com/release/249504")]
    [InlineData("https://www.discogs.com/release/249504abc")]
    [InlineData("99999999999")]
    public void Anything_that_does_not_name_one_release_is_not_read(string? text)
    {
        Assert.False(DiscogsLink.TryParseReleaseId(text, out _));
    }
}
