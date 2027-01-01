using Microsoft.Extensions.Logging;
using Paramorph.Identity.Credits;
using Paramorph.Identity.Repositories;

namespace Paramorph.Identity.Services;

/// <summary>Counts credits in the database, and answers Unavailable when it is away.</summary>
internal sealed class CreditMeter(CreditRepository creditRepository, ILogger<CreditMeter> logger) : ICreditMeter
{
    /// <inheritdoc />
    public async Task<CreditReturn> ReturnCreditAsync(
        Guid accountId, Guid requestId, CancellationToken cancellationToken)
    {
        try
        {
            return await creditRepository.ReturnAsync(accountId, requestId, cancellationToken);
        }
        catch (Exception exception) when (DatabaseFailure.IsAway(exception))
        {
            logger.CreditNotReturned(accountId, requestId);
            return new CreditReturn(CreditReturnStatus.Unavailable, CreditsLeft: null);
        }
    }

    /// <inheritdoc />
    public async Task<CreditUse> UseCreditAsync(
        Guid accountId, Guid requestId, CancellationToken cancellationToken)
    {
        try
        {
            return await creditRepository.UseAsync(accountId, requestId, cancellationToken);
        }
        catch (Exception exception) when (DatabaseFailure.IsAway(exception))
        {
            logger.CreditNotTaken(accountId, requestId);
            return new CreditUse(CreditUseStatus.Unavailable, CreditsLeft: null);
        }
    }
}
