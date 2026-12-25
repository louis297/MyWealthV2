using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Units;

/// <summary>What each way out of a held price names (docs/features/fund-units.md R28): the fund, the day and the
/// <c>rowVersion</c> of the record.</summary>
public abstract class UnitPriceDecisionCommand : IRequest
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    /// <summary>The day from the route. Not read from the body.</summary>
    [JsonIgnore]
    public string? Date { get; set; }

    public string? RowVersion { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public abstract class UnitPriceDecisionCommandValidator<TCommand> : AbstractValidator<TCommand>
    where TCommand : UnitPriceDecisionCommand
{
    protected UnitPriceDecisionCommandValidator()
    {
        RuleFor(command => command.Date).Must(date => MarketDataDates.Parse(date) is not null).WithMessage($"Date {MarketDataDates.FormatMessage}");
        RuleFor(command => command.RowVersion).NotEmpty();
        this.RefuseTenant(command => command.TenantId);
    }

    /// <summary>R28: trimmed, 1 to 500 characters.</summary>
    protected static bool IsReason(string? reason) => reason?.Trim().Length is >= 1 and <= UnitPrice.ReasonMaxLength;

    protected static string ReasonMessage => $"Reason must be 1 to {UnitPrice.ReasonMaxLength} characters.";
}

/// <summary>Fund-units R29: publishes a held price as it was worked out.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class ReleaseUnitPriceCommand : UnitPriceDecisionCommand
{
    public string? Reason { get; init; }
}

public class ReleaseUnitPriceCommandValidator : UnitPriceDecisionCommandValidator<ReleaseUnitPriceCommand>
{
    public ReleaseUnitPriceCommandValidator() => RuleFor(command => command.Reason).Must(IsReason).WithMessage(ReasonMessage);
}

public class ReleaseUnitPriceCommandHandler(
    IApplicationDbContext db, ICurrentUser currentUser, IPublishUnitPrice publish, TimeProvider time)
    : IRequestHandler<ReleaseUnitPriceCommand>
{
    public Task Handle(ReleaseUnitPriceCommand request, CancellationToken cancellationToken) =>
        UnitPriceDecisions.RunAsync(db, currentUser, request, async (fund, price, personId, token) =>
        {
            price.Release(fund, request.Reason!, personId, time.GetUtcNow());
            await publish.PublishAsync(fund, price, token);
        }, cancellationToken);
}

/// <summary>Fund-units R30: puts the net asset value a person states on a held record.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class StateUnitPriceValueCommand : UnitPriceDecisionCommand
{
    public decimal? NetAssetValue { get; init; }

    public string? Reason { get; init; }
}

public class StateUnitPriceValueCommandValidator : UnitPriceDecisionCommandValidator<StateUnitPriceValueCommand>
{
    public StateUnitPriceValueCommandValidator()
    {
        RuleFor(command => command.NetAssetValue).NotNull();
        RuleFor(command => command.Reason).Must(IsReason).WithMessage(ReasonMessage);
    }
}

public class StateUnitPriceValueCommandHandler(
    IApplicationDbContext db, ICurrentUser currentUser, ICurrencyCatalog currencies, TimeProvider time)
    : IRequestHandler<StateUnitPriceValueCommand>
{
    public Task Handle(StateUnitPriceValueCommand request, CancellationToken cancellationToken) =>
        UnitPriceDecisions.RunAsync(db, currentUser, request, async (fund, price, personId, token) =>
        {
            var currency = fund.BaseCurrency.Trim();
            var decimals = currencies.TryGet(currency)?.DecimalPlaces
                           ?? throw new InvalidOperationException($"Currency {currency} is not in the catalog.");
            price.StateValue(request.NetAssetValue!.Value, decimals, request.Reason!, personId, time.GetUtcNow());
            await db.SaveChangesAsync(token);
        }, cancellationToken);
}

/// <summary>Fund-units R30: publishes the price of the stated value. Never by the person who stated it.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class ApproveUnitPriceStatedValueCommand : UnitPriceDecisionCommand;

public class ApproveUnitPriceStatedValueCommandValidator : UnitPriceDecisionCommandValidator<ApproveUnitPriceStatedValueCommand>;

public class ApproveUnitPriceStatedValueCommandHandler(
    IApplicationDbContext db, ICurrentUser currentUser, IPublishUnitPrice publish, TimeProvider time)
    : IRequestHandler<ApproveUnitPriceStatedValueCommand>
{
    public Task Handle(ApproveUnitPriceStatedValueCommand request, CancellationToken cancellationToken) =>
        UnitPriceDecisions.RunAsync(db, currentUser, request, async (fund, price, personId, token) =>
        {
            price.ApproveStatedValue(personId, time.GetUtcNow());
            await publish.PublishAsync(fund, price, token);
        }, cancellationToken);
}

/// <summary>Fund-units R30: takes the stated value off; the record stays held.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class WithdrawUnitPriceStatedValueCommand : UnitPriceDecisionCommand;

public class WithdrawUnitPriceStatedValueCommandValidator : UnitPriceDecisionCommandValidator<WithdrawUnitPriceStatedValueCommand>;

public class WithdrawUnitPriceStatedValueCommandHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<WithdrawUnitPriceStatedValueCommand>
{
    public Task Handle(WithdrawUnitPriceStatedValueCommand request, CancellationToken cancellationToken) =>
        UnitPriceDecisions.RunAsync(db, currentUser, request, async (_, price, _, token) =>
        {
            price.WithdrawStatedValue();
            await db.SaveChangesAsync(token);
        }, cancellationToken);
}

/// <summary>Fund-units R31: the day has no price, and the fund goes on.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class PassOverUnitPriceCommand : UnitPriceDecisionCommand
{
    public string? Reason { get; init; }
}

public class PassOverUnitPriceCommandValidator : UnitPriceDecisionCommandValidator<PassOverUnitPriceCommand>
{
    public PassOverUnitPriceCommandValidator() => RuleFor(command => command.Reason).Must(IsReason).WithMessage(ReasonMessage);
}

public class PassOverUnitPriceCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<PassOverUnitPriceCommand>
{
    public Task Handle(PassOverUnitPriceCommand request, CancellationToken cancellationToken) =>
        UnitPriceDecisions.RunAsync(db, currentUser, request, async (fund, price, personId, token) =>
        {
            price.PassOver(request.Reason!, personId, time.GetUtcNow());
            fund.MarkPriced(price.Date);
            await db.SaveChangesAsync(token);
        }, cancellationToken);
}

/// <summary>Fund-units R28, R32: what the five writes on a held price share.</summary>
internal static class UnitPriceDecisions
{
    /// <summary>Runs <paramref name="decide"/> on the fund and the record of the day with the id of the caller, in one database
    /// transaction under the lock on the fund: 404 for an unknown fund or a day with no record, 409 for a stale
    /// <c>rowVersion</c>, and the 400s of §8.2. It starts no run.</summary>
    public static async Task RunAsync(
        IApplicationDbContext db,
        ICurrentUser currentUser,
        UnitPriceDecisionCommand command,
        Func<ManagedFund, UnitPrice, int, CancellationToken, Task> decide,
        CancellationToken cancellationToken)
    {
        var fundId = (await ManagedFundRules.FindOwnAsync(db, currentUser, command.FundId, cancellationToken)).Id;
        var day = MarketDataDates.Parse(command.Date)!.Value;
        var personId = currentUser.Person?.Id ?? throw new ForbiddenAccessException();
        await db.ExecuteInTransactionAsync(async token =>
        {
            // A retried transaction starts from the database, not from what the failed one left tracked.
            db.ClearTrackedChanges();
            await db.LockManagedFundAsync(fundId, token);
            var fund = await db.ManagedFunds.SingleAsync(row => row.Id == fundId, token);
            var price = await db.UnitPrices.SingleOrDefaultAsync(row => row.ManagedFundId == fundId && row.Date == day, token)
                        ?? throw new NotFoundException("Unit price", $"{command.FundId}/{command.Date}");
            if (!string.Equals(Convert.ToBase64String(price.RowVersion ?? []), command.RowVersion, StringComparison.Ordinal))
            {
                throw new ConcurrencyException();
            }

            try
            {
                await decide(fund, price, personId, token);
            }
            catch (UnitPriceStatusException exception)
            {
                throw ManagedFundRules.Error(string.Empty, exception.Message);
            }
            catch (UnitPriceStatedValueException exception)
            {
                throw ManagedFundRules.Error(nameof(StateUnitPriceValueCommand.NetAssetValue), exception.Message);
            }
        }, cancellationToken);
    }
}
