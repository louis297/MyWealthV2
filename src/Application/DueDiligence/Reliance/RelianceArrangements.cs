using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using ConcurrencyException = MyWealthV2.Application.Common.Exceptions.ConcurrencyException;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.DueDiligence.Reliance;

/// <summary>Due-diligence-reliance R8: <c>POST /reliance-arrangements</c>. A class whose <see cref="ToString"/> names
/// nothing of the body (R37).</summary>
[Authorize(Policy = Policies.RelianceArrangementsManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class CreateRelianceArrangementCommand : IRequest<Guid>
{
    public string? Direction { get; init; }

    public string? Basis { get; init; }

    public string? FirmName { get; init; }

    public string? Country { get; init; }

    public string? Registration { get; init; }

    public string? AgreedOn { get; init; }

    public string? Note { get; init; }

    public override string ToString() => nameof(CreateRelianceArrangementCommand);
}

/// <summary>Due-diligence-reliance R9: <c>PUT /reliance-arrangements/{id}</c>. A class whose <see cref="ToString"/>
/// names the arrangement only (R37).</summary>
[Authorize(Policy = Policies.RelianceArrangementsManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class ChangeRelianceArrangementCommand : IRequest
{
    [JsonIgnore]
    public Guid Id { get; set; }

    public string? FirmName { get; init; }

    public string? Country { get; init; }

    public string? Registration { get; init; }

    public string? AgreedOn { get; init; }

    public string? Note { get; init; }

    public string? RowVersion { get; init; }

    public override string ToString() => $"{nameof(ChangeRelianceArrangementCommand)} {{ Id = {Id} }}";
}

/// <summary>Due-diligence-reliance R10: <c>POST /reliance-arrangements/{id}/end</c>. A class whose
/// <see cref="ToString"/> names the arrangement only (R37).</summary>
[Authorize(Policy = Policies.RelianceArrangementsManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class EndRelianceArrangementCommand : IRequest
{
    [JsonIgnore]
    public Guid Id { get; set; }

    public string? EndedOn { get; init; }

    public string? Note { get; init; }

    public string? RowVersion { get; init; }

    public override string ToString() => $"{nameof(EndRelianceArrangementCommand)} {{ Id = {Id} }}";
}

/// <summary>R11: <c>GET /reliance-arrangements</c>, with its filters as typed.</summary>
[Authorize(Policy = RelianceArrangementReads.Policy)]
public class GetRelianceArrangementsQuery : IRequest<PagedList<RelianceArrangementDto>>
{
    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;

    public string? Direction { get; init; }

    public string? Status { get; init; }

    public string? Basis { get; init; }

    public string? Search { get; init; }

    public override string ToString() => nameof(GetRelianceArrangementsQuery);
}

/// <summary>R11: <c>GET /reliance-arrangements/{id}</c>.</summary>
[Authorize(Policy = RelianceArrangementReads.Policy)]
public record GetRelianceArrangementQuery(Guid Id) : IRequest<RelianceArrangementDto>;

/// <summary>R1: who reads the arrangements: a holder of the permission, and everyone who prepares records.</summary>
public static class RelianceArrangementReads
{
    public const string Policy = Policies.RelianceArrangementsManage + "," + Policies.CustomersManage + ","
                                 + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage;

    public const string RowVersionMessage = "RowVersion is required.";

    /// <summary>Each refusal at its field, as a 400.</summary>
    public static void Refuse(IReadOnlyList<DueDiligenceRefusal> refusals)
    {
        if (refusals.Count > 0)
        {
            throw new ValidationException(refusals.DistinctBy(refusal => refusal.Field)
                .Select(refusal => new ValidationFailure(refusal.Field, refusal.Message))
                .ToArray());
        }
    }

    /// <summary>R9, R10: a stale row version is a 409.</summary>
    public static void EnsureRowVersion(RelianceArrangement arrangement, string? rowVersion)
    {
        if (!string.Equals(Convert.ToBase64String(arrangement.RowVersion), rowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }
    }

    /// <summary>Saves, with a write that another request overtook as a 409.</summary>
    public static async Task SaveAsync(IApplicationDbContext db, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyException();
        }
    }

    /// <summary>The current UTC day.</summary>
    public static DateOnly Today(TimeProvider time) => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    /// <summary>R11: the comma-separated names of <c>basis</c>, or null when one is no name.</summary>
    public static IReadOnlyList<RelianceBasis>? BasesOf(string basis)
    {
        var bases = new List<RelianceBasis>();
        foreach (var name in basis.Split(','))
        {
            if (!EvidenceBodies.TryParseEnum<RelianceBasis>(name.Trim(), out var value))
            {
                return null;
            }

            bases.Add(value);
        }

        return bases;
    }

    /// <summary>R1: the arrangement <paramref name="id"/> of the caller's Tenant, under the tenant filter; else 404.</summary>
    public static async Task<RelianceArrangement> ArrangementAsync(
        IApplicationDbContext db, Guid id, bool tracked, CancellationToken cancellationToken)
    {
        var arrangements = tracked ? db.RelianceArrangements : db.RelianceArrangements.AsNoTracking();
        return await arrangements.SingleOrDefaultAsync(row => row.PublicId == id, cancellationToken)
               ?? throw new NotFoundException("RelianceArrangement", id);
    }

    /// <summary>R11: the items of <paramref name="arrangements"/>, with the people they kept and their counts.</summary>
    public static async Task<IReadOnlyList<RelianceArrangementDto>> ItemsAsync(
        IApplicationDbContext db, IReadOnlyList<RelianceArrangement> arrangements, CancellationToken cancellationToken)
    {
        var userIds = arrangements.Select(row => row.CreatedByUserId)
            .Concat(arrangements.Where(row => row.EndedByUserId != null).Select(row => row.EndedByUserId!.Value))
            .Distinct()
            .ToList();
        var people = await db.Users.AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.PublicId, cancellationToken);

        // R11: the verifications in force that name each arrangement, and those whose records are awaited.
        var ids = arrangements.Select(row => row.Id).ToList();
        var counts = await db.IdentityVerifications.AsNoTracking()
            .Where(row => row.RelianceArrangementId != null && ids.Contains(row.RelianceArrangementId.Value)
                          && row.WithdrawnAt == null)
            .GroupBy(row => row.RelianceArrangementId!.Value)
            .Select(group => new
            {
                Id = group.Key,
                InForce = group.Count(),
                Awaited = group.Count(row => row.RecordsRequestedOn != null && row.RecordsReceivedOn == null)
            })
            .ToDictionaryAsync(row => row.Id, cancellationToken);

        // R11: the reliance files made for each arrangement.
        var files = await db.DueDiligenceFileExports.AsNoTracking()
            .Where(row => row.RelianceArrangementId != null && ids.Contains(row.RelianceArrangementId.Value))
            .GroupBy(row => row.RelianceArrangementId!.Value)
            .Select(group => new { Id = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Id, row => row.Count, cancellationToken);
        return arrangements.Select(row => new RelianceArrangementDto(
                row.PublicId,
                row.Direction.ToString(),
                row.Basis.ToString(),
                row.FirmName,
                row.Country,
                Domain.Instruments.Countries.All.Single(country => country.Code == row.Country).Name,
                row.Registration,
                row.AgreedOn,
                row.Note,
                row.Status.ToString(),
                new RelianceArrangementPersonDto(people[row.CreatedByUserId], row.CreatedByName),
                row.CreatedAt,
                row.EndedOn is { } endedOn
                    ? new RelianceArrangementEndDto(
                        endedOn, new RelianceArrangementPersonDto(people[row.EndedByUserId!.Value], row.EndedByName!),
                        row.EndedAt!.Value, row.EndNote!)
                    : null,
                counts.GetValueOrDefault(row.Id)?.InForce ?? 0,
                counts.GetValueOrDefault(row.Id)?.Awaited ?? 0,
                files.GetValueOrDefault(row.Id),
                Convert.ToBase64String(row.RowVersion)))
            .ToList();
    }
}

/// <summary>R11: a person as the arrangement kept them.</summary>
public sealed record RelianceArrangementPersonDto(Guid Id, string Name);

/// <summary>R11: the end of an arrangement.</summary>
public sealed record RelianceArrangementEndDto(DateOnly On, RelianceArrangementPersonDto By, DateTimeOffset At, string Note);

/// <summary>R11: the item of an arrangement. It names no Customer.</summary>
public sealed record RelianceArrangementDto(
    Guid Id,
    string Direction,
    string Basis,
    string FirmName,
    string Country,
    string CountryName,
    string? Registration,
    DateOnly AgreedOn,
    string? Note,
    string Status,
    RelianceArrangementPersonDto CreatedBy,
    DateTimeOffset CreatedAt,
    RelianceArrangementEndDto? Ended,
    int VerificationsInForce,
    int RecordsAwaited,
    int FilesMade,
    string RowVersion);

public class CreateRelianceArrangementCommandValidator : AbstractValidator<CreateRelianceArrangementCommand>
{
    public CreateRelianceArrangementCommandValidator(TimeProvider time)
    {
        // R37: every message names the field and the rule, never the value sent.
        RuleFor(command => command).Custom((command, context) =>
        {
            var refusals = new List<DueDiligenceRefusal>();
            var directionIsName = EvidenceBodies.TryParseEnum<RelianceDirection>(command.Direction, out var direction);
            if (!directionIsName)
            {
                refusals.Add(new(nameof(command.Direction), RelianceArrangement.DirectionMessage));
            }

            var basisIsName = EvidenceBodies.TryParseEnum<RelianceBasis>(command.Basis, out var basis);
            if (!basisIsName)
            {
                refusals.Add(new(nameof(command.Basis), RelianceArrangement.BasisMessage));
            }

            if (!DueDiligenceBodies.TryParseDay(command.AgreedOn, out var agreedOn))
            {
                refusals.Add(new(nameof(command.AgreedOn), RelianceArrangement.AgreedOnMessage));
            }

            // Without a known direction and basis, the rules that do not depend on them: those of an outward one.
            var known = directionIsName && basisIsName;
            refusals.AddRange(RelianceArrangement.RefusalsOf(
                known ? direction : RelianceDirection.Outward,
                known ? basis : RelianceBasis.ReportingEntity,
                command.FirmName,
                command.Country,
                command.Registration,
                agreedOn,
                command.Note,
                RelianceArrangementReads.Today(time)));
            foreach (var refusal in refusals.DistinctBy(refusal => refusal.Field))
            {
                context.AddFailure(refusal.Field, refusal.Message);
            }
        });
    }
}

public class GetRelianceArrangementsQueryValidator : AbstractValidator<GetRelianceArrangementsQuery>
{
    public const string DirectionMessage = "Direction must be Inward or Outward.";

    public const string StatusMessage = "Status must be InForce or Ended.";

    public const string BasisMessage =
        "Basis must be one or more of ReportingEntity, OverseasEquivalent, BusinessGroupMember and Agent, comma-separated.";

    public GetRelianceArrangementsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Direction)
            .Must(direction => direction is null || EvidenceBodies.TryParseEnum<RelianceDirection>(direction, out _))
            .WithMessage(DirectionMessage);
        RuleFor(query => query.Status)
            .Must(status => status is null || EvidenceBodies.TryParseEnum<RelianceArrangementStatus>(status, out _))
            .WithMessage(StatusMessage);
        RuleFor(query => query.Basis)
            .Must(basis => basis is null || RelianceArrangementReads.BasesOf(basis) is not null)
            .WithMessage(BasisMessage);
    }
}

public class ChangeRelianceArrangementCommandValidator : AbstractValidator<ChangeRelianceArrangementCommand>
{
    public ChangeRelianceArrangementCommandValidator()
    {
        RuleFor(command => command.AgreedOn)
            .Must(agreedOn => agreedOn is not null && DueDiligenceBodies.TryParseDay(agreedOn, out _))
            .WithMessage(RelianceArrangement.AgreedOnMessage);
        RuleFor(command => command.RowVersion).NotEmpty().WithMessage(RelianceArrangementReads.RowVersionMessage);
    }
}

public class EndRelianceArrangementCommandValidator : AbstractValidator<EndRelianceArrangementCommand>
{
    public EndRelianceArrangementCommandValidator()
    {
        RuleFor(command => command.EndedOn)
            .Must(endedOn => endedOn is not null && DueDiligenceBodies.TryParseDay(endedOn, out _))
            .WithMessage(RelianceArrangement.EndedOnMessage);
        RuleFor(command => command.RowVersion).NotEmpty().WithMessage(RelianceArrangementReads.RowVersionMessage);
    }
}

public class ChangeRelianceArrangementCommandHandler(IApplicationDbContext db, TimeProvider timeProvider)
    : IRequestHandler<ChangeRelianceArrangementCommand>
{
    public async Task Handle(ChangeRelianceArrangementCommand request, CancellationToken cancellationToken)
    {
        var arrangement = await RelianceArrangementReads.ArrangementAsync(db, request.Id, tracked: true, cancellationToken);
        DueDiligenceBodies.TryParseDay(request.AgreedOn, out var agreedOn);
        var today = RelianceArrangementReads.Today(timeProvider);
        RelianceArrangementReads.Refuse(arrangement.ChangeRefusalsOf(
            request.FirmName, request.Country, request.Registration, agreedOn, request.Note, today));
        RelianceArrangementReads.EnsureRowVersion(arrangement, request.RowVersion);
        arrangement.Change(request.FirmName, request.Country, request.Registration, agreedOn!.Value, request.Note, today);
        await RelianceArrangementReads.SaveAsync(db, cancellationToken);
    }
}

public class EndRelianceArrangementCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<EndRelianceArrangementCommand>
{
    public async Task Handle(EndRelianceArrangementCommand request, CancellationToken cancellationToken)
    {
        var arrangement = await RelianceArrangementReads.ArrangementAsync(db, request.Id, tracked: true, cancellationToken);
        DueDiligenceBodies.TryParseDay(request.EndedOn, out var endedOn);
        var now = timeProvider.GetUtcNow();
        RelianceArrangementReads.Refuse(
            arrangement.EndRefusalsOf(endedOn, request.Note, DateOnly.FromDateTime(now.UtcDateTime)));
        RelianceArrangementReads.EnsureRowVersion(arrangement, request.RowVersion);
        var caller = currentUser.Person!;
        arrangement.End(endedOn!.Value, caller.Id, caller.Name, now, request.Note);
        await RelianceArrangementReads.SaveAsync(db, cancellationToken);
    }
}

public class CreateRelianceArrangementCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<CreateRelianceArrangementCommand, Guid>
{
    public async Task<Guid> Handle(CreateRelianceArrangementCommand request, CancellationToken cancellationToken)
    {
        // R8: at most 500 arrangements of a Tenant, in force or ended.
        if (await db.RelianceArrangements.CountAsync(cancellationToken) >= RelianceArrangement.MaxPerTenant)
        {
            throw new ValidationException([new ValidationFailure("Arrangements", RelianceArrangement.ArrangementsMessage)]);
        }

        var caller = currentUser.Person!;
        DueDiligenceBodies.TryParseDay(request.AgreedOn, out var agreedOn);
        var arrangement = RelianceArrangement.Create(
            caller.TenantId!.Value,
            Enum.Parse<RelianceDirection>(request.Direction!),
            Enum.Parse<RelianceBasis>(request.Basis!),
            request.FirmName,
            request.Country,
            request.Registration,
            agreedOn!.Value,
            request.Note,
            caller.Id,
            caller.Name,
            timeProvider.GetUtcNow());
        db.RelianceArrangements.Add(arrangement);
        await db.SaveChangesAsync(cancellationToken);
        return arrangement.PublicId;
    }
}

public class GetRelianceArrangementsQueryHandler(IApplicationDbContext db)
    : IRequestHandler<GetRelianceArrangementsQuery, PagedList<RelianceArrangementDto>>
{
    public async Task<PagedList<RelianceArrangementDto>> Handle(
        GetRelianceArrangementsQuery request, CancellationToken cancellationToken)
    {
        var arrangements = db.RelianceArrangements.AsNoTracking();
        if (request.Direction is not null)
        {
            var direction = Enum.Parse<RelianceDirection>(request.Direction);
            arrangements = arrangements.Where(row => row.Direction == direction);
        }

        if (request.Status is not null)
        {
            arrangements = Enum.Parse<RelianceArrangementStatus>(request.Status) == RelianceArrangementStatus.InForce
                ? arrangements.Where(row => row.EndedAt == null)
                : arrangements.Where(row => row.EndedAt != null);
        }

        if (request.Basis is not null)
        {
            var bases = RelianceArrangementReads.BasesOf(request.Basis)!;
            arrangements = arrangements.Where(row => bases.Contains(row.Basis));
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            arrangements = arrangements.Where(row => row.FirmName.Contains(search));
        }

        var totalCount = await arrangements.CountAsync(cancellationToken);

        // R11: the order of the firm name without regard to case, then of the id.
        var page = await arrangements
            .OrderBy(row => row.FirmName.ToUpper()).ThenBy(row => row.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedList<RelianceArrangementDto>
        {
            Items = await RelianceArrangementReads.ItemsAsync(db, page, cancellationToken),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}

public class GetRelianceArrangementQueryHandler(IApplicationDbContext db)
    : IRequestHandler<GetRelianceArrangementQuery, RelianceArrangementDto>
{
    public async Task<RelianceArrangementDto> Handle(GetRelianceArrangementQuery request, CancellationToken cancellationToken)
    {
        var arrangement = await RelianceArrangementReads.ArrangementAsync(db, request.Id, tracked: false, cancellationToken);
        return (await RelianceArrangementReads.ItemsAsync(db, [arrangement], cancellationToken)).Single();
    }
}
