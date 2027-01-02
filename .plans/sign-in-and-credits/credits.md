# Credits

Part of [Sign-in and AI credits](../sign-in-and-credits.md). A placeholder until Paramorph's own AI exists: stored, counted and shown. Nothing uses a credit yet, so the count stays at its start until the AI plan is built.

## Rules

- An account gets its credits once, when it is created. The number is the setting `PARAMORPH_AI_CREDITS_PER_ACCOUNT`. The owner [chose 20](https://github.com/YuvrajGupta1808/paramorph-studio/blob/develop/.plans/sign-in-and-credits/README.md#what-the-owner-decided). A new number counts for new accounts only.
- One request that a person sends to Paramorph's AI costs one credit.
- The server takes the credit before it asks the AI. The browser only shows the number that the server sends.
- The credit comes back only when the AI company refused the request or could not be reached. After our own time limit, or when the person cancels, it does not, because the company may have done the work.
- When the count cannot be read, the AI does not run.

## The last credit

One database transaction does two things:

1. It writes down the request in `credit_uses`.
2. It raises `credits_used` by one, only if it is still below `credits_granted`.

If the second changes no row, the whole transaction is undone and the answer is "out of credits". PostgreSQL lets the second of two requests wait for the first and then checks the condition again.

Tried on 2027-01-01 with PostgreSQL 14 and 17: in each of three rounds, 40 requests at once for one credit gave exactly one yes. 40 requests for 20 credits gave 20. Giving the same credit back ten times at once counted once.

## The interface for the AI

This repo holds it, and `paramorph-server` calls it.

```csharp
namespace Paramorph.Identity.Credits;

/// <summary>Counts the AI credits of an account.</summary>
public interface ICreditMeter
{
    /// <summary>Takes one credit before an AI request runs. The same request never costs two.</summary>
    /// <param name="accountId">The signed-in account, read from the session.</param>
    /// <param name="requestId">A new ID that the server makes for each request of a person.</param>
    /// <param name="cancellationToken">Ends the wait for the database.</param>
    /// <returns>What happened, and the credits that are left.</returns>
    /// <exception cref="InvalidOperationException">
    /// The ID belongs to another account, or its credit was already given back.
    /// </exception>
    Task<CreditUse> UseCreditAsync(Guid accountId, Guid requestId, CancellationToken cancellationToken);

    /// <summary>Gives the credit of a request back when the AI company did no work for it.</summary>
    /// <param name="accountId">The account that used the credit.</param>
    /// <param name="requestId">The ID that was passed to <see cref="UseCreditAsync"/>.</param>
    /// <param name="cancellationToken">
    /// Pass <see cref="CancellationToken.None"/>. The token of the request is cancelled when the person
    /// closes the page, and the credit would be lost.
    /// </param>
    /// <returns>What happened, and the credits that are left.</returns>
    Task<CreditReturn> ReturnCreditAsync(Guid accountId, Guid requestId, CancellationToken cancellationToken);
}

/// <param name="CreditsLeft">Null when the status is AccountDeleted or Unavailable.</param>
public sealed record CreditUse(CreditUseStatus Status, int? CreditsLeft);

/// <param name="CreditsLeft">Null when the status is Unavailable.</param>
public sealed record CreditReturn(CreditReturnStatus Status, int? CreditsLeft);

public enum CreditUseStatus
{
    AccountDeleted,
    OutOfCredits,
    Unavailable,
    Used,
}

public enum CreditReturnStatus
{
    NothingToReturn,
    Returned,
    Unavailable,
}
```

How it is used: the AI code in `core` asks a [question of its own](https://github.com/YuvrajGupta1808/paramorph-core/blob/develop/.plans/part-changes/credits.md), "may this change use the AI?", and knows no account. A small class in `server` holds the signed-in account and passes the question on to `ICreditMeter`.

| `ICreditMeter` answers | What the route in `server` does |
| --- | --- |
| `AccountDeleted` | `401` with the code `sign-in-needed` |
| `OutOfCredits` | `403` with the code `out-of-credits` |
| `Unavailable` | `503` |
| `Used` | The AI runs, and `CreditsLeft` goes back with its answer |

The server makes the `requestId` itself. A browser that sent an old one again would get the AI for free. Each new try for the same request keeps its ID and costs nothing.

## Out of credits

`UseCreditAsync` answers `OutOfCredits`, and the app shows [the message](https://github.com/YuvrajGupta1808/paramorph-app/blob/develop/.plans/sign-in-screens.md#out-of-credits) with the address from `PARAMORPH_STAFF_CONTACT_EMAIL`. No other part of the server looks at credits.

## What can go wrong

- The server stops between taking the credit and the answer. The credit is gone. The table `credit_uses` shows the request, so the owner can correct it.
- One person makes many accounts, or deletes one and signs up again. The [limits](security.md#guessing-and-flooding) slow this down and do not stop it. So before the AI goes online, it needs a [limit for all accounts together for each day](https://github.com/YuvrajGupta1808/paramorph-server/blob/develop/.plans/part-changes.md#before-it-goes-online).
- The count in an open second window is old. The server still decides, and the window reads the count again when it comes to the front.
