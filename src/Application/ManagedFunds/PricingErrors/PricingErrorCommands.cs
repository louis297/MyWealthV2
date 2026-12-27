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
        this.RefuseTenant(body => body.TenantId);
    }
}

/// <summary>Fund-pricing-errors R12: a draft, worked out as it is recorded.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class RecordPricingErrorCommand : PricingErrorBody, IRequest<Guid>;

public class RecordPricingErrorCommandValidator : PricingErrorBodyValidator<RecordPricingErrorCommand>;

public class RecordPricingErrorCommandHandler
    : IRequestHandler<RecordPricingErrorCommand, Guid>
{
    public Task<Guid> Handle(RecordPricingErrorCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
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
    public ChangePricingErrorCommandValidator()
    {
    }
}

public class ChangePricingErrorCommandHandler
    : IRequestHandler<ChangePricingErrorCommand>
{
    public Task Handle(ChangePricingErrorCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

/// <summary>Fund-pricing-errors R12: deletes a draft.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public record DeletePricingErrorCommand(Guid FundId, Guid ErrorId, Guid? TenantId = null) : IRequest;

public class DeletePricingErrorCommandValidator : AbstractValidator<DeletePricingErrorCommand>
{
    public DeletePricingErrorCommandValidator() => this.RefuseTenant(command => command.TenantId);
}

public class DeletePricingErrorCommandHandler : IRequestHandler<DeletePricingErrorCommand>
{
    public Task Handle(DeletePricingErrorCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
