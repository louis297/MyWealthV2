using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.AccountMonitoring;

/// <summary>
/// Account-monitoring R21 to R24: <c>POST /monitoring-alerts/close</c>, one person closes 1 to 50 open alerts of one
/// Customer with an outcome and a note, all or none. <c>Unexplained</c> raises a review reason of the kind
/// <c>MonitoringAlert</c> for each alert on an approved record. A class whose <see cref="ToString"/> names the alerts
/// and the outcome only, never the note (R40).
/// </summary>
[Authorize(Policy = Policies.MonitoringAlertsManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class CloseMonitoringAlertsCommand : IRequest
{
    public const int AlertsMax = 50;

    public const string AlertsMessage = "Alerts must name open alerts of one customer.";

    public const string OutcomeMessage = "Outcome must be Explained or Unexplained.";

    public IReadOnlyList<Guid>? Alerts { get; init; }

    public string? Outcome { get; init; }

    public string? Note { get; init; }

    public override string ToString() =>
        $"{nameof(CloseMonitoringAlertsCommand)} {{ Alerts = [{string.Join(", ", Alerts ?? [])}], Outcome = {(OutcomeValue(Outcome)?.ToString() ?? "?")} }}";

    /// <summary>The outcome <paramref name="outcome"/> names, by its exact name, or null.</summary>
    public static AlertOutcome? OutcomeValue(string? outcome) =>
        Enum.GetValues<AlertOutcome>().Where(value => value.ToString() == outcome).Select(value => (AlertOutcome?)value).FirstOrDefault();
}

public class CloseMonitoringAlertsCommandValidator : AbstractValidator<CloseMonitoringAlertsCommand>
{
    public CloseMonitoringAlertsCommandValidator()
    {
        RuleFor(command => command.Alerts)
            .Must(alerts => alerts is { Count: >= 1 and <= CloseMonitoringAlertsCommand.AlertsMax }
                            && alerts.Distinct().Count() == alerts.Count)
            .WithMessage(CloseMonitoringAlertsCommand.AlertsMessage);
        RuleFor(command => command.Outcome)
            .Must(outcome => CloseMonitoringAlertsCommand.OutcomeValue(outcome) is not null)
            .WithMessage(CloseMonitoringAlertsCommand.OutcomeMessage);
        RuleFor(command => command.Note).Must(note => MonitoringAlert.Text(note) is not null).WithMessage(MonitoringAlert.NoteMessage);
    }
}

public class CloseMonitoringAlertsCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<CloseMonitoringAlertsCommand>
{
    public async Task Handle(CloseMonitoringAlertsCommand request, CancellationToken cancellationToken)
    {
        var ids = request.Alerts!;
        var outcome = CloseMonitoringAlertsCommand.OutcomeValue(request.Outcome)!.Value;

        // R21: each an open alert of the caller's Tenant, all of one Customer; else nothing is written.
        var alerts = await db.MonitoringAlerts
            .Where(alert => ids.Contains(alert.PublicId)
                            && alert.TenantId == currentUser.TenantId
                            && alert.Status == MonitoringAlertStatus.Open)
            .ToListAsync(cancellationToken);
        if (alerts.Count != ids.Count || alerts.Select(alert => alert.CustomerId).Distinct().Count() != 1)
        {
            throw new ValidationException([new ValidationFailure("Alerts", CloseMonitoringAlertsCommand.AlertsMessage)]);
        }

        var by = DueDiligenceActions.Caller(currentUser);
        var at = timeProvider.GetUtcNow();
        foreach (var alert in alerts)
        {
            alert.Close(outcome, request.Note, by, at);
        }

        // R23: an alert that is not explained makes an approved record due for review; a record that is not approved
        // gets no reason, and the alert is closed all the same.
        if (outcome == AlertOutcome.Unexplained
            && await ReviewReader.ApprovedAsync(db, alerts[0].CustomerId, cancellationToken) is { } approved)
        {
            foreach (var alert in alerts)
            {
                db.DueDiligenceReviewReasons.Add(
                    DueDiligenceReviewReason.RaiseForAlert(approved.TenantId, approved.RecordId, approved.SubmissionId, alert.Id, at));
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
