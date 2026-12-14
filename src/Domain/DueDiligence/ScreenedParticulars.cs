namespace MyWealthV2.Domain.DueDiligence;

/// <summary>
/// Due-diligence-screening R10, R16: the name and the date of birth a screening screened, copied from a submission.
/// Two are equal character for character, a missing field equal to a missing one.
/// </summary>
public sealed record ScreenedParticulars(string? FirstName, string? MiddleNames, string FamilyName, DateOnly DateOfBirth)
{
    /// <summary>The particulars of a party that can be screened: null without a family name or a date of birth.</summary>
    public static ScreenedParticulars? Of(PersonParticulars particulars) =>
        particulars.FamilyName is { } familyName && particulars.DateOfBirth is { } dateOfBirth
            ? new ScreenedParticulars(particulars.FirstName, particulars.MiddleNames, familyName, dateOfBirth)
            : null;
}
