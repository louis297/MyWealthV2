using System.Text.Json;
using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Fees.TradeSchedules;

namespace MyWealthV2.Application.Fees.AdvisorySchedules.Commands;

/// <summary>Replace a pending advisory fee schedule row (advisory-fee-accrual R6). <c>currency</c> is immutable.</summary>
[Authorize(Policy = Policies.FeesManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class UpdateAdvisoryFeeScheduleCommand : IRequest
{
    [JsonIgnore]
    public Guid Id { get; set; }

    public DateOnly? EffectiveFrom { get; init; }

    public List<FeeBandInput>? Bands { get; init; }

    public string? RowVersion { get; init; }

    public JsonElement? Currency { get; init; }

    public JsonElement? TenantId { get; init; }
}

public class UpdateAdvisoryFeeScheduleCommandHandler : IRequestHandler<UpdateAdvisoryFeeScheduleCommand>
{
    public Task Handle(UpdateAdvisoryFeeScheduleCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
