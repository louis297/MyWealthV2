using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Reports;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.AdviserBalances;

public static class AdviserBalancesBinder
{
    public const string Code = "adviser-balances";

    public const string PastDateMessage = "A report for a past date can be made up to the day before yesterday (UTC).";

    public const string PastDateClosedAccountsMessage =
        "A report for a past date includes every account that held cash or holdings on that day.";

    public const string ScheduleDateMessage = "A schedule names no date. Send period for the balances at the end of a period.";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static AdviserBalancesBinding Bind(
        JsonElement parameters, UserRole role, Guid? callerPublicId, AdviserBalancesBindMode mode)
    {
        AdviserBalancesInput input;
        try
        {
            input = parameters.Deserialize<AdviserBalancesInput>(Options)
                    ?? throw Unknown();
        }
        catch (JsonException exception) when (exception.Message.Contains("could not be mapped", StringComparison.OrdinalIgnoreCase))
        {
            throw Unknown();
        }
        catch (JsonException)
        {
            throw new ValidationException([
                new ValidationFailure("parameters", "parameters are not valid.")
            ]);
        }

        Guid adviserId;
        if (input.AdviserId is null || input.AdviserId == Guid.Empty)
        {
            if (role == UserRole.Adviser && callerPublicId is Guid self && self != Guid.Empty)
            {
                adviserId = self;
            }
            else
            {
                throw new ValidationException([
                    new ValidationFailure("adviserId", "adviserId is required.")
                ]);
            }
        }
        else
        {
            adviserId = input.AdviserId.Value;
        }

        var includeClosedAccounts = input.IncludeClosedAccounts ?? false;
        var date = BindDate(input, mode);
        var period = BindPeriod(input, mode);
        var snapshot = Snapshot(adviserId, includeClosedAccounts, period is null ? null : input.Period, date);
        return new AdviserBalancesBinding(adviserId, includeClosedAccounts, snapshot, date, period);
    }

    /// <summary>
    /// Report-schedule-period R15, R17: the snapshot of a run of a schedule with a schedule period on
    /// <paramref name="runDay"/>, the report of the end of the last day of the period.
    /// </summary>
    public static string RunSnapshot(AdviserBalancesBinding schedule, DateOnly runDay)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        var period = schedule.Period ?? throw new InvalidOperationException("The schedule names no schedule period.");
        return Snapshot(schedule.AdviserId, includeClosedAccounts: false, period: null, SchedulePeriods.Resolve(period, runDay).Last);
    }

    private static string Snapshot(Guid adviserId, bool includeClosedAccounts, string? period, DateOnly? date) =>
        JsonSerializer.Serialize(
            new AdviserBalancesSnapshot(
                adviserId,
                includeClosedAccounts,
                period,
                date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            Options);

    /// <summary>
    /// Report-schedule-period R8, R15: a schedule may name a schedule period, never with closed accounts; a request by
    /// hand names none; a stored schedule is bound as it was stored.
    /// </summary>
    private static SchedulePeriod? BindPeriod(AdviserBalancesInput input, AdviserBalancesBindMode mode)
    {
        if (mode.Kind == AdviserBalancesBindKind.Request)
        {
            SchedulePeriodParameter.RefuseOnRequest(input.Period);
            return null;
        }

        if (input.Period is not { } name)
        {
            return null;
        }

        var period = SchedulePeriodParameter.Parse(name);
        if (mode.Kind == AdviserBalancesBindKind.Schedule && input.IncludeClosedAccounts == true)
        {
            throw Invalid("includeClosedAccounts", PastDateClosedAccountsMessage);
        }

        return period;
    }

    /// <summary>Valuation-history R16, R20: the optional end of a past day. A request may name a day up to the last
    /// final day of its moment and not include closed accounts with it; a schedule names none, and may name a schedule
    /// period instead; a stored snapshot is bound as it was stored.</summary>
    private static DateOnly? BindDate(AdviserBalancesInput input, AdviserBalancesBindMode mode)
    {
        if (input.Date is null)
        {
            return null;
        }

        if (mode.Kind == AdviserBalancesBindKind.Schedule)
        {
            throw Invalid("date", ScheduleDateMessage);
        }

        if (MarketDataDates.Parse(input.Date) is not { } date)
        {
            throw Invalid("date", $"date {MarketDataDates.FormatMessage}");
        }

        if (mode.Kind == AdviserBalancesBindKind.Request)
        {
            if (date > mode.LastFinalDay)
            {
                throw Invalid("date", PastDateMessage);
            }

            if (input.IncludeClosedAccounts == true)
            {
                throw Invalid("includeClosedAccounts", PastDateClosedAccountsMessage);
            }
        }

        return date;
    }

    private static ValidationException Invalid(string key, string message) => new([new ValidationFailure(key, message)]);

    private static ValidationException Unknown() =>
        new([new ValidationFailure("parameters", "unknown field.")]);

    private sealed record AdviserBalancesSnapshot(
        Guid AdviserId,
        bool IncludeClosedAccounts,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Period,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Date);

    private sealed class AdviserBalancesInput
    {
        public Guid? AdviserId { get; set; }

        public bool? IncludeClosedAccounts { get; set; }

        public string? Period { get; set; }

        public string? Date { get; set; }
    }
}
