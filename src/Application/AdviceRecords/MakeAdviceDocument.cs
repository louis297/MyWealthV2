using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-document R9: <c>POST …/advice-records/{adviceRecordId}/document</c>, a document that a person asks for, for a
/// given record that has none. It takes no field: a body that names one is refused.</summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class MakeAdviceDocumentCommand : IRequest<Guid>
{
    // Not public, so that a body that names them is refused.
    internal Guid CustomerId { get; private set; }

    internal Guid AdviceRecordId { get; private set; }

    /// <summary>Takes the Customer and the record from the route.</summary>
    public MakeAdviceDocumentCommand For(Guid customerId, Guid adviceRecordId)
    {
        (CustomerId, AdviceRecordId) = (customerId, adviceRecordId);
        return this;
    }

    public override string ToString() =>
        $"{nameof(MakeAdviceDocumentCommand)} {{ CustomerId = {CustomerId}, AdviceRecordId = {AdviceRecordId} }}";
}

public class MakeAdviceDocumentCommandHandler : IRequestHandler<MakeAdviceDocumentCommand, Guid>
{
    public Task<Guid> Handle(MakeAdviceDocumentCommand request, CancellationToken cancellationToken) => Task.FromResult(Guid.Empty);
}
