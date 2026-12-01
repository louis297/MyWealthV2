using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Fees.TradeSchedules;

namespace MyWealthV2.Application.Fees.AdvisorySchedules.Queries;

/// <summary>
/// Advisory-fee-accrual R10–R12: what a set of bands that is not saved charges on up to 5 account values. Reads no
/// schedule row, no Account and no cut-off date; writes nothing.
/// </summary>
[Authorize(Policy = Policies.FeesRead)]
public class PreviewAdvisoryFeeQuery : IRequest<AdvisoryFeePreviewDto>
{
    /// <summary>Not part of the body for any caller (R10).</summary>
    public Guid? TenantId { get; init; }

    public string? Currency { get; init; }

    public List<FeeBandInput>? Bands { get; init; }

    public List<decimal>? Values { get; init; }
}

public class PreviewAdvisoryFeeQueryHandler : IRequestHandler<PreviewAdvisoryFeeQuery, AdvisoryFeePreviewDto>
{
    public Task<AdvisoryFeePreviewDto> Handle(PreviewAdvisoryFeeQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

public sealed record AdvisoryFeePreviewDto(string Currency, IReadOnlyList<AdvisoryFeePreviewItemDto> Items);

public sealed record AdvisoryFeePreviewItemDto(
    decimal Value,
    IReadOnlyList<AdvisoryFeePreviewBandDto> Bands,
    decimal AnnualFee,
    decimal EffectiveRatePercent,
    decimal DailyAccrual);

public sealed record AdvisoryFeePreviewBandDto(decimal From, decimal RatePercent, decimal Slice, decimal Fee);
