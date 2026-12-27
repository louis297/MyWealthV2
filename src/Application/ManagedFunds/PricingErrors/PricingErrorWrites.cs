using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.PricingErrors;

/// <summary>What the writes of a pricing error share (docs/features/fund-pricing-errors.md R1, R12, R21 to R24).</summary>
internal static class PricingErrorWrites
{
    /// <summary>A write on the caller's fund, in one database transaction under the lock on the fund.</summary>
    public static Task RunAsync(
        IApplicationDbContext db, ICurrentUser currentUser, Guid fundId, Func<ManagedFund, CancellationToken, Task> write,
        CancellationToken cancellationToken, bool requireOpen = true) =>
        FundChargeWrites.RunAsync(db, currentUser, fundId, write, cancellationToken, requireOpen);

    /// <summary>One step of a pricing error with its days, at the row version that the caller read.</summary>
    public static Task StepAsync(
        IApplicationDbContext db, ICurrentUser currentUser, PricingErrorStepBody request, Action<PricingError> step,
        CancellationToken cancellationToken, bool requireOpen = true) =>
        RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var error = await FindAsync(db.PricingErrors.Include(row => row.Days), fund, request.ErrorId, token);
            FundChargeWrites.EnsureCurrent(error.RowVersion, request.RowVersion);
            Apply(() => step(error));
        }, cancellationToken, requireOpen);

    /// <summary>The tracked pricing error <paramref name="errorId"/> of the fund, else 404.</summary>
    public static async Task<PricingError> FindAsync(
        IQueryable<PricingError> errors, ManagedFund fund, Guid errorId, CancellationToken cancellationToken) =>
        await errors.SingleOrDefaultAsync(
            row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.PublicId == errorId, cancellationToken)
        ?? throw new NotFoundException("Pricing error", errorId);

    public static PricingErrorTerms Terms(PricingErrorBody body) => new(body.Cause!, body.FoundOn!.Value, body.NoticeText);

    /// <summary>R12, R13: the stored days, deals and lines of a draft. A deal names a day and a line, so it goes first.</summary>
    public static async Task DeleteWorkingAsync(IApplicationDbContext db, PricingError error, CancellationToken cancellationToken)
    {
        await db.PricingErrorDeals.Where(row => row.PricingErrorId == error.Id).ExecuteDeleteAsync(cancellationToken);
        await db.PricingErrorCompensationLines.Where(row => row.PricingErrorId == error.Id).ExecuteDeleteAsync(cancellationToken);
        await db.PricingErrorDays.Where(row => row.PricingErrorId == error.Id).ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>Runs a move of the Domain type and turns its refusals into the 400s of §8.2.</summary>
    public static T Apply<T>(Func<T> move)
    {
        try
        {
            return move();
        }
        catch (PricingErrorStatusException exception)
        {
            throw ManagedFundRules.Error(string.Empty, exception.Message);
        }
        catch (PricingErrorFieldException exception)
        {
            throw ManagedFundRules.Error(exception.Field, exception.Message);
        }
    }

    public static void Apply(Action move) => Apply(() =>
    {
        move();
        return true;
    });
}
