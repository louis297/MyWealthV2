using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.Users;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AccountMonitoring;


/// <summary>
/// Account-monitoring R15: <c>POST /monitoring-alerts</c>, an alert a person of the firm raises by hand, with the
/// Customer, an optional Account and a note. A class whose <see cref="ToString"/> names the ids only, never the note (R40).
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RaiseMonitoringAlertCommand : IRequest<Guid>
{
    public const string AccountMessage = "AccountId must be an account of this customer.";

    public Guid CustomerId { get; init; }

    public Guid? AccountId { get; init; }

    public string? Note { get; init; }

    public override string ToString() =>
        $"{nameof(RaiseMonitoringAlertCommand)} {{ CustomerId = {CustomerId}, AccountId = {AccountId} }}";
}

public class RaiseMonitoringAlertCommandValidator : AbstractValidator<RaiseMonitoringAlertCommand>
{
    public RaiseMonitoringAlertCommandValidator()
    {
        RuleFor(command => command.Note).Must(note => MonitoringAlert.Text(note) is not null).WithMessage(MonitoringAlert.NoteMessage);
    }
}

public class RaiseMonitoringAlertCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<RaiseMonitoringAlertCommand, Guid>
{
    public async Task<Guid> Handle(RaiseMonitoringAlertCommand request, CancellationToken cancellationToken)
    {
        // R1, R15: a Customer in the caller's scope, else 404.
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        int? accountId = null;
        if (request.AccountId is { } accountPublicId)
        {
            accountId = await db.Accounts.AsNoTracking()
                            .Where(account => account.PublicId == accountPublicId && account.CustomerId == customer.Id)
                            .Select(account => (int?)account.Id)
                            .SingleOrDefaultAsync(cancellationToken)
                        ?? throw new ValidationException([new ValidationFailure("AccountId", RaiseMonitoringAlertCommand.AccountMessage)]);
        }

        var alert = MonitoringAlert.RaiseByPerson(
            customer.TenantId!.Value,
            customer.Id,
            accountId,
            DueDiligenceActions.Caller(currentUser),
            request.Note,
            timeProvider.GetUtcNow());
        db.MonitoringAlerts.Add(alert);
        await db.SaveChangesAsync(cancellationToken);
        return alert.PublicId;
    }
}
