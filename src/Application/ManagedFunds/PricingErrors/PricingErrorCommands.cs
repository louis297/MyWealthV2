using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.PricingErrors;

/// <summary>Fund-pricing-errors R9, R10: what a person states of a pricing error.</summary>
public abstract class PricingErrorBody
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public string? Cause { get; init; }

    public DateOnly? FoundOn { get; init; }

    public string? NoticeText { get; init; }

    public IReadOnlyList<PricingErrorDayBody>? Days { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

/// <summary>Fund-pricing-errors R10, R11: a day, and the net asset value it should have had.</summary>
public sealed record PricingErrorDayBody(DateOnly? Date, decimal? CorrectNetAssetValue);

public abstract class PricingErrorBodyValidator<TBody> : AbstractValidator<TBody>
    where TBody : PricingErrorBody
{
    protected PricingErrorBodyValidator()
    {
        RuleFor(body => body.Cause).Must(cause => cause?.Trim().Length is >= 1 and <= PricingError.CauseMaxLength)
            .WithMessage($"Cause must be 1 to {PricingError.CauseMaxLength} characters.");
        RuleFor(body => body.NoticeText).Must(text => (text?.Trim().Length ?? 0) <= PricingError.NoticeTextMaxLength)
            .WithMessage($"NoticeText must be 1 to {PricingError.NoticeTextMaxLength} characters.");
        RuleFor(body => body.FoundOn).NotNull();
        RuleFor(body => body.Days).Must(days => days?.Count is >= 1 and <= PricingError.MaxDays)
            .WithMessage($"A pricing error has 1 to {PricingError.MaxDays} days.");
        RuleForEach(body => body.Days).NotNull().ChildRules(day =>
        {
            day.RuleFor(row => row.Date).NotNull();
            day.RuleFor(row => row.CorrectNetAssetValue).NotNull();
        }).When(body => body.Days?.Count <= PricingError.MaxDays);
        this.RefuseTenant(body => body.TenantId);
    }
}

/// <summary>Fund-pricing-errors R12: a draft, worked out as it is recorded.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class RecordPricingErrorCommand : PricingErrorBody, IRequest<Guid>;

public class RecordPricingErrorCommandValidator : PricingErrorBodyValidator<RecordPricingErrorCommand>;

public class RecordPricingErrorCommandHandler(
    IApplicationDbContext db, ICurrentUser currentUser, ICurrencyCatalog currencies, TimeProvider time)
    : IRequestHandler<RecordPricingErrorCommand, Guid>
{
    public async Task<Guid> Handle(RecordPricingErrorCommand request, CancellationToken cancellationToken)
    {
        var id = Guid.Empty;
        await PricingErrorWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            ManagedFundRules.Apply(fund.EnsureHasUnit);
            var working = await WorkOutPricingError.ReadAsync(
                db, fund, request.Days!, FundExpenseRules.Decimals(currencies, fund), exceptId: null, token);
            var now = time.GetUtcNow();
            var error = PricingErrorWrites.Apply(() => PricingError.Record(
                fund, PricingErrorWrites.Terms(request), working, FundChargeWrites.PersonId(currentUser), FundExpenseRules.Day(now), now));
            db.PricingErrors.Add(error);
            id = error.PublicId;
        }, cancellationToken);
        return id;
    }
}

/// <summary>Fund-pricing-errors R12: replaces the whole of a draft and works it out again. The caller becomes the person who entered
/// it.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class ChangePricingErrorCommand : PricingErrorBody, IRequest
{
    /// <summary>The pricing error from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid ErrorId { get; set; }

    public string? RowVersion { get; init; }
}

public class ChangePricingErrorCommandValidator : PricingErrorBodyValidator<ChangePricingErrorCommand>
{
    public ChangePricingErrorCommandValidator() => RuleFor(command => command.RowVersion).NotEmpty();
}

public class ChangePricingErrorCommandHandler(
    IApplicationDbContext db, ICurrentUser currentUser, ICurrencyCatalog currencies, TimeProvider time)
    : IRequestHandler<ChangePricingErrorCommand>
{
    public Task Handle(ChangePricingErrorCommand request, CancellationToken cancellationToken) =>
        PricingErrorWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var error = await PricingErrorWrites.FindAsync(db.PricingErrors, fund, request.ErrorId, token);
            FundChargeWrites.EnsureCurrent(error.RowVersion, request.RowVersion);
            PricingErrorWrites.Apply(() => error.EnsureDraft("changed"));
            var working = await WorkOutPricingError.ReadAsync(
                db, fund, request.Days!, FundExpenseRules.Decimals(currencies, fund), error.Id, token);
            var now = time.GetUtcNow();
            PricingErrorWrites.Apply(() => error.Change(
                fund, PricingErrorWrites.Terms(request), working, FundChargeWrites.PersonId(currentUser), FundExpenseRules.Day(now), now));

            // The working that was stored goes before the new one is written: both name the same unit prices.
            await PricingErrorWrites.DeleteWorkingAsync(db, error, token);
        }, cancellationToken);
}

/// <summary>Fund-pricing-errors R12: deletes a draft.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public record DeletePricingErrorCommand(Guid FundId, Guid ErrorId, Guid? TenantId = null) : IRequest;

public class DeletePricingErrorCommandValidator : AbstractValidator<DeletePricingErrorCommand>
{
    public DeletePricingErrorCommandValidator() => this.RefuseTenant(command => command.TenantId);
}

public class DeletePricingErrorCommandHandler(IApplicationDbContext db, ICurrentUser currentUser) : IRequestHandler<DeletePricingErrorCommand>
{
    public Task Handle(DeletePricingErrorCommand request, CancellationToken cancellationToken) =>
        PricingErrorWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var error = await PricingErrorWrites.FindAsync(db.PricingErrors, fund, request.ErrorId, token);
            PricingErrorWrites.Apply(() => error.EnsureDraft("deleted"));
            await PricingErrorWrites.DeleteWorkingAsync(db, error, token);
            db.PricingErrors.Remove(error);
        }, cancellationToken);
}
