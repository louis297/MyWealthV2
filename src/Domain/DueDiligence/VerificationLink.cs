namespace MyWealthV2.Domain.DueDiligence;

/// <summary>Due-diligence-identity-checks R27: a link as a person states it with a verification: the mechanism, a note,
/// and the day it was made, or null while it is open.</summary>
public sealed record LinkStatement(LinkMechanism Mechanism, string? Note, DateOnly? CompletedOn);

/// <summary>Due-diligence-identity-checks R29: what a completed link by first payment copied of its receipt.</summary>
public sealed record LinkReceipt(int TransactionId, DateOnly ValueDate, string? PayerName, string? PayerAccount);

/// <summary>Due-diligence-identity-checks R28: the completion of a link: the day, who with the name as it was then,
/// when, a note, and for a first payment its receipt.</summary>
public sealed record LinkCompletion(DateOnly On, int ByUserId, string ByName, DateTimeOffset At, string? Note, LinkReceipt? Receipt);

/// <summary>
/// Due-diligence-identity-checks R27 to R29: the link of an electronic verification, open or complete. It is the
/// statement of a person of the firm: the platform compares no face and matches no payer (R31).
/// </summary>
public sealed record VerificationLink(LinkMechanism Mechanism, string? Note, LinkCompletion? Completed)
{
    public const int NoteMaxLength = 1000;

    public const string ShapeMessage =
        "Link must give a mechanism of Biometric, FirstPayment, InPersonVisit or Other, a note of at most 1,000 characters, and completedOn as null or a date from 1900-01-01 to the day after the current UTC day.";

    public const string OnlyElectronicMessage = "Only an electronic verification takes a link.";

    public const string OtherNoteMessage = "A link by Other needs a note.";

    public const string FirstPaymentOpenMessage = "A link by FirstPayment is completed once the payment has arrived, so completedOn must be null.";

    public const string NoOpenLinkMessage = "The verification has no open link.";

    public const string CompletedOnMessage =
        "CompletedOn is required and must be a date from 1900-01-01 to the day after the current UTC day.";

    public const string NoteMessage = "Note must be 1 to 1,000 characters.";

    /// <summary>R29.</summary>
    public const string ReceiptMessage =
        "Receipt must be a deposit of this Customer that came from a bank statement line and is not reversed.";

    /// <summary>R29.</summary>
    public const string ReceiptMechanismMessage = "Receipt is taken by a link by FirstPayment only.";

    /// <summary>R29.</summary>
    public const string FirstPaymentNoteMessage = "Note is required when a link by FirstPayment is completed without a receipt.";

    /// <summary>R28: open while it is not completed.</summary>
    public bool IsOpen => Completed is null;

    /// <summary>R27: the refusals of <paramref name="link"/> on a verification of <paramref name="method"/>, at its
    /// field <c>Link</c>; empty when it may be stated. <paramref name="today"/> is the current UTC day.</summary>
    public static IReadOnlyList<DueDiligenceRefusal> RefusalsOf(VerificationMethod method, LinkStatement? link, DateOnly today)
    {
        if (link is null)
        {
            return [];
        }

        if (method != VerificationMethod.Electronic)
        {
            return [new DueDiligenceRefusal("Link", OnlyElectronicMessage)];
        }

        if (!Enum.IsDefined(link.Mechanism)
            || PersonParticulars.Normalise(link.Note) is { Length: > NoteMaxLength }
            || (link.CompletedOn is { } day && !EvidenceDays.IsTypedDay(day, today)))
        {
            return [new DueDiligenceRefusal("Link", ShapeMessage)];
        }

        if (link.Mechanism == LinkMechanism.Other && PersonParticulars.Normalise(link.Note) is null)
        {
            return [new DueDiligenceRefusal("Link", OtherNoteMessage)];
        }

        // R27: a first payment arrives after the account opens, so that link is completed with R28.
        return link is { Mechanism: LinkMechanism.FirstPayment, CompletedOn: not null }
            ? [new DueDiligenceRefusal("Link", FirstPaymentOpenMessage)]
            : [];
    }
}
