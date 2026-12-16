using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.AccountMonitoring;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.AccountMonitoring;

/// <summary>
/// Account-monitoring R25: <c>POST /suspicion-records</c>, the firm's note that a person of the firm formed a suspicion
/// about what a Customer did or asked for. A class whose <see cref="ToString"/> names the Customer and the alerts only,
/// never the grounds (R40).
/// </summary>
[Authorize(Policy = Policies.SuspicionRecordsManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class OpenSuspicionRecordCommand : IRequest<Guid>
{
    public Guid CustomerId { get; init; }

    public DateOnly? FormedOn { get; init; }

    public string? Grounds { get; init; }

    public IReadOnlyList<Guid>? Alerts { get; init; }

    public override string ToString() =>
        $"{nameof(OpenSuspicionRecordCommand)} {{ CustomerId = {CustomerId}, Alerts = [{string.Join(", ", Alerts ?? [])}] }}";
}

public class OpenSuspicionRecordCommandValidator : AbstractValidator<OpenSuspicionRecordCommand>
{
    public OpenSuspicionRecordCommandValidator()
    {
        RuleFor(command => command.FormedOn).NotNull().WithMessage(SuspicionRecord.FormedOnMessage);
        RuleFor(command => command.Grounds)
            .Must(grounds => SuspicionRecord.Text(grounds, SuspicionRecord.GroundsMaxLength) is not null)
            .WithMessage(SuspicionRecord.GroundsMessage);
        RuleFor(command => command.Alerts)
            .Must(alerts => alerts is null || (alerts.Count <= SuspicionRecord.AlertsMax && alerts.Distinct().Count() == alerts.Count))
            .WithMessage(SuspicionRecord.AlertsMessage);
    }
}

public class OpenSuspicionRecordCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<OpenSuspicionRecordCommand, Guid>
{
    public async Task<Guid> Handle(OpenSuspicionRecordCommand request, CancellationToken cancellationToken)
    {
        // R1, R25: a Customer of the caller's Tenant, else 404.
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var named = request.Alerts ?? [];
        var alertIds = await db.MonitoringAlerts.AsNoTracking()
            .Where(alert => named.Contains(alert.PublicId) && alert.CustomerId == customer.Id)
            .Select(alert => alert.Id)
            .ToListAsync(cancellationToken);
        if (alertIds.Count != named.Count)
        {
            throw new ValidationException([new ValidationFailure("Alerts", SuspicionRecord.AlertsMessage)]);
        }

        var now = timeProvider.GetUtcNow();
        var record = SuspicionRecordActions.Act(() => SuspicionRecord.Open(
            customer.TenantId!.Value,
            customer.Id,
            request.FormedOn!.Value,
            request.Grounds,
            alertIds,
            DueDiligenceActions.Caller(currentUser),
            now,
            SuspicionRecordActions.LatestDay(now)));
        db.SuspicionRecords.Add(record);
        await db.SaveChangesAsync(cancellationToken);
        return record.PublicId;
    }
}

/// <summary>
/// Account-monitoring R26: <c>POST /suspicion-records/{id}/decide</c>, <c>Reported</c> with the day and the reference,
/// or <c>NotReported</c> with a note, by one person, while the record is <c>Open</c>. A class whose
/// <see cref="ToString"/> names the record and the decision only, never the reference or the note (R40).
/// </summary>
[Authorize(Policy = Policies.SuspicionRecordsManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DecideSuspicionRecordCommand : IRequest
{
    [JsonIgnore]
    public Guid Id { get; set; }

    public string? Decision { get; init; }

    public DateOnly? ReportedOn { get; init; }

    public string? Reference { get; init; }

    public string? Note { get; init; }

    public string? RowVersion { get; init; }

    public override string ToString() =>
        $"{nameof(DecideSuspicionRecordCommand)} {{ Id = {Id}, Decision = {(DecisionValue(Decision)?.ToString() ?? "?")} }}";

    /// <summary>The decision <paramref name="decision"/> names: <c>Reported</c> or <c>NotReported</c>, else null.</summary>
    public static SuspicionStatus? DecisionValue(string? decision) => decision switch
    {
        nameof(SuspicionStatus.Reported) => SuspicionStatus.Reported,
        nameof(SuspicionStatus.NotReported) => SuspicionStatus.NotReported,
        _ => null
    };
}

public class DecideSuspicionRecordCommandValidator : AbstractValidator<DecideSuspicionRecordCommand>
{
    public DecideSuspicionRecordCommandValidator()
    {
        RuleFor(command => command.Decision)
            .Must(decision => DecideSuspicionRecordCommand.DecisionValue(decision) is not null)
            .WithMessage(SuspicionRecord.DecisionMessage);
        RuleFor(command => command.RowVersion).NotEmpty().WithMessage("RowVersion is required.");
    }
}

public class DecideSuspicionRecordCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<DecideSuspicionRecordCommand>
{
    public async Task Handle(DecideSuspicionRecordCommand request, CancellationToken cancellationToken)
    {
        var record = await db.SuspicionRecords
                         .SingleOrDefaultAsync(row => row.PublicId == request.Id && row.TenantId == currentUser.TenantId, cancellationToken)
                     ?? throw new NotFoundException("Suspicion record", request.Id);
        if (!string.Equals(Convert.ToBase64String(record.RowVersion ?? []), request.RowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }

        var now = timeProvider.GetUtcNow();
        SuspicionRecordActions.Act(() =>
        {
            record.Decide(
                DecideSuspicionRecordCommand.DecisionValue(request.Decision)!.Value,
                request.ReportedOn,
                request.Reference,
                request.Note,
                DueDiligenceActions.Caller(currentUser),
                now,
                SuspicionRecordActions.LatestDay(now));
            return record;
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyException();
        }
    }
}

/// <summary>Account-monitoring R28: <c>GET /suspicion-records</c>, the records of the caller's Tenant, the newest
/// first; <see cref="Status"/> is comma-separated names, or null for all.</summary>
[Authorize(Policy = Policies.SuspicionRecordsManage)]
public sealed record GetSuspicionRecordsQuery(Guid? CustomerId = null, string? Status = null, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<SuspicionRecordDto>>;

public class GetSuspicionRecordsQueryValidator : AbstractValidator<GetSuspicionRecordsQuery>
{
    public const string StatusMessage = "Status must name one or more of Open, Reported and NotReported, comma-separated.";

    public GetSuspicionRecordsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Status)
            .Must(status => ScreeningHitFilters.Names<SuspicionStatus>(status) is not null)
            .WithMessage(StatusMessage);
    }
}

public class GetSuspicionRecordsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetSuspicionRecordsQuery, PagedList<SuspicionRecordDto>>
{
    public async Task<PagedList<SuspicionRecordDto>> Handle(GetSuspicionRecordsQuery request, CancellationToken cancellationToken)
    {
        var statuses = ScreeningHitFilters.Names<SuspicionStatus>(request.Status)
                       ?? throw new ValidationException([new ValidationFailure("Status", GetSuspicionRecordsQueryValidator.StatusMessage)]);
        var query = db.SuspicionRecords.AsNoTracking().Include(record => record.Alerts)
            .Where(record => record.TenantId == currentUser.TenantId && statuses.Contains(record.Status));
        if (request.CustomerId is { } customerId)
        {
            query = query.Where(record => db.Users.Any(user => user.Id == record.CustomerId && user.PublicId == customerId));
        }

        var total = await query.CountAsync(cancellationToken);
        var records = await query
            .OrderByDescending(record => record.OpenedAt).ThenByDescending(record => record.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedList<SuspicionRecordDto>
        {
            Items = await SuspicionRecordView.ItemsAsync(db, records, cancellationToken),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = total
        };
    }
}

/// <summary>Account-monitoring R28: <c>GET /suspicion-records/{id}</c>.</summary>
[Authorize(Policy = Policies.SuspicionRecordsManage)]
public sealed record GetSuspicionRecordByIdQuery(Guid Id) : IRequest<SuspicionRecordDto>;

public class GetSuspicionRecordByIdQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetSuspicionRecordByIdQuery, SuspicionRecordDto>
{
    public async Task<SuspicionRecordDto> Handle(GetSuspicionRecordByIdQuery request, CancellationToken cancellationToken)
    {
        var record = await db.SuspicionRecords.AsNoTracking().Include(row => row.Alerts)
                         .SingleOrDefaultAsync(row => row.PublicId == request.Id && row.TenantId == currentUser.TenantId, cancellationToken)
                     ?? throw new NotFoundException("Suspicion record", request.Id);
        return (await SuspicionRecordView.ItemsAsync(db, [record], cancellationToken))[0];
    }
}

/// <summary>What the writes of a suspicion record share.</summary>
internal static class SuspicionRecordActions
{
    /// <summary>R25, R26: the last day a suspicion or a report may be dated, the day after the current UTC day.</summary>
    public static DateOnly LatestDay(DateTimeOffset now) => DateOnly.FromDateTime(now.UtcDateTime).AddDays(1);

    /// <summary>A refusal of the Domain is 400 at its field.</summary>
    public static T Act<T>(Func<T> act)
    {
        try
        {
            return act();
        }
        catch (SuspicionRecordRefusal refusal)
        {
            throw new ValidationException([new ValidationFailure(refusal.Field, refusal.Message)]);
        }
    }
}
