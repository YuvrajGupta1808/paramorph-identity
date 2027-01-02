using Paramorph.Identity.Utils;
using System.Net;

namespace Paramorph.Identity.UnitTests.Utils;

public sealed class VisitorAddressReaderTests
{
    [Theory]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2:ffff::9", true)]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:3::1", false)]
    [InlineData("203.0.113.7", "::ffff:203.0.113.7", true)]
    [InlineData("203.0.113.7", "203.0.113.8", false)]
    public void ReadKey_IsTheSame_OnlyForOneVisitor(string first, string second, bool isSameVisitor)
    {
        string firstKey = VisitorAddressReader.ReadKey(IPAddress.Parse(first));
        string secondKey = VisitorAddressReader.ReadKey(IPAddress.Parse(second));

        Assert.Equal(isSameVisitor, firstKey == secondKey);
    }

    [Fact]
    public void ReadKey_CountsVisitorsWithoutAnAddressTogether() =>
        Assert.Equal(VisitorAddressReader.ReadKey(null), VisitorAddressReader.ReadKey(null));
}
