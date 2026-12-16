using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Users.RelationshipEnds;

/// <summary>Due-diligence-file-and-register R5: <c>POST /users/customers/{customerId}/relationship-ends</c>. A class
/// whose <see cref="ToString"/> names the Customer only, never the note (R55).</summary>
[Authorize(Policy = Policies.CustomersManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class StateRelationshipEndCommand : IRequest<Guid>
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public DateOnly? EndedOn { get; init; }

    public string? Note { get; init; }

    public override string ToString() => $"{nameof(StateRelationshipEndCommand)} {{ CustomerId = {CustomerId} }}";
}

/// <summary>Due-diligence-file-and-register R6: <c>POST /users/customers/{customerId}/relationship-ends/{id}/withdraw</c>.
/// A class whose <see cref="ToString"/> names the Customer and the end only, never the note (R55).</summary>
[Authorize(Policy = Policies.CustomersManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class WithdrawRelationshipEndCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid EndId { get; set; }

    public string? Note { get; init; }

    public override string ToString() =>
        $"{nameof(WithdrawRelationshipEndCommand)} {{ CustomerId = {CustomerId}, EndId = {EndId} }}";
}

/// <summary>Due-diligence-file-and-register R10: <c>GET /users/customers/{customerId}/relationship-ends</c>, newest
/// first.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.DueDiligenceManage)]
public record GetRelationshipEndsQuery(Guid CustomerId, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<RelationshipEndDto>>;

/// <summary>R10: a person as the end kept them.</summary>
public sealed record RelationshipEndPersonDto(Guid Id, string Name);

/// <summary>R10: the withdrawal of an end.</summary>
public sealed record RelationshipEndWithdrawalDto(RelationshipEndPersonDto By, DateTimeOffset At, string Note);

/// <summary>R10: an end with its day, its note, who stated it and its withdrawal.</summary>
public sealed record RelationshipEndDto(
    Guid Id,
    DateOnly EndedOn,
    string Note,
    RelationshipEndPersonDto RecordedBy,
    DateTimeOffset RecordedAt,
    RelationshipEndWithdrawalDto? Withdrawn);

public class StateRelationshipEndCommandValidator : AbstractValidator<StateRelationshipEndCommand>
{
    public StateRelationshipEndCommandValidator()
    {
        RuleFor(command => command.EndedOn).NotNull().WithMessage(BusinessRelationshipEnd.EndedOnMessage);
        RuleFor(command => command.Note)
            .Must(note => BusinessRelationshipEnd.Text(note, BusinessRelationshipEnd.NoteMaxLength) is not null)
            .WithMessage(BusinessRelationshipEnd.NoteMessage);
    }
}

public class WithdrawRelationshipEndCommandValidator : AbstractValidator<WithdrawRelationshipEndCommand>
{
    public WithdrawRelationshipEndCommandValidator()
    {
        RuleFor(command => command.Note)
            .Must(note => BusinessRelationshipEnd.Text(note, BusinessRelationshipEnd.NoteMaxLength) is not null)
            .WithMessage(BusinessRelationshipEnd.NoteMessage);
    }
}

public class GetRelationshipEndsQueryValidator : AbstractValidator<GetRelationshipEndsQuery>
{
    public GetRelationshipEndsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

public class StateRelationshipEndCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<StateRelationshipEndCommand, Guid>
{
    public async Task<Guid> Handle(StateRelationshipEndCommand request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);

        // R5: from the UTC day the Customer was created to the day after the current UTC day.
        var now = timeProvider.GetUtcNow();
        var endedOn = request.EndedOn!.Value;
        if (endedOn < DateOnly.FromDateTime(customer.Created.UtcDateTime)
            || endedOn > DateOnly.FromDateTime(now.UtcDateTime).AddDays(1))
        {
            throw new ValidationException([new ValidationFailure("EndedOn", BusinessRelationshipEnd.EndedOnMessage)]);
        }

        // R5: at most one end in force; the filtered unique index holds it under a race.
        if (await BusinessRelationships.HasEndInForceAsync(db, customer.Id, cancellationToken))
        {
            throw InForce();
        }

        // R5: no Account of the Customer is Open, of either custody mode.
        if (await db.Accounts.IgnoreQueryFilters()
                .AnyAsync(account => account.CustomerId == customer.Id && account.Status == AccountStatus.Open, cancellationToken))
        {
            throw new ValidationException([new ValidationFailure("Accounts", BusinessRelationshipEnd.OpenAccountMessage)]);
        }

        var caller = currentUser.Person!;
        var end = BusinessRelationshipEnd.State(
            customer.TenantId!.Value, customer.Id, endedOn, request.Note, caller.Id, caller.Name, now);
        db.BusinessRelationshipEnds.Add(end);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (ValidationException)
        {
            throw InForce();
        }

        return end.PublicId;
    }

    private static ValidationException InForce() =>
        new([new ValidationFailure("Status", BusinessRelationshipEnd.InForceMessage)]);
}

public class WithdrawRelationshipEndCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<WithdrawRelationshipEndCommand>
{
    public async Task Handle(WithdrawRelationshipEndCommand request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var end = await db.BusinessRelationshipEnds
                      .SingleOrDefaultAsync(row => row.PublicId == request.EndId && row.CustomerId == customer.Id, cancellationToken)
                  ?? throw new NotFoundException("RelationshipEnd", request.EndId);
        if (!end.InForce)
        {
            throw new ValidationException([new ValidationFailure("Status", BusinessRelationshipEnd.WithdrawnMessage)]);
        }

        // R6: one person may state and withdraw; the four-eyes rule does not apply.
        var caller = currentUser.Person!;
        end.Withdraw(caller.Id, caller.Name, timeProvider.GetUtcNow(), request.Note);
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

public class GetRelationshipEndsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetRelationshipEndsQuery, PagedList<RelationshipEndDto>>
{
    public async Task<PagedList<RelationshipEndDto>> Handle(GetRelationshipEndsQuery request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var ends = db.BusinessRelationshipEnds.AsNoTracking().Where(row => row.CustomerId == customer.Id);
        var totalCount = await ends.CountAsync(cancellationToken);
        var page = await ends
            .OrderByDescending(row => row.RecordedAt).ThenByDescending(row => row.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedList<RelationshipEndDto>
        {
            Items = await BusinessRelationships.ItemsAsync(db, page, cancellationToken),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}
