using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Advice-disclosure R13: one version of what a firm states about one Adviser for its disclosure. Never changed once created: a
/// change is a new version. It does not say that the person is registered, or that no reliability event happened (R16). No
/// domain event (R42).
/// </summary>
public class AdviserStatementVersion : BaseAuditableEntity
{
    private AdviserStatementVersion()
    {
    }

    public int TenantId { get; private set; }

    /// <summary>The Adviser the statement is about, a <see cref="User"/> of the role Adviser.</summary>
    public int AdviserId { get; private set; }

    /// <summary>From 1. An Adviser for whom none was written has version 0, which is no row.</summary>
    public int Number { get; private set; }

    /// <summary>Whether the firm states that the person is a financial adviser who gives advice on its behalf.</summary>
    public bool FinancialAdviser { get; private set; }

    /// <summary>Each reliability event as the firm states it, or null when it states none.</summary>
    public string? Reliability { get; private set; }

    /// <summary>R14: the number of the version that last changed the statement materially, as the person who wrote it said.</summary>
    public int ChangedIn { get; private set; }

    public int WrittenByUserId { get; private set; }

    /// <summary>The name of the person as it was then.</summary>
    public string WrittenByName { get; private set; } = null!;

    public DateTimeOffset WrittenAt { get; private set; }

    /// <summary>R15: whether this version changed the statement materially.</summary>
    public bool Material => ChangedIn == Number;

    /// <summary>R14: the version after <paramref name="previous"/>, or version 1. What cannot be stored throws a
    /// <see cref="DomainException"/>.</summary>
    public static AdviserStatementVersion Write(
        User adviser, AdviserStatementContent content, AdviserStatementVersion? previous, AdvicePerson by, DateTimeOffset at)
    {
        if (adviser is not { Role: UserRole.Adviser, TenantId: { } tenantId })
        {
            throw new DomainException("An adviser statement is about an Adviser.");
        }

        if (content.Refusals() is [var refusal, ..])
        {
            throw new DomainException(refusal.Message);
        }

        if (previous is not null && previous.AdviserId != adviser.Id)
        {
            throw new DomainException("The version before is of another Adviser.");
        }

        var number = (previous?.Number ?? 0) + 1;
        return new AdviserStatementVersion
        {
            TenantId = tenantId,
            AdviserId = adviser.Id,
            Number = number,
            FinancialAdviser = content.FinancialAdviser!.Value,
            Reliability = DisclosureStatementContent.Normalise(content.Reliability),
            ChangedIn = previous is null || content.Material!.Value ? number : previous.ChangedIn,
            WrittenByUserId = by.Id,
            WrittenByName = by.Name,
            WrittenAt = at
        };
    }
}
