using System.Text.Json.Serialization;
using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Disclosure;

/// <summary>
/// Advice-disclosure R1, R8, R9: <c>PUT /tenants/{tenantId}/disclosure-statement</c>, the whole document. It becomes a new
/// version and is the current one at once. A field the spec does not name is refused.
/// </summary>
[Authorize(Policy = Policies.TenantsManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class WriteDisclosureStatementCommand : IRequest
{
    // Not public, so that a body that names it is refused.
    internal Guid TenantId { get; private set; }

    /// <summary>R8: the number of the current version as the caller read it, 0 while none was written.</summary>
    public int? Replaces { get; init; }

    public List<DisclosureSectionBody?>? Sections { get; init; }

    public List<string?>? MaterialChanges { get; init; }

    public string? ChangeNote { get; init; }

    /// <summary>Takes the Tenant from the route.</summary>
    public WriteDisclosureStatementCommand For(Guid tenantId)
    {
        TenantId = tenantId;
        return this;
    }

    public override string ToString() =>
        $"{nameof(WriteDisclosureStatementCommand)} {{ TenantId = {TenantId}, Replaces = {Replaces} }}";

    internal DisclosureStatementContent Content() => new(
        Sections?.Select(row => new DisclosureSectionEntry(AdviceRecordDocuments.Name<DisclosureSection>(row?.Section), row?.Text))
            .ToList(),
        MaterialChanges?.Select(AdviceRecordDocuments.Name<DisclosureSection>).ToList(),
        ChangeNote);
}

/// <summary>Advice-disclosure R8: a section as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DisclosureSectionBody
{
    public string? Section { get; init; }

    public string? Text { get; init; }
}

public class WriteDisclosureStatementCommandHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<WriteDisclosureStatementCommand>
{
    public Task Handle(WriteDisclosureStatementCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException($"{db} {currentUser}");
}
