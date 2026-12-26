using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.ManagedFunds.Charges;

/// <summary>Fund-charges R7: what a person states of a fund expense.</summary>
public abstract class FundExpenseBody
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public string? Name { get; init; }

    public decimal? Amount { get; init; }

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    public string? Memo { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public abstract class FundExpenseBodyValidator<TBody> : AbstractValidator<TBody>
    where TBody : FundExpenseBody
{
    protected FundExpenseBodyValidator()
    {
        RuleFor(body => body.Name).Must(name => name?.Trim().Length is >= 1 and <= FundExpense.NameMaxLength)
            .WithMessage($"Name must be 1 to {FundExpense.NameMaxLength} characters.");
        RuleFor(body => body.Memo).Must(memo => (memo?.Trim().Length ?? 0) <= FundExpense.MemoMaxLength)
            .WithMessage($"Memo must be 1 to {FundExpense.MemoMaxLength} characters.");
        RuleFor(body => body.Amount).NotNull();
        RuleFor(body => body.From).NotNull();
        RuleFor(body => body.To).NotNull();
        this.RefuseTenant(body => body.TenantId);
    }
}

/// <summary>Fund-charges R8: a <c>Proposed</c> expense of a fund, from a day after today.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class EnterFundExpenseCommand : FundExpenseBody, IRequest<Guid>;

public class EnterFundExpenseCommandValidator : FundExpenseBodyValidator<EnterFundExpenseCommand>;

public class EnterFundExpenseCommandHandler(
    IApplicationDbContext db, ICurrentUser currentUser, ICurrencyCatalog currencies, TimeProvider time)
    : IRequestHandler<EnterFundExpenseCommand, Guid>
{
    public async Task<Guid> Handle(EnterFundExpenseCommand request, CancellationToken cancellationToken)
    {
        var id = Guid.Empty;
        await FundChargeWrites.RunAsync(db, currentUser, request.FundId, (fund, _) =>
        {
            var now = time.GetUtcNow();
            var (today, places) = (FundExpenseRules.Day(now), FundExpenseRules.Decimals(currencies, fund));
            var expense = FundExpense.Enter(
                fund, FundExpenseRules.Terms(request, places, today), places, FundChargeWrites.PersonId(currentUser), today, now);
            db.FundExpenses.Add(expense);
            id = expense.PublicId;
            return Task.CompletedTask;
        }, cancellationToken);
        return id;
    }
}

/// <summary>Fund-charges R8: replaces the whole of a <c>Proposed</c> expense. The caller becomes the person who entered
/// it.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class ChangeFundExpenseCommand : FundExpenseBody, IRequest
{
    /// <summary>The expense from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid ExpenseId { get; set; }

    public string? RowVersion { get; init; }
}

public class ChangeFundExpenseCommandValidator : FundExpenseBodyValidator<ChangeFundExpenseCommand>
{
    public ChangeFundExpenseCommandValidator() => RuleFor(command => command.RowVersion).NotEmpty();
}

public class ChangeFundExpenseCommandHandler(
    IApplicationDbContext db, ICurrentUser currentUser, ICurrencyCatalog currencies, TimeProvider time)
    : IRequestHandler<ChangeFundExpenseCommand>
{
    public Task Handle(ChangeFundExpenseCommand request, CancellationToken cancellationToken) =>
        FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var expense = await FundExpenseRules.FindAsync(db, fund, request.ExpenseId, token);
            FundChargeWrites.EnsureCurrent(expense.RowVersion, request.RowVersion);
            FundExpenseRules.Apply(expense.EnsureProposed);
            var now = time.GetUtcNow();
            var (today, places) = (FundExpenseRules.Day(now), FundExpenseRules.Decimals(currencies, fund));
            expense.Change(FundExpenseRules.Terms(request, places, today), places, FundChargeWrites.PersonId(currentUser), today, now);
        }, cancellationToken);
}

/// <summary>Fund-charges R8: deletes a <c>Proposed</c> expense.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public record DeleteFundExpenseCommand(Guid FundId, Guid ExpenseId, Guid? TenantId = null) : IRequest;

public class DeleteFundExpenseCommandValidator : AbstractValidator<DeleteFundExpenseCommand>
{
    public DeleteFundExpenseCommandValidator() => this.RefuseTenant(command => command.TenantId);
}

public class DeleteFundExpenseCommandHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<DeleteFundExpenseCommand>
{
    public Task Handle(DeleteFundExpenseCommand request, CancellationToken cancellationToken) =>
        FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var expense = await FundExpenseRules.FindAsync(db, fund, request.ExpenseId, token);
            FundExpenseRules.Apply(expense.EnsureProposed);
            db.FundExpenses.Remove(expense);
        }, cancellationToken);
}

/// <summary>Fund-charges R9: a second TenantAdmin approves a <c>Proposed</c> expense, before its first day.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class ApproveFundExpenseCommand : IRequest
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    /// <summary>The expense from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid ExpenseId { get; set; }

    public string? RowVersion { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class ApproveFundExpenseCommandValidator : AbstractValidator<ApproveFundExpenseCommand>
{
    public ApproveFundExpenseCommandValidator()
    {
        RuleFor(command => command.RowVersion).NotEmpty();
        this.RefuseTenant(command => command.TenantId);
    }
}

public class ApproveFundExpenseCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<ApproveFundExpenseCommand>
{
    public Task Handle(ApproveFundExpenseCommand request, CancellationToken cancellationToken) =>
        FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var expense = await FundExpenseRules.FindAsync(db, fund, request.ExpenseId, token);
            FundChargeWrites.EnsureCurrent(expense.RowVersion, request.RowVersion);
            var now = time.GetUtcNow();
            FundExpenseRules.Apply(
                () => expense.Approve(FundChargeWrites.PersonId(currentUser), FundExpenseRules.Day(now), now), nameof(FundExpense.From));
        }, cancellationToken);
}

/// <summary>Fund-charges R10: an <c>Approved</c> expense accrues through an earlier last day.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class StopFundExpenseCommand : IRequest
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    /// <summary>The expense from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid ExpenseId { get; set; }

    public DateOnly? LastDay { get; init; }

    public string? Reason { get; init; }

    public string? RowVersion { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class StopFundExpenseCommandValidator : AbstractValidator<StopFundExpenseCommand>
{
    public StopFundExpenseCommandValidator()
    {
        RuleFor(command => command.LastDay).NotNull();
        RuleFor(command => command.Reason).Must(reason => reason?.Trim().Length is >= 1 and <= FundExpense.StopReasonMaxLength)
            .WithMessage($"Reason must be 1 to {FundExpense.StopReasonMaxLength} characters.");
        RuleFor(command => command.RowVersion).NotEmpty();
        this.RefuseTenant(command => command.TenantId);
    }
}

public class StopFundExpenseCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<StopFundExpenseCommand>
{
    public Task Handle(StopFundExpenseCommand request, CancellationToken cancellationToken) =>
        FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var expense = await FundExpenseRules.FindAsync(db, fund, request.ExpenseId, token);
            FundChargeWrites.EnsureCurrent(expense.RowVersion, request.RowVersion);
            var now = time.GetUtcNow();
            FundExpenseRules.Apply(
                () => expense.Stop(
                    request.LastDay!.Value, request.Reason!, FundChargeWrites.PersonId(currentUser), FundExpenseRules.Day(now), now),
                nameof(FundExpense.LastDay));
        }, cancellationToken);
}

/// <summary>What the writes of an expense share (R7 to R10).</summary>
internal static class FundExpenseRules
{
    /// <summary>The tracked expense <paramref name="expenseId"/> of the fund, else 404.</summary>
    public static async Task<FundExpense> FindAsync(
        IApplicationDbContext db, ManagedFund fund, Guid expenseId, CancellationToken cancellationToken) =>
        await db.FundExpenses.SingleOrDefaultAsync(
            row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.PublicId == expenseId, cancellationToken)
        ?? throw new NotFoundException("Fund expense", expenseId);

    public static DateOnly Day(DateTimeOffset now) => DateOnly.FromDateTime(now.UtcDateTime);

    /// <summary>The decimal places of the base currency of the fund.</summary>
    public static int Decimals(ICurrencyCatalog currencies, ManagedFund fund)
    {
        var currency = fund.BaseCurrency.Trim();
        return currencies.TryGet(currency)?.DecimalPlaces
               ?? throw new InvalidOperationException($"Currency {currency} is not in the catalog.");
    }

    /// <summary>R7, R8: the terms of <paramref name="body"/>. What only the fund and the clock can tell is refused here, each at
    /// its field.</summary>
    public static FundExpenseTerms Terms(FundExpenseBody body, int decimals, DateOnly today)
    {
        var terms = new FundExpenseTerms(body.Name!, body.Amount!.Value, body.From!.Value, body.To!.Value, body.Memo);
        var failures = new List<ValidationFailure>();
        if (!FundExpense.IsAmount(terms.Amount, decimals))
        {
            failures.Add(new ValidationFailure(nameof(FundExpense.Amount), FundExpense.AmountMessage(decimals)));
        }

        if (terms.From <= today)
        {
            failures.Add(new ValidationFailure(nameof(FundExpense.From), FundExpense.FromMessage));
        }

        if (FundChargeRules.Days(terms.From, terms.To) is < 1 or > FundExpense.MaxDays)
        {
            failures.Add(new ValidationFailure(nameof(FundExpense.To), FundExpense.ToMessage));
        }

        return failures.Count == 0 ? terms : throw new ValidationException(failures);
    }

    /// <summary>Runs a move of the Domain type and turns its refusals into the 400s of §8.2, one about a day at
    /// <paramref name="dayField"/>.</summary>
    public static void Apply(Action move, string dayField = "")
    {
        try
        {
            move();
        }
        catch (FundExpenseStatusException exception)
        {
            throw ManagedFundRules.Error(string.Empty, exception.Message);
        }
        catch (FundExpenseDayException exception)
        {
            throw ManagedFundRules.Error(dayField, exception.Message);
        }
    }
}
