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
    /// The ID belongs to another account, its credit was already given back, or the account was deleted.
    /// </exception>
    public Task<CreditUse> UseCreditAsync(Guid accountId, Guid requestId, CancellationToken cancellationToken);

    /// <summary>Gives the credit of a request back when the AI company did no work for it.</summary>
    /// <param name="accountId">The account that used the credit.</param>
    /// <param name="requestId">The ID that was passed to <see cref="UseCreditAsync"/>.</param>
    /// <param name="cancellationToken">
    /// Pass <see cref="CancellationToken.None"/>. The token of the request is cancelled when the person closes
    /// the page, and the credit would be lost.
    /// </param>
    /// <returns>What happened, and the credits that are left.</returns>
    public Task<CreditReturn> ReturnCreditAsync(
        Guid accountId, Guid requestId, CancellationToken cancellationToken);
}
