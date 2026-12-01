using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Domain.AdvisoryFees;

/// <summary>Advisory-fee-accrual R12: what a set of bands charges on one account value. <see cref="Bands"/> are the
/// bands whose start is below the value, each with its slice and its fee of a year; <see cref="AnnualFee"/> is their
/// exact sum.</summary>
public sealed record AdvisoryFeePreview(
    decimal Value,
    IReadOnlyList<FeeBandSlice> Bands,
    decimal AnnualFee,
    decimal EffectiveRatePercent,
    decimal DailyAccrual);
