using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.Disclosure;

/// <summary>
/// Advice-disclosure R2, R21: <c>POST …/disclosures/{disclosureId}/acknowledgement</c>, that the Customer said they received what
/// the line names. A class, not a record, with a <see cref="ToString"/> that names the ids only, so the request log does not
/// print the note (R40).
/// </summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class AcknowledgeDisclosureLineCommand : IRequest
{
    // Not public, so that a body that names them is refused.
    internal Guid CustomerId { get; private set; }

    internal Guid DisclosureId { get; private set; }

    /// <summary>A day as <c>yyyy-MM-dd</c>; parsed by the validator so that a bad one is refused at its key.</summary>
    public string? AcknowledgedOn { get; init; }

    public string? Channel { get; init; }

    public string? Note { get; init; }

    /// <summary>Takes the Customer and the line from the route.</summary>
    public AcknowledgeDisclosureLineCommand For(Guid customerId, Guid disclosureId)
    {
        CustomerId = customerId;
        DisclosureId = disclosureId;
        return this;
    }

    public override string ToString() =>
        $"{nameof(AcknowledgeDisclosureLineCommand)} {{ CustomerId = {CustomerId}, DisclosureId = {DisclosureId} }}";
}

public class AcknowledgeDisclosureLineCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<AcknowledgeDisclosureLineCommand>
{
    public Task Handle(AcknowledgeDisclosureLineCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException($"{db} {currentUser} {time}");
}
