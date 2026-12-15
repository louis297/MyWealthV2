namespace MyWealthV2.Domain.DueDiligence;

/// <summary>
/// Due-diligence-identity-checks R12: the statement of the person who asks for a check that the person who is checked
/// agreed that their details are compared with electronic sources: the day, and how, in words.
/// </summary>
public sealed record IdentityCheckConsent(DateOnly GivenOn, string How)
{
    public const int HowMaxLength = 500;

    public const string Message = "Consent must give the day it was given and how.";

    /// <summary>A consent of <paramref name="givenOn"/>, a day from 1900-01-01 to the day after
    /// <paramref name="today"/>, and <paramref name="how"/>, trimmed, 1 to 500 characters.</summary>
    public static IdentityCheckConsent Create(DateOnly? givenOn, string? how, DateOnly today)
    {
        if (givenOn is not { } day
            || !EvidenceDays.IsTypedDay(day, today)
            || PersonParticulars.Normalise(how) is not { Length: <= HowMaxLength } text)
        {
            throw new DomainException(Message);
        }

        return new IdentityCheckConsent(day, text);
    }
}

/// <summary>Due-diligence-identity-checks R20: one result of an answer as the platform stores it: a source, what it said
/// of the name, the date of birth and the document, and optionally what it says in words.</summary>
public sealed record IdentityCheckFinding(
    string Source,
    Enums.IdentityCheckOutcome Name,
    Enums.IdentityCheckOutcome DateOfBirth,
    Enums.IdentityCheckOutcome Document,
    string? Detail);
