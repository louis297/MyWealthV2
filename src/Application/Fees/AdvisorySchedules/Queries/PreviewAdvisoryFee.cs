using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Fees.TradeSchedules;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ValueObjects;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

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

public class PreviewAdvisoryFeeQueryValidator : AbstractValidator<PreviewAdvisoryFeeQuery>
{
    public const int MaxValues = 5;

    public PreviewAdvisoryFeeQueryValidator()
    {
        RuleFor(query => query.TenantId).Null().WithMessage("TenantId cannot be set on a preview.");
        RuleFor(query => query.Currency).NotEmpty();
        RuleFor(query => query.Bands).NotNull();
        RuleFor(query => query.Values)
            .NotNull()
            .Must(values => values is { Count: >= 1 and <= MaxValues })
            .WithMessage($"Send 1 to {MaxValues} values.");
        RuleForEach(query => query.Values)
            .Must(value => value > 0m && FeeBands.HasAtMostDecimals(value, 4))
            .WithMessage("Each value must be above 0 with at most 4 decimals.");
    }
}

public class PreviewAdvisoryFeeQueryHandler(ICurrencyCatalog catalog)
    : IRequestHandler<PreviewAdvisoryFeeQuery, AdvisoryFeePreviewDto>
{
    public Task<AdvisoryFeePreviewDto> Handle(PreviewAdvisoryFeeQuery request, CancellationToken cancellationToken)
    {
        var currency = catalog.TryGet(request.Currency!.Trim());
        if (currency is null || !currency.IsActive)
        {
            throw new ValidationException([
                new ValidationFailure(nameof(PreviewAdvisoryFeeQuery.Currency), "Currency must be an enabled catalog code.")
            ]);
        }

        var failures = TradeFeeScheduleRules.CheckBands(request.Bands, currency.DecimalPlaces);
        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        var bands = FeeBands.Create(TradeFeeScheduleRules.ToBands(request.Bands!), currency.DecimalPlaces);
        var items = request.Values!
            .Select(value => AdvisoryFeeSchedule.Preview(bands, value))
            .Select(preview => new AdvisoryFeePreviewItemDto(
                preview.Value,
                preview.Bands.Select(band => new AdvisoryFeePreviewBandDto(band.From, band.RatePercent, band.Slice, band.Fee)).ToList(),
                preview.AnnualFee,
                preview.EffectiveRatePercent,
                preview.DailyAccrual))
            .ToList();
        return Task.FromResult(new AdvisoryFeePreviewDto(currency.Code, items));
    }
}

public sealed record AdvisoryFeePreviewDto(string Currency, IReadOnlyList<AdvisoryFeePreviewItemDto> Items);

public sealed record AdvisoryFeePreviewItemDto(
    decimal Value,
    IReadOnlyList<AdvisoryFeePreviewBandDto> Bands,
    decimal AnnualFee,
    decimal EffectiveRatePercent,
    decimal DailyAccrual);

public sealed record AdvisoryFeePreviewBandDto(decimal From, decimal RatePercent, decimal Slice, decimal Fee);
