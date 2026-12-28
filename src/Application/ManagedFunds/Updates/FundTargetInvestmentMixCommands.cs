using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;

namespace MyWealthV2.Application.ManagedFunds.Updates;

/// <summary>Fund-update R7: one row of a body, <c>{ category, percent }</c>.</summary>
public sealed record TargetInvestmentMixRowBody(string? Category, decimal? Percent);

/// <summary>Fund-update R8: adds a target investment mix to a fund: the first one with no first day, and every other from a day after
/// today.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class AddFundTargetInvestmentMixCommand : IRequest<Guid>
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public DateOnly? EffectiveFrom { get; init; }

    public IReadOnlyList<TargetInvestmentMixRowBody?>? Rows { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class AddFundTargetInvestmentMixCommandValidator : AbstractValidator<AddFundTargetInvestmentMixCommand>
{
    public AddFundTargetInvestmentMixCommandValidator()
    {
        this.RefuseTenant(command => command.TenantId);
    }
}

public class AddFundTargetInvestmentMixCommandHandler
    : IRequestHandler<AddFundTargetInvestmentMixCommand, Guid>
{
    public Task<Guid> Handle(AddFundTargetInvestmentMixCommand request, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
}

/// <summary>Fund-update R8: replaces the whole of a pending row.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class ChangeFundTargetInvestmentMixCommand : IRequest
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    /// <summary>The row from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid MixId { get; set; }

    public DateOnly? EffectiveFrom { get; init; }

    public IReadOnlyList<TargetInvestmentMixRowBody?>? Rows { get; init; }

    public string? RowVersion { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class ChangeFundTargetInvestmentMixCommandValidator : AbstractValidator<ChangeFundTargetInvestmentMixCommand>
{
    public ChangeFundTargetInvestmentMixCommandValidator()
    {
        RuleFor(command => command.RowVersion).NotEmpty();
        this.RefuseTenant(command => command.TenantId);
    }
}

public class ChangeFundTargetInvestmentMixCommandHandler
    : IRequestHandler<ChangeFundTargetInvestmentMixCommand>
{
    public Task Handle(ChangeFundTargetInvestmentMixCommand request, CancellationToken cancellationToken) => throw new NotImplementedException();
}

/// <summary>Fund-update R8: deletes a pending row.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public record DeleteFundTargetInvestmentMixCommand(Guid FundId, Guid MixId, Guid? TenantId = null) : IRequest;

public class DeleteFundTargetInvestmentMixCommandValidator : AbstractValidator<DeleteFundTargetInvestmentMixCommand>
{
    public DeleteFundTargetInvestmentMixCommandValidator() => this.RefuseTenant(command => command.TenantId);
}

public class DeleteFundTargetInvestmentMixCommandHandler
    : IRequestHandler<DeleteFundTargetInvestmentMixCommand>
{
    public Task Handle(DeleteFundTargetInvestmentMixCommand request, CancellationToken cancellationToken) => throw new NotImplementedException();
}
