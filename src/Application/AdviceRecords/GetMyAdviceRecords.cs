using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Reports.CustomerAdviceDocument;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R40: <c>GET /users/me/advice-records</c>, the advice the caller was given when the caller is a
/// Customer; any other role → 404. The envelope of the other lists with every line on its one page.</summary>
[Authorize(Policy = Policies.UsersMe)]
public sealed record GetMyAdviceRecordsQuery : IRequest<PagedList<MyAdviceRecordLineDto>>;

public class GetMyAdviceRecordsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetMyAdviceRecordsQuery, PagedList<MyAdviceRecordLineDto>>
{
    public async Task<PagedList<MyAdviceRecordLineDto>> Handle(GetMyAdviceRecordsQuery request, CancellationToken cancellationToken)
    {
        var customer = MyAdviceRecords.Caller(currentUser);
        var lines = await AdviceRecordLists.LinesAsync(
            db, AdviceRecordLists.Sorted(MyAdviceRecords.Of(db, customer)).AsNoTracking(), cancellationToken);
        var documents = await AdviceDocuments.ForRecordsAsync(
            db, customer.TenantId!.Value, lines.Select(line => line.Id).ToList(), cancellationToken);
        return new PagedList<MyAdviceRecordLineDto>
        {
            Items = lines.Select(line => new MyAdviceRecordLineDto(
                line.Id, line.Customer, line.Status, line.Title, line.GivenOn, line.GivenBy, line.Recommendations, line.ProfileMatches,
                line.Decision, line.Replaced, documents.GetValueOrDefault(line.Id)?.ToMyDto(), line.UpdatedAt)).ToList(),
            Page = 1,
            PageSize = lines.Count,
            TotalCount = lines.Count
        };
    }
}

/// <summary>What the Customer's own two reads share.</summary>
internal static class MyAdviceRecords
{
    public static User Caller(ICurrentUser currentUser) =>
        currentUser.Role == UserRole.Customer && currentUser.Person is { } person
            ? person
            : throw new NotFoundException("Advice record", currentUser.PublicId ?? Guid.Empty);

    /// <summary>A record in preparation is not advice yet, and a withdrawn one was recorded by mistake.</summary>
    public static IQueryable<AdviceRecord> Of(IApplicationDbContext db, User customer) =>
        AdviceRecordReader.Of(db, customer).Where(row => row.Status == AdviceRecordStatus.Given);
}
