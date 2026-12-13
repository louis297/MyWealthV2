using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-evidence R1 to R4, R7 to R13: <c>POST /users/customers/{customerId}/due-diligence/parties/{partyId}/documents</c>.
/// A field the rule does not name is refused. Declared as a class with a <see cref="ToString"/> that names the Customer
/// and the party only, so the request log prints none of its values (R38).
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RecordIdentityDocumentCommand : IRequest<Guid>
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid PartyId { get; set; }

    public string? Type { get; init; }

    public string? Description { get; init; }

    public string? IssuingCountry { get; init; }

    public string? Number { get; init; }

    /// <summary>R11: a day as <c>yyyy-MM-dd</c>, parsed by the validator so that a bad one is refused at its field.</summary>
    public string? IssueDate { get; init; }

    public string? ExpiryDate { get; init; }

    public DocumentCertificationBody? Certification { get; init; }

    /// <summary>R38: the command, the Customer and the party, and none of the values of the body.</summary>
    public override string ToString() =>
        $"{nameof(RecordIdentityDocumentCommand)} {{ CustomerId = {CustomerId}, PartyId = {PartyId} }}";
}

/// <summary>R12: a certification as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DocumentCertificationBody
{
    public string? CertifierName { get; init; }

    public string? Capacity { get; init; }

    public string? CertifiedOn { get; init; }
}

public class RecordIdentityDocumentCommandValidator : AbstractValidator<RecordIdentityDocumentCommand>
{
    public RecordIdentityDocumentCommandValidator(TimeProvider time)
    {
        _ = time;
    }
}

/// <summary>Reads the bodies of the evidence commands into the values of the domain.</summary>
internal static class EvidenceBodies
{
    /// <summary>A name of <typeparamref name="TEnum"/>, exactly as declared; no number, no other case.</summary>
    public static bool TryParseEnum<TEnum>(string? text, out TEnum value)
        where TEnum : struct, Enum
    {
        value = default;
        return text is not null
               && Enum.GetNames<TEnum>().Contains(text, StringComparer.Ordinal)
               && Enum.TryParse(text, ignoreCase: false, out value);
    }

    public static DateOnly? Day(string? text)
    {
        DueDiligenceBodies.TryParseDay(text, out var day);
        return day;
    }
}

public class RecordIdentityDocumentCommandHandler
    : IRequestHandler<RecordIdentityDocumentCommand, Guid>
{
    public Task<Guid> Handle(RecordIdentityDocumentCommand request, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
}
