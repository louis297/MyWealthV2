using System.Text.Json;
using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.Orders.Commands;

/// <summary>Broken-trade-retry R5: a TenantAdmin has a break held with <c>PeriodClosed</c> tried again after a
/// reopening that takes the fill out of the closed period.</summary>
[Authorize(Policy = Policies.TransactionsAdjust)]
public sealed class RetryBrokenFillCommand : IRequest
{
    [JsonIgnore]
    public Guid Id { get; set; }

    [JsonIgnore]
    public Guid FillId { get; set; }

    public string? RowVersion { get; init; }

    public JsonElement? TenantId { get; init; }
}

public class RetryBrokenFillCommandValidator : AbstractValidator<RetryBrokenFillCommand>
{
}

public class RetryBrokenFillCommandHandler : IRequestHandler<RetryBrokenFillCommand>
{
    public Task Handle(RetryBrokenFillCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
