using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.Disclosure;

/// <summary>Advice-disclosure R1, R15: <c>GET /users/advisers/{id}/adviser-statement</c>, the current version.</summary>
[Authorize(Policy = Policies.AdvisersManage)]
public record GetAdviserStatementQuery(Guid AdviserId) : IRequest<AdviserStatementDto>;

public class GetAdviserStatementQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetAdviserStatementQuery, AdviserStatementDto>
{
    public async Task<AdviserStatementDto> Handle(GetAdviserStatementQuery request, CancellationToken cancellationToken)
    {
        var adviser = await AdviserStatementReader.AdviserAsync(db, currentUser, request.AdviserId, cancellationToken);
        var versions = await DisclosureReader.AdviserVersionsAsync(db, adviser, cancellationToken);
        var current = versions.LastOrDefault();
        return new AdviserStatementDto(
            new PersonRefDto(adviser.PublicId, adviser.Name),
            current?.Number ?? 0,
            current?.FinancialAdviser,
            current?.Reliability,
            current?.ChangedIn,
            current is null ? null : await AdviserStatementReader.WriterAsync(db, current, cancellationToken),
            current?.WrittenAt,
            AdviserStatementVersionLineDto.AllOf(versions));
    }
}

/// <summary>Advice-disclosure R1, R15: <c>GET …/adviser-statement/versions/{number}</c>.</summary>
[Authorize(Policy = Policies.AdvisersManage)]
public record GetAdviserStatementVersionQuery(Guid AdviserId, int Number) : IRequest<AdviserStatementVersionDto>;

public class GetAdviserStatementVersionQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetAdviserStatementVersionQuery, AdviserStatementVersionDto>
{
    public async Task<AdviserStatementVersionDto> Handle(
        GetAdviserStatementVersionQuery request, CancellationToken cancellationToken)
    {
        var adviser = await AdviserStatementReader.AdviserAsync(db, currentUser, request.AdviserId, cancellationToken);
        var version = (await DisclosureReader.AdviserVersionsAsync(db, adviser, cancellationToken))
                      .SingleOrDefault(row => row.Number == request.Number)
                      ?? throw new NotFoundException("Adviser statement version", request.Number);
        return new AdviserStatementVersionDto(
            new PersonRefDto(adviser.PublicId, adviser.Name),
            version.Number,
            version.FinancialAdviser,
            version.Reliability,
            version.ChangedIn,
            await AdviserStatementReader.WriterAsync(db, version, cancellationToken),
            version.WrittenAt);
    }
}

/// <summary>Advice-disclosure R1, R15: <c>GET /users/me/adviser-statement</c>, what the firm states about the caller when the
/// caller is an Adviser; any other role → 404.</summary>
[Authorize(Policy = Policies.UsersMe)]
public record GetMyAdviserStatementQuery : IRequest<MyAdviserStatementDto>;

public class GetMyAdviserStatementQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetMyAdviserStatementQuery, MyAdviserStatementDto>
{
    public async Task<MyAdviserStatementDto> Handle(GetMyAdviserStatementQuery request, CancellationToken cancellationToken)
    {
        if (currentUser is not { Role: UserRole.Adviser, Person: { } adviser })
        {
            throw new NotFoundException("Adviser statement", currentUser.PublicId ?? Guid.Empty);
        }

        var versions = await DisclosureReader.AdviserVersionsAsync(db, adviser, cancellationToken);
        var current = versions.LastOrDefault();
        return new MyAdviserStatementDto(
            new PersonRefDto(adviser.PublicId, adviser.Name),
            current?.Number ?? 0,
            current?.FinancialAdviser,
            current?.Reliability,
            current?.ChangedIn,
            current?.WrittenAt,
            AdviserStatementVersionLineDto.AllOf(versions));
    }
}

/// <summary>What the routes under <c>/users/advisers/{id}/adviser-statement</c> share.</summary>
internal static class AdviserStatementReader
{
    /// <summary>Advisers R17: an Adviser of the caller's Tenant, of any status; else 404.</summary>
    public static async Task<User> AdviserAsync(
        IApplicationDbContext db, ICurrentUser currentUser, Guid adviserId, CancellationToken cancellationToken) =>
        await db.Users.AsNoTracking().SingleOrDefaultAsync(
            row => row.PublicId == adviserId && row.Role == UserRole.Adviser && row.TenantId == currentUser.TenantId,
            cancellationToken)
        ?? throw new NotFoundException("Adviser", adviserId);

    /// <summary>R14: who wrote a version, with the name as it was then.</summary>
    public static async Task<PersonRefDto> WriterAsync(
        IApplicationDbContext db, AdviserStatementVersion version, CancellationToken cancellationToken) =>
        new(await db.Users.AsNoTracking().Where(user => user.Id == version.WrittenByUserId).Select(user => user.PublicId)
                .SingleAsync(cancellationToken),
            version.WrittenByName);
}
