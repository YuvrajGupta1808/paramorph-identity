using Paramorph.Identity.Utils;

namespace Paramorph.Identity.UnitTests.Utils;

public sealed class EmailAddressReaderTests
{
    private const string Domain = "@example.invalid";

    [Theory]
    [InlineData("ada@example.invalid")]
    [InlineData("ada+cad@example.invalid")]
    [InlineData("o'brien@example.invalid")]
    public void IsAddress_ReturnsTrue_ForAPlainAddress(string text) =>
        Assert.True(EmailAddressReader.IsAddress(text));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ada")]
    [InlineData(" ada@example.invalid")]
    [InlineData("Ada <ada@example.invalid>")]
    [InlineData("ada@example.invalid, bob@example.invalid")]
    [InlineData("ada@example.invalid\r\nBcc: bob@example.invalid")]
    [InlineData("ma\u017f\u017fey@example.invalid")]
    public void IsAddress_ReturnsFalse_ForAnythingElse(string? text) =>
        Assert.False(EmailAddressReader.IsAddress(text));

    [Theory]
    [InlineData(254, true)]
    [InlineData(255, false)]
    public void IsAddress_StopsAtTheLongestAddress(int length, bool isExpected)
    {
        string text = new string('a', length - Domain.Length) + Domain;

        bool isAddress = EmailAddressReader.IsAddress(text);

        Assert.Equal(isExpected, isAddress);
    }
}
