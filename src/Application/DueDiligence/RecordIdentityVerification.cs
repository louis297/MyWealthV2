using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-evidence R1 to R4, R22 to R26: <c>POST …/due-diligence/parties/{partyId}/verifications</c>. The body
/// carries no name and no date of birth: the platform copies them from the record. A class whose
/// <see cref="ToString"/> names the Customer and the party only (R38).
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RecordIdentityVerificationCommand : IRequest<Guid>
{
    private readonly string? _rowVersion;

    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid PartyId { get; set; }

    public List<string?>? Verifies { get; init; }

    public string? Method { get; init; }

    public List<Guid>? Documents { get; init; }

    /// <summary>R25: a day as <c>yyyy-MM-dd</c>.</summary>
    public string? VerifiedOn { get; init; }

    public string? Source { get; init; }

    public string? SourceReference { get; init; }

    public string? Note { get; init; }

    /// <summary>R23: the row version of the record, as the staff read of KY1 returned it.</summary>
    public string? RowVersion
    {
        get => _rowVersion;
        init
        {
            _rowVersion = value;
            RowVersionSent = true;
        }
    }

    [JsonIgnore]
    public bool RowVersionSent { get; private init; }

    public override string ToString() =>
        $"{nameof(RecordIdentityVerificationCommand)} {{ CustomerId = {CustomerId}, PartyId = {PartyId} }}";
}

public class RecordIdentityVerificationCommandValidator : AbstractValidator<RecordIdentityVerificationCommand>
{
    public const string RowVersionMessage = "RowVersion is required.";

    public RecordIdentityVerificationCommandValidator(TimeProvider time)
    {
        _ = time;
    }
}

/// <summary>Reads the body of a verification.</summary>
internal static class VerificationBodies
{
    /// <summary>R23: the names of <c>verifies</c>; <c>Address</c>, an unknown name or <c>null</c> → false.</summary>
    public static bool TryParseVerifies(List<string?>? names, out IReadOnlyList<VerifiedParticular> verifies)
    {
        var parsed = new List<VerifiedParticular>();
        verifies = parsed;
        if (names is null)
        {
            return false;
        }

        foreach (var name in names)
        {
            if (!EvidenceBodies.TryParseEnum<VerifiedParticular>(name, out var particular))
            {
                return false;
            }

            parsed.Add(particular);
        }

        return true;
    }
}

public class RecordIdentityVerificationCommandHandler
    : IRequestHandler<RecordIdentityVerificationCommand, Guid>
{
    public Task<Guid> Handle(RecordIdentityVerificationCommand request, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
}
