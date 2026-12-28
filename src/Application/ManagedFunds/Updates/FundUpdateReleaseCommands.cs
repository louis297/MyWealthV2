using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.ManagedFunds.Updates;

/// <summary>Fund-update R40: an execution of the Fund Update becomes the fund update of its quarter, which others read. It takes the place
/// of the one that was.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class ReleaseFundUpdateCommand : IRequest
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    /// <summary>The quarter end from the route. Not read from the body.</summary>
    [JsonIgnore]
    public string QuarterEnd { get; set; } = string.Empty;

    public Guid? ExecutionId { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class ReleaseFundUpdateCommandHandler : IRequestHandler<ReleaseFundUpdateCommand>
{
    public Task Handle(ReleaseFundUpdateCommand request, CancellationToken cancellationToken) => throw new NotImplementedException();
}

/// <summary>Fund-update R41: the current release of a quarter ends, and the quarter has none.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class WithdrawFundUpdateCommand : IRequest
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    /// <summary>The quarter end from the route. Not read from the body.</summary>
    [JsonIgnore]
    public string QuarterEnd { get; set; } = string.Empty;

    public string? Reason { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class WithdrawFundUpdateCommandHandler : IRequestHandler<WithdrawFundUpdateCommand>
{
    public Task Handle(WithdrawFundUpdateCommand request, CancellationToken cancellationToken) => throw new NotImplementedException();
}
