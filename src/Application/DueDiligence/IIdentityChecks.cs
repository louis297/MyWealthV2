using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-identity-checks R18: one check as it is sent: the check's PublicId as the check id, the three name
/// fields and the date of birth it kept, and the document it names, if any; nothing else.
/// </summary>
public sealed record IdentityCheckQuestion(
    Guid CheckId,
    string? FirstName,
    string? MiddleNames,
    string FamilyName,
    DateOnly DateOfBirth,
    IdentityCheckQuestionDocument? Document);

/// <summary>R18: the type, the issuing country, the number and the expiry date of the document of a check, as the
/// record holds them.</summary>
public sealed record IdentityCheckQuestionDocument(string Type, string? IssuingCountry, string Number, DateOnly? ExpiryDate);

/// <summary>R20: one result of an answer as the provider gave it, before the platform reads it.</summary>
public sealed record IdentityCheckAnswerResult(string? Source, string? Name, string? DateOfBirth, string? Document, string? Detail);

/// <summary>R20, R21: the answer of a check as the provider gave it.</summary>
public sealed record IdentityCheckAnswer(string? Reference, IReadOnlyList<IdentityCheckAnswerResult> Results);

/// <summary>R19: the answer of a check, or why the call failed.</summary>
public sealed record IdentityCheckCallResult(IdentityCheckAnswer? Answer, IdentityCheckFailure? Failure)
{
    public static IdentityCheckCallResult Answered(IdentityCheckAnswer answer) => new(answer, null);

    public static IdentityCheckCallResult Failed(IdentityCheckFailure failure) => new(null, failure);
}

/// <summary>
/// Due-diligence-identity-checks R4, R18: the port of an identity check provider (ADR 0021 rule 1). One check per call;
/// the response is the answer. Called from the worker only (rules 4, 12). Every failure comes back as a result.
/// </summary>
public interface IIdentityChecks
{
    Task<IdentityCheckCallResult> CheckAsync(string connection, IdentityCheckQuestion check, CancellationToken cancellationToken);
}
