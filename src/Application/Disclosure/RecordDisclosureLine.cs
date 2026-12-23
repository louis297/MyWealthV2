using System.Text.Json.Serialization;
using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Disclosure;

/// <summary>
/// Advice-disclosure R2 to R4, R17 to R20: <c>POST /users/customers/{customerId}/disclosures</c>, that a person of the firm gave
/// a Customer disclosure. A field the spec does not name is refused. A class, not a record, with a <see cref="ToString"/> that
/// names the Customer only, so the request log prints none of its values (R40).
/// </summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RecordDisclosureLineCommand : IRequest<Guid>
{
    // Not public, so that a body that names it is refused.
    internal Guid CustomerId { get; private set; }

    /// <summary>A day as <c>yyyy-MM-dd</c>; parsed by the validator so that a bad one is refused at its key.</summary>
    public string? GivenOn { get; init; }

    public string? Channel { get; init; }

    public bool? InWriting { get; init; }

    public bool? WrittenOffered { get; init; }

    public int? StatementVersion { get; init; }

    public List<string?>? Sections { get; init; }

    public Guid? AdviserId { get; init; }

    public int? AdviserVersion { get; init; }

    public string? Note { get; init; }

    /// <summary>Takes the Customer from the route.</summary>
    public RecordDisclosureLineCommand For(Guid customerId)
    {
        CustomerId = customerId;
        return this;
    }

    public override string ToString() => $"{nameof(RecordDisclosureLineCommand)} {{ CustomerId = {CustomerId} }}";

    internal DisclosureLineContent Content() => new()
    {
        GivenOn = AdviceRecordDocuments.Day(GivenOn),
        Channel = AdviceRecordDocuments.Name<AdviceChannel>(Channel),
        InWriting = InWriting,
        WrittenOffered = WrittenOffered,
        StatementVersion = StatementVersion,
        Sections = (Sections ?? []).Select(AdviceRecordDocuments.Name<DisclosureSection>).ToList(),
        NamesAdviser = AdviserId is not null,
        AdviserVersion = AdviserVersion,
        Note = Note
    };
}

public class RecordDisclosureLineCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<RecordDisclosureLineCommand, Guid>
{
    public Task<Guid> Handle(RecordDisclosureLineCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException($"{db} {currentUser} {time}");
}
