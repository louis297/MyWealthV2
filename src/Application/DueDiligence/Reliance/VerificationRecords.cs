using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence.Reliance;

/// <summary>Due-diligence-reliance R18: <c>POST …/due-diligence/verifications/{verificationId}/records/request</c>. A
/// class whose <see cref="ToString"/> names the Customer and the verification only (R37).</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RequestVerificationRecordsCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid VerificationId { get; set; }

    /// <summary>A day as <c>yyyy-MM-dd</c>.</summary>
    public string? RequestedOn { get; init; }

    public override string ToString() =>
        $"{nameof(RequestVerificationRecordsCommand)} {{ CustomerId = {CustomerId}, VerificationId = {VerificationId} }}";
}

/// <summary>Due-diligence-reliance R19: <c>POST …/due-diligence/verifications/{verificationId}/records/receive</c>. A
/// class whose <see cref="ToString"/> names the Customer and the verification only, never the note (R37).</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class ReceiveVerificationRecordsCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid VerificationId { get; set; }

    /// <summary>A day as <c>yyyy-MM-dd</c>.</summary>
    public string? ReceivedOn { get; init; }

    public List<Guid>? Documents { get; init; }

    public string? Note { get; init; }

    public override string ToString() =>
        $"{nameof(ReceiveVerificationRecordsCommand)} {{ CustomerId = {CustomerId}, VerificationId = {VerificationId} }}";
}

public class RequestVerificationRecordsCommandHandler : IRequestHandler<RequestVerificationRecordsCommand>
{
    public Task Handle(RequestVerificationRecordsCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

public class ReceiveVerificationRecordsCommandHandler : IRequestHandler<ReceiveVerificationRecordsCommand>
{
    public Task Handle(ReceiveVerificationRecordsCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
