using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Domain.Reports;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.CustomerTransactions;

public static class CustomerTransactionsBinder
{
    public const string Code = "customer-transactions";

    public const string PeriodAndDatesMessage = "Send period, or from and to, not both.";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    /// <summary>
    /// The parameters of a request by hand, and the stored snapshot of an execution: <c>customerId</c>, <c>from</c> and
    /// <c>to</c>. A schedule period is refused (report-schedule-period R8).
    /// </summary>
    public static CustomerTransactionsBinding Bind(JsonElement parameters)
    {
        var input = Read(parameters);
        var customerId = RequireCustomer(input);
        SchedulePeriodParameter.RefuseOnRequest(input.Period);
        var (from, to) = RequireDates(input);
        return Dates(customerId, from, to, input.IncludeClosedAccounts ?? false);
    }

    /// <summary>
    /// Report-schedule-period R11: the parameters of a schedule, which name a schedule period or both dates. The snapshot
    /// keeps <c>period</c> only when it was sent (R10).
    /// </summary>
    public static CustomerTransactionsScheduleBinding BindSchedule(JsonElement parameters)
    {
        var input = Read(parameters);
        var customerId = RequireCustomer(input);
        var includeClosedAccounts = input.IncludeClosedAccounts ?? false;
        if (input.Period is { } name)
        {
            if (input.From is not null || input.To is not null)
                throw SchedulePeriodParameter.Failure(PeriodAndDatesMessage);

            var period = SchedulePeriodParameter.Parse(name);
            var snapshot = JsonSerializer.Serialize(
                new SchedulePeriodSnapshot(customerId, name, includeClosedAccounts), Options);
            return new CustomerTransactionsScheduleBinding(customerId, period, null, null, includeClosedAccounts, snapshot);
        }

        var (from, to) = RequireDates(input);
        var dates = Dates(customerId, from, to, includeClosedAccounts);
        return new CustomerTransactionsScheduleBinding(customerId, null, from, to, includeClosedAccounts, dates.SnapshotJson);
    }

    /// <summary>
    /// Report-schedule-period R17: the snapshot of a run of a schedule with a schedule period on <paramref name="runDay"/>,
    /// with the first and the last day of the period, in the shape of a request by hand.
    /// </summary>
    public static string RunSnapshot(CustomerTransactionsScheduleBinding schedule, DateOnly runDay)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        var period = schedule.Period ?? throw new InvalidOperationException("The schedule names no schedule period.");
        var days = SchedulePeriods.Resolve(period, runDay);
        return Dates(schedule.CustomerId, days.First, days.Last, schedule.IncludeClosedAccounts).SnapshotJson;
    }

    private static CustomerTransactionsBinding Dates(Guid customerId, DateOnly from, DateOnly to, bool includeClosedAccounts)
    {
        var snapshot = JsonSerializer.Serialize(
            new CustomerTransactionsSnapshot(customerId, from, to, includeClosedAccounts),
            Options);
        return new CustomerTransactionsBinding(customerId, from, to, includeClosedAccounts, snapshot);
    }

    private static CustomerTransactionsInput Read(JsonElement parameters)
    {
        try
        {
            return parameters.Deserialize<CustomerTransactionsInput>(Options)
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
    }

    private static Guid RequireCustomer(CustomerTransactionsInput input)
    {
        if (input.CustomerId is null || input.CustomerId == Guid.Empty)
        {
            throw new ValidationException([
                new ValidationFailure("customerId", "customerId is required.")
            ]);
        }

        return input.CustomerId.Value;
    }

    private static (DateOnly From, DateOnly To) RequireDates(CustomerTransactionsInput input)
    {
        if (input.From is null)
        {
            throw new ValidationException([
                new ValidationFailure("from", "from is required.")
            ]);
        }

        if (input.To is null)
        {
            throw new ValidationException([
                new ValidationFailure("to", "to is required.")
            ]);
        }

        if (input.From > input.To)
        {
            throw new ValidationException([
                new ValidationFailure("from", "from must be on or before to.")
            ]);
        }

        return (input.From.Value, input.To.Value);
    }

    private static ValidationException Unknown() =>
        new([new ValidationFailure("parameters", "unknown field.")]);

    private sealed record CustomerTransactionsSnapshot(
        Guid CustomerId,
        DateOnly From,
        DateOnly To,
        bool IncludeClosedAccounts);

    private sealed record SchedulePeriodSnapshot(
        Guid CustomerId,
        string Period,
        bool IncludeClosedAccounts);

    private sealed class CustomerTransactionsInput
    {
        public Guid? CustomerId { get; set; }

        public string? Period { get; set; }

        public DateOnly? From { get; set; }

        public DateOnly? To { get; set; }

        public bool? IncludeClosedAccounts { get; set; }
    }
}
