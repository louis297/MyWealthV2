using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;

namespace MyWealthV2.Application.ManagedFunds.Income;

/// <summary>Fund-income R5: states the day from which a fund is a multi-rate PIE, a day after today.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class StateFundTaxSettingsCommand : IRequest<Guid>
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public DateOnly? MultiRatePieFrom { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class StateFundTaxSettingsCommandValidator : AbstractValidator<StateFundTaxSettingsCommand>
{
    public StateFundTaxSettingsCommandValidator()
    {
        RuleFor(command => command.MultiRatePieFrom).NotNull();
        this.RefuseTenant(command => command.TenantId);
    }
}

public class StateFundTaxSettingsCommandHandler
    : IRequestHandler<StateFundTaxSettingsCommand, Guid>
{
    public Task<Guid> Handle(StateFundTaxSettingsCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

/// <summary>Fund-income R5: states another day in the place of one that has not come.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class ChangeFundTaxSettingsCommand : IRequest
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public DateOnly? MultiRatePieFrom { get; init; }

    public string? RowVersion { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class ChangeFundTaxSettingsCommandValidator : AbstractValidator<ChangeFundTaxSettingsCommand>
{
    public ChangeFundTaxSettingsCommandValidator()
    {
        RuleFor(command => command.MultiRatePieFrom).NotNull();
        RuleFor(command => command.RowVersion).NotEmpty();
        this.RefuseTenant(command => command.TenantId);
    }
}

public class ChangeFundTaxSettingsCommandHandler
    : IRequestHandler<ChangeFundTaxSettingsCommand>
{
    public Task Handle(ChangeFundTaxSettingsCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

/// <summary>Fund-income R5: deletes the settings of a day that has not come.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public record DeleteFundTaxSettingsCommand(Guid FundId, Guid? TenantId = null) : IRequest;

public class DeleteFundTaxSettingsCommandValidator : AbstractValidator<DeleteFundTaxSettingsCommand>
{
    public DeleteFundTaxSettingsCommandValidator() => this.RefuseTenant(command => command.TenantId);
}

public class DeleteFundTaxSettingsCommandHandler
    : IRequestHandler<DeleteFundTaxSettingsCommand>
{
    public Task Handle(DeleteFundTaxSettingsCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
