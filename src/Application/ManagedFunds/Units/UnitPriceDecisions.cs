using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;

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

/// <summary>Fund-units R29: publishes a held price as it was worked out.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class ReleaseUnitPriceCommand : UnitPriceDecisionCommand
{
    public string? Reason { get; init; }
}

public class ReleaseUnitPriceCommandHandler : IRequestHandler<ReleaseUnitPriceCommand>
{
    public Task Handle(ReleaseUnitPriceCommand request, CancellationToken cancellationToken) => throw new NotImplementedException();
}

/// <summary>Fund-units R30: puts the net asset value a person states on a held record.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class StateUnitPriceValueCommand : UnitPriceDecisionCommand
{
    public decimal? NetAssetValue { get; init; }

    public string? Reason { get; init; }
}

public class StateUnitPriceValueCommandHandler : IRequestHandler<StateUnitPriceValueCommand>
{
    public Task Handle(StateUnitPriceValueCommand request, CancellationToken cancellationToken) => throw new NotImplementedException();
}

/// <summary>Fund-units R30: publishes the price of the stated value. Never by the person who stated it.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class ApproveUnitPriceStatedValueCommand : UnitPriceDecisionCommand;

public class ApproveUnitPriceStatedValueCommandHandler : IRequestHandler<ApproveUnitPriceStatedValueCommand>
{
    public Task Handle(ApproveUnitPriceStatedValueCommand request, CancellationToken cancellationToken) => throw new NotImplementedException();
}

/// <summary>Fund-units R30: takes the stated value off; the record stays held.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class WithdrawUnitPriceStatedValueCommand : UnitPriceDecisionCommand;

public class WithdrawUnitPriceStatedValueCommandHandler : IRequestHandler<WithdrawUnitPriceStatedValueCommand>
{
    public Task Handle(WithdrawUnitPriceStatedValueCommand request, CancellationToken cancellationToken) => throw new NotImplementedException();
}

/// <summary>Fund-units R31: the day has no price, and the fund goes on.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class PassOverUnitPriceCommand : UnitPriceDecisionCommand
{
    public string? Reason { get; init; }
}

public class PassOverUnitPriceCommandHandler : IRequestHandler<PassOverUnitPriceCommand>
{
    public Task Handle(PassOverUnitPriceCommand request, CancellationToken cancellationToken) => throw new NotImplementedException();
}
