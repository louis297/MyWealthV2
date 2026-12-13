using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-evidence R1, R27: <c>POST …/due-diligence/verifications/{verificationId}/withdraw</c>. Anyone of R2
/// withdraws, not only the person who recorded it. A class whose <see cref="ToString"/> names the Customer and the
/// verification, never the reason (R38).
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class WithdrawIdentityVerificationCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid VerificationId { get; set; }

    public string? Reason { get; init; }

    public override string ToString() =>
        $"{nameof(WithdrawIdentityVerificationCommand)} {{ CustomerId = {CustomerId}, VerificationId = {VerificationId} }}";
}

public class WithdrawIdentityVerificationCommandValidator : AbstractValidator<WithdrawIdentityVerificationCommand>
{
    public WithdrawIdentityVerificationCommandValidator()
    {
    }
}

public class WithdrawIdentityVerificationCommandHandler
    : IRequestHandler<WithdrawIdentityVerificationCommand>
{
    public Task Handle(WithdrawIdentityVerificationCommand request, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
}
