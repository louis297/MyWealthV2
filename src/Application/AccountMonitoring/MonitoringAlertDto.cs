using System.Text.Json;
using System.Text.Json.Serialization;

namespace MyWealthV2.Application.AccountMonitoring;

/// <summary>Account-monitoring §8.1: a person or a Customer, by PublicId and name.</summary>
public sealed record MonitoringPersonDto(Guid Id, string Name);

/// <summary>Account-monitoring R34: the fact an alert is about.</summary>
public sealed record AlertSubjectDto(string Kind, Guid Id);

/// <summary>Account-monitoring R21: how an alert was closed.</summary>
public sealed record AlertClosingDto(string Outcome, MonitoringPersonDto By, DateTimeOffset At, string Note);

/// <summary>Account-monitoring R34, §8.1: the item of an alert.</summary>
public sealed class MonitoringAlertDto
{
    public required Guid Id { get; init; }

    public required MonitoringPersonDto Customer { get; init; }

    public required Guid? AccountId { get; init; }

    public required string Rule { get; init; }

    public required string Status { get; init; }

    public required DateTimeOffset RaisedAt { get; init; }

    public required MonitoringPersonDto? RaisedBy { get; init; }

    public required string? Note { get; init; }

    public required AlertSubjectDto? Subject { get; init; }

    public required string? Band { get; init; }

    public required JsonElement? Detail { get; init; }

    public required AlertClosingDto? Closed { get; init; }

    /// <summary>R23: the review reason the closing raised, or null.</summary>
    public required Guid? ReviewReason { get; init; }

    /// <summary>R28: the suspicion records that name the alert, for a caller who holds <c>suspicion-records.manage</c>;
    /// left out for any other.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<Guid>? SuspicionRecords { get; init; }
}
