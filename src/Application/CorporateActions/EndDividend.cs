using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.CorporateActions;

/// <summary>Dividends R67: a TenantAdmin proposes to end a dividend that will not be paid as it is recorded.</summary>
[Authorize(Policy = Policies.CorporateActionsManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ProposeDividendEndCommand : IRequest
{
    [JsonIgnore]
    public Guid Id { get; set; }

    public string? RowVersion { get; init; }

    public string? Reason { get; init; }
}

/// <summary>Dividends R67: a TenantAdmin takes an open proposal back.</summary>
[Authorize(Policy = Policies.CorporateActionsManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class WithdrawDividendEndCommand : IRequest
{
    [JsonIgnore]
    public Guid Id { get; set; }

    public string? RowVersion { get; init; }
}

/// <summary>Dividends R68: a second TenantAdmin ends the dividend.</summary>
[Authorize(Policy = Policies.CorporateActionsManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ApproveDividendEndCommand : IRequest
{
    [JsonIgnore]
    public Guid Id { get; set; }

    public string? RowVersion { get; init; }
}

public class ProposeDividendEndCommandHandler : IRequestHandler<ProposeDividendEndCommand>
{
    public Task Handle(ProposeDividendEndCommand request, CancellationToken cancellationToken) => throw new NotImplementedException();
}

public class WithdrawDividendEndCommandHandler : IRequestHandler<WithdrawDividendEndCommand>
{
    public Task Handle(WithdrawDividendEndCommand request, CancellationToken cancellationToken) => throw new NotImplementedException();
}

public class ApproveDividendEndCommandHandler : IRequestHandler<ApproveDividendEndCommand>
{
    public Task Handle(ApproveDividendEndCommand request, CancellationToken cancellationToken) => throw new NotImplementedException();
}
