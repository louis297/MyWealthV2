using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-screening R18: one check as it is sent: the screening's PublicId as the check id, the three name
/// fields and the date of birth, and nothing else.
/// </summary>
public sealed record ScreeningCheck(Guid CheckId, string? FirstName, string? MiddleNames, string FamilyName, DateOnly DateOfBirth);

/// <summary>R20: one hit of an answer as the provider gave it, before the platform reads it.</summary>
public sealed record ScreeningAnswerHit(
    string? Id,
    string? Kind,
    string? Name,
    string? DateOfBirth,
    string? Country,
    string? ListName,
    string? Detail,
    int? Score);

/// <summary>R20, R21: the answer of a check as the provider gave it.</summary>
public sealed record ScreeningAnswer(string? Reference, IReadOnlyList<ScreeningAnswerHit> Hits, bool More);

/// <summary>R19: the answer of a check, or why the call failed.</summary>
public sealed record ScreeningCheckResult(ScreeningAnswer? Answer, ScreeningFailure? Failure)
{
    public static ScreeningCheckResult Answered(ScreeningAnswer answer) => new(answer, null);

    public static ScreeningCheckResult Failed(ScreeningFailure failure) => new(null, failure);
}

/// <summary>
/// Due-diligence-screening R4, R18: the port of a screening provider (ADR 0021 rule 1). One check per call; the
/// response is the answer. Called from the worker only (rules 4, 12). Every failure comes back as a result.
/// </summary>
public interface IScreeningChecks
{
    Task<ScreeningCheckResult> ScreenAsync(string connection, ScreeningCheck check, CancellationToken cancellationToken);
}
