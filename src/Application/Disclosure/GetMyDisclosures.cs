using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.Disclosure;

/// <summary>Advice-disclosure R1, R38: <c>GET /users/me/disclosures</c>, what the caller was given when the caller is a Customer;
/// any other role → 404. A withdrawn line was recorded by mistake and is not here.</summary>
[Authorize(Policy = Policies.UsersMe)]
public record GetMyDisclosuresQuery : IRequest<MyDisclosuresDto>;

public class GetMyDisclosuresQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetMyDisclosuresQuery, MyDisclosuresDto>
{
    public async Task<MyDisclosuresDto> Handle(GetMyDisclosuresQuery request, CancellationToken cancellationToken)
    {
        var customer = MyDisclosures.Caller(currentUser);
        var lines = await DisclosureLineReader.Of(db, customer).AsNoTracking()
            .Where(line => line.WithdrawnAt == null)
            .ToListAsync(cancellationToken);
        return new MyDisclosuresDto((await DisclosureLineReader.RowsAsync(db, lines, cancellationToken))
            .Select(row => new MyDisclosureRowDto(
                row.Id,
                row.GivenOn,
                row.Channel,
                row.InWriting,
                row.WrittenOffered,
                row.StatementVersion,
                row.Sections,
                row.Adviser is { } adviser ? new MyDisclosureRowAdviserDto(adviser.Name, adviser.Version) : null,
                row.AcknowledgedOn))
            .ToList());
    }
}

/// <summary>Advice-disclosure R1, R12, R38: <c>GET /users/me/disclosures/{disclosureId}</c>, one line of
/// <see cref="GetMyDisclosuresQuery"/>; any other → 404.</summary>
[Authorize(Policy = Policies.UsersMe)]
public record GetMyDisclosureLineQuery(Guid DisclosureId) : IRequest<MyDisclosureDto>;

public class GetMyDisclosureLineQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetMyDisclosureLineQuery, MyDisclosureDto>
{
    public async Task<MyDisclosureDto> Handle(GetMyDisclosureLineQuery request, CancellationToken cancellationToken)
    {
        var customer = MyDisclosures.Caller(currentUser);
        var item = await DisclosureLineReader.ItemAsync(db, customer, request.DisclosureId, cancellationToken);
        if (item.Withdrawn is not null)
        {
            throw new NotFoundException("Disclosure line", request.DisclosureId);
        }

        return new MyDisclosureDto(
            item.Id,
            item.GivenOn,
            item.Channel,
            item.InWriting,
            item.WrittenOffered,
            item.Firm,
            item.Statement,
            item.AdvisoryFeeSchedules,
            item.Adviser is { } adviser
                ? new MyDisclosureAdviserDto(adviser.Name, adviser.Version, adviser.FinancialAdviser, adviser.Reliability)
                : null,
            item.Acknowledgement is { } acknowledgement
                ? new MyDisclosureAcknowledgementDto(acknowledgement.On, acknowledgement.Channel)
                : null);
    }
}

/// <summary>What the Customer's own two reads share.</summary>
internal static class MyDisclosures
{
    /// <summary>The caller, who is a Customer; else 404.</summary>
    public static User Caller(ICurrentUser currentUser) =>
        currentUser.Role == UserRole.Customer && currentUser.Person is { } person
            ? person
            : throw new NotFoundException("Disclosure line", currentUser.PublicId ?? Guid.Empty);
}
