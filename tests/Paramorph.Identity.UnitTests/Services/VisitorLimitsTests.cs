using Paramorph.Identity.Models;
using Paramorph.Identity.Services;

namespace Paramorph.Identity.UnitTests.Services;

public sealed class VisitorLimitsTests
{
    [Theory]
    [InlineData(nameof(VisitorLimit.AnyRequest), 120)]
    [InlineData(nameof(VisitorLimit.Email), 10)]
    [InlineData(nameof(VisitorLimit.NewAccount), 10)]
    [InlineData(nameof(VisitorLimit.SignIn), 10)]
    public void CountRequest_RefusesOnlyTheRequestAfterTheLast(string limitName, int maxRequests)
    {
        using VisitorLimits limits = new();
        VisitorLimit limit = Enum.Parse<VisitorLimit>(limitName);

        TimeSpan?[] allowed = [.. Enumerable.Range(0, maxRequests).Select(_ => limits.CountRequest(limit, "ada"))];
        TimeSpan? refused = limits.CountRequest(limit, "ada");

        Assert.All(allowed, Assert.Null);
        Assert.NotNull(refused);
    }

    [Fact]
    public void CountRequest_CountsEachVisitorAlone()
    {
        using VisitorLimits limits = new();
        for (int request = 0; request <= 10; request++)
        {
            limits.CountRequest(VisitorLimit.SignIn, "ada");
        }

        TimeSpan? otherVisitor = limits.CountRequest(VisitorLimit.SignIn, "bob");

        Assert.Null(otherVisitor);
    }
}
