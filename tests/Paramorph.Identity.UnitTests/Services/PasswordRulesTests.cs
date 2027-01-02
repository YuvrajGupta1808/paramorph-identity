using Microsoft.AspNetCore.Identity;
using Paramorph.Identity.Models;
using Paramorph.Identity.Services;

namespace Paramorph.Identity.UnitTests.Services;

public sealed class PasswordRulesTests
{
    private const string Email = "ada.lovelace@example.invalid";

    [Theory]
    [InlineData(14, false)]
    [InlineData(15, true)]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public async Task ValidateAsync_LooksAtTheLength(int length, bool isExpected)
    {
        string password = new('k', length);

        IdentityResult result = await ValidateAsync(password);

        Assert.Equal(isExpected, result.Succeeded);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("1q2w3e4r5t6y7u8i9o0p")]
    [InlineData("ADA.Lovelace@example.invalid")]
    public async Task ValidateAsync_Refuses_WhatIsEasyToGuess(string? password)
    {
        IdentityResult result = await ValidateAsync(password);

        Assert.False(result.Succeeded);
    }

    // The rules never use the manager, so a unit test needs none.
    private static Task<IdentityResult> ValidateAsync(string? password) =>
        new PasswordRules().ValidateAsync(null!, new Account { Email = Email }, password);
}
