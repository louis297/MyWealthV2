using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-identity-checks R1, R28: <c>POST …/due-diligence/verifications/{verificationId}/link/complete</c>. A
/// class whose <see cref="ToString"/> names the Customer and the verification only, never the note (R46).
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class CompleteVerificationLinkCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid VerificationId { get; set; }

    /// <summary>A day as <c>yyyy-MM-dd</c>.</summary>
    public string? CompletedOn { get; init; }

    public string? Note { get; init; }

    public override string ToString() =>
        $"{nameof(CompleteVerificationLinkCommand)} {{ CustomerId = {CustomerId}, VerificationId = {VerificationId} }}";
}

public class CompleteVerificationLinkCommandValidator : AbstractValidator<CompleteVerificationLinkCommand>
{
    public CompleteVerificationLinkCommandValidator(TimeProvider time)
    {
    }
}

public class CompleteVerificationLinkCommandHandler : IRequestHandler<CompleteVerificationLinkCommand>
{
    public Task Handle(CompleteVerificationLinkCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
