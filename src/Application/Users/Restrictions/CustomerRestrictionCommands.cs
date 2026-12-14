using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Users.Restrictions;

/// <summary>Due-diligence-decision R30: <c>POST /users/customers/{customerId}/restrictions</c>. A class whose
/// <see cref="ToString"/> names the Customer only, never the reason (R46).</summary>
[Authorize(Policy = Policies.CustomersRestrict)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RestrictCustomerCommand : IRequest<Guid>
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public string? Reason { get; init; }

    public override string ToString() => $"{nameof(RestrictCustomerCommand)} {{ CustomerId = {CustomerId} }}";
}

/// <summary>Due-diligence-decision R31: <c>POST /users/customers/{customerId}/restrictions/{id}/lift</c>. A class
/// whose <see cref="ToString"/> names the Customer and the restriction only, never the note (R46).</summary>
[Authorize(Policy = Policies.CustomersRestrict)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class LiftCustomerRestrictionCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid RestrictionId { get; set; }

    public string? Note { get; init; }

    public override string ToString() =>
        $"{nameof(LiftCustomerRestrictionCommand)} {{ CustomerId = {CustomerId}, RestrictionId = {RestrictionId} }}";
}

/// <summary>Due-diligence-decision R38: <c>GET /users/customers/{customerId}/restrictions</c>, newest first.</summary>
[Authorize(Policy = Policies.CustomersRestrict)]
public record GetCustomerRestrictionsQuery(Guid CustomerId, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<CustomerRestrictionDto>>;

/// <summary>R38: a person as the restriction kept them.</summary>
public sealed record RestrictionPersonDto(Guid Id, string Name);

/// <summary>R38: a lift of a restriction.</summary>
public sealed record RestrictionLiftDto(RestrictionPersonDto By, DateTimeOffset At, string Note);

/// <summary>R38: a restriction with its reason, who set it and its lift.</summary>
public sealed record CustomerRestrictionDto(
    Guid Id,
    string Reason,
    RestrictionPersonDto SetBy,
    DateTimeOffset SetAt,
    RestrictionLiftDto? Lifted);

public class RestrictCustomerCommandValidator : AbstractValidator<RestrictCustomerCommand>
{
    public RestrictCustomerCommandValidator()
    {
        RuleFor(command => command.Reason)
            .Must(reason => CustomerRestriction.Text(reason, CustomerRestriction.ReasonMaxLength) is not null)
            .WithMessage(CustomerRestriction.ReasonMessage);
    }
}

public class LiftCustomerRestrictionCommandValidator : AbstractValidator<LiftCustomerRestrictionCommand>
{
    public LiftCustomerRestrictionCommandValidator()
    {
        RuleFor(command => command.Note)
            .Must(note => CustomerRestriction.Text(note, CustomerRestriction.NoteMaxLength) is not null)
            .WithMessage(CustomerRestriction.NoteMessage);
    }
}

public class GetCustomerRestrictionsQueryValidator : AbstractValidator<GetCustomerRestrictionsQuery>
{
    public GetCustomerRestrictionsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

public class RestrictCustomerCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<RestrictCustomerCommand, Guid>
{
    public async Task<Guid> Handle(RestrictCustomerCommand request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);

        // R30: at most one restriction in force; the filtered unique index holds it under a race.
        if (await CustomerRestrictions.IsRestrictedAsync(db, customer.Id, cancellationToken))
        {
            throw AlreadyRestricted();
        }

        var caller = currentUser.Person!;
        var restriction = CustomerRestriction.Set(
            customer.TenantId!.Value, customer.Id, request.Reason, caller.Id, caller.Name, timeProvider.GetUtcNow());
        db.CustomerRestrictions.Add(restriction);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (ValidationException)
        {
            throw AlreadyRestricted();
        }

        return restriction.PublicId;
    }

    private static ValidationException AlreadyRestricted() =>
        new([new ValidationFailure("Customer", CustomerRestriction.AlreadyRestrictedMessage)]);
}

public class LiftCustomerRestrictionCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<LiftCustomerRestrictionCommand>
{
    public async Task Handle(LiftCustomerRestrictionCommand request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var restriction = await db.CustomerRestrictions
                              .SingleOrDefaultAsync(
                                  row => row.PublicId == request.RestrictionId && row.CustomerId == customer.Id,
                                  cancellationToken)
                          ?? throw new NotFoundException("Restriction", request.RestrictionId);
        if (!restriction.InForce)
        {
            throw new ValidationException([new ValidationFailure("Restriction", CustomerRestriction.LiftedMessage)]);
        }

        // R31: one person may set and lift; the four-eyes rule does not apply.
        var caller = currentUser.Person!;
        restriction.Lift(caller.Id, caller.Name, timeProvider.GetUtcNow(), request.Note);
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

public class GetCustomerRestrictionsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetCustomerRestrictionsQuery, PagedList<CustomerRestrictionDto>>
{
    public async Task<PagedList<CustomerRestrictionDto>> Handle(
        GetCustomerRestrictionsQuery request,
        CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var restrictions = db.CustomerRestrictions.AsNoTracking().Where(row => row.CustomerId == customer.Id);
        var totalCount = await restrictions.CountAsync(cancellationToken);
        var page = await restrictions
            .OrderByDescending(row => row.SetAt).ThenByDescending(row => row.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);
        var ids = page.Select(row => row.SetByUserId)
            .Concat(page.Select(row => row.LiftedByUserId).OfType<int>())
            .Distinct()
            .ToList();
        var publicIds = await db.Users.AsNoTracking().IgnoreQueryFilters()
            .Where(user => ids.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.PublicId, cancellationToken);
        return new PagedList<CustomerRestrictionDto>
        {
            Items = page
                .Select(row => new CustomerRestrictionDto(
                    row.PublicId,
                    row.Reason,
                    new RestrictionPersonDto(publicIds[row.SetByUserId], row.SetByName),
                    row.SetAt,
                    row.LiftedByUserId is { } liftedBy
                        ? new RestrictionLiftDto(new RestrictionPersonDto(publicIds[liftedBy], row.LiftedByName!), row.LiftedAt!.Value, row.LiftNote!)
                        : null))
                .ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}
