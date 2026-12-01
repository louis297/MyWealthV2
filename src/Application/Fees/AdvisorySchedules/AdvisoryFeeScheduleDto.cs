using MyWealthV2.Domain.Entities;
using MyWealthV2.Application.Fees.TradeSchedules;

namespace MyWealthV2.Application.Fees.AdvisorySchedules;

/// <summary>Advisory fee schedule item (advisory-fee-accrual §8.1).</summary>
public sealed record AdvisoryFeeScheduleDto(
    Guid Id,
    string Currency,
    DateOnly EffectiveFrom,
    IReadOnlyList<FeeBandDto> Bands,
    bool InEffect,
    string RowVersion)
{
    public static AdvisoryFeeScheduleDto From(AdvisoryFeeSchedule schedule, DateOnly today) =>
        new(
            schedule.PublicId,
            schedule.Currency,
            schedule.EffectiveFrom,
            schedule.Bands.Select(band => new FeeBandDto(band.From, band.RatePercent)).ToList(),
            schedule.IsInEffect(today),
            Convert.ToBase64String(schedule.RowVersion ?? []));
}

public sealed record CreatedAdvisoryFeeScheduleDto(Guid Id);
