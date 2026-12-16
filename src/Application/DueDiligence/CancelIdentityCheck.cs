using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Exceptions;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-identity-checks R1, R14: <c>POST …/due-diligence/identity-checks/{checkId}/cancel</c> with an
/// empty object. It carries the ids of the path only.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class CancelIdentityCheckCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid CheckId { get; set; }

    public override string ToString() =>
        $"{nameof(CancelIdentityCheckCommand)} {{ CustomerId = {CustomerId}, CheckId = {CheckId} }}";
}

public class CancelIdentityCheckCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<CancelIdentityCheckCommand>
{
    public async Task Handle(CancelIdentityCheckCommand request, CancellationToken cancellationToken)
    {
        var customer = await DueDiligenceReader.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var partyIds = EvidenceReader.PartyIdsOf(db, customer.Id);
        var check = await db.DueDiligenceIdentityChecks
                        .SingleOrDefaultAsync(row => row.PublicId == request.CheckId && partyIds.Contains(row.PartyId), cancellationToken)
                    ?? throw new NotFoundException("Identity check", request.CheckId);
        try
        {
            check.Cancel(DueDiligenceActions.Caller(currentUser), timeProvider.GetUtcNow());
        }
        catch (DomainException exception)
        {
            throw DueDiligenceActions.StatusRefused(exception.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
