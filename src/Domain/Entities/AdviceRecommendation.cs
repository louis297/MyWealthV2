using MyWealthV2.Domain.AdviceRecords;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Advice-records R11, R12: what a person recommends for one Custodial account of the Customer, or for a new one. Its PublicId
/// stays from its first write (R43). A save writes the rows of a record again, so the internal id does not stay while the
/// record is in preparation, and nothing names it before the give.
/// </summary>
public class AdviceRecommendation : BaseAuditableEntity
{
    private readonly List<AdviceRecommendationGoal> _goals = [];

    private AdviceRecommendation()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int AdviceRecordId { get; private set; }

    /// <summary>R11: the place in the order sent, from 0.</summary>
    public int Position { get; private set; }

    /// <summary>The account, or null for a new account that the Customer does not have yet.</summary>
    public int? AccountId { get; private set; }

    public AdviceAction Action { get; private set; }

    /// <summary>The portfolio of an Assign or a Change.</summary>
    public int? PortfolioId { get; private set; }

    public string? Reasons { get; private set; }

    public string? Benefits { get; private set; }

    public string? Risks { get; private set; }

    public string? Alternatives { get; private set; }

    public string? WhatChanges { get; private set; }

    public string? DepartureReason { get; private set; }

    /// <summary>R24, R27: the profile match as it was at the give. It and the next three are null before the give.</summary>
    public ProfileMatch? ProfileMatch { get; private set; }

    /// <summary>R27: the portfolio as its read gave it at the give, as JSON.</summary>
    public string? PortfolioJson { get; private set; }

    /// <summary>R27: the portfolio the account followed at the give.</summary>
    public int? HeldPortfolioId { get; private set; }

    public string? HeldPortfolioName { get; private set; }

    /// <summary>R13: the goals it serves, in no order.</summary>
    public IReadOnlyList<AdviceRecommendationGoal> Goals => _goals;

    /// <summary>R27: the portfolio the account follows at the moment of <paramref name="basis"/>, for an action that starts from
    /// one; else null.</summary>
    public int? HeldPortfolioIn(AdviceBasis basis) =>
        Action != AdviceAction.Assign && AccountId is { } account ? basis.Accounts[account].HeldPortfolioId : null;

    /// <summary>R22: the portfolio the recommendation is of, the one named, and for a Keep the one the account follows; null for
    /// a Remove, and for a Keep on an account that follows none.</summary>
    public int? PortfolioIn(AdviceBasis basis) => Action == AdviceAction.Keep ? HeldPortfolioIn(basis) : PortfolioId;

    /// <summary>R22: the profile match of the portfolio, or null for a recommendation of none.</summary>
    public ProfileMatch? MatchIn(AdviceBasis basis) => ProfileMatches.Of(
        PortfolioIn(basis) is { } portfolio ? basis.Portfolios[portfolio].Match : null, basis.Profile is not null);

    /// <summary>R21, R23, R26: what the recommendation still needs, in the order of <see cref="AdviceGap"/>. A portfolio for which
    /// the firm states no risk profile needs a reason as a departure does: the person who advises may also be the one who states
    /// it.</summary>
    public IReadOnlyList<AdviceNeed> Needs(AdviceBasis basis)
    {
        var needs = new List<AdviceNeed>();
        AddIf(Reasons is null, AdviceGap.Reasons, AdviceNeed.ReasonsMessage);
        AddIf(Risks is null, AdviceGap.Risks, AdviceNeed.RisksMessage);
        AddIf(
            Action is AdviceAction.Change or AdviceAction.Remove && WhatChanges is null,
            AdviceGap.WhatChanges,
            AdviceNeed.WhatChangesMessage);
        AddIf(
            MatchIn(basis) is Enums.ProfileMatch.NotNamed or Enums.ProfileMatch.NotStated && DepartureReason is null,
            AdviceGap.DepartureReason,
            AdviceNeed.DepartureReasonMessage);
        if (AccountId is { } account && AccountRefusal(basis.Accounts[account]) is { } message)
        {
            AddIf(true, AdviceGap.Account, message);
        }

        AddIf(
            PortfolioId is { } named && !basis.Portfolios[named].IsActive,
            AdviceGap.Portfolio,
            AdviceNeed.PortfolioMessage);
        AddIf(_goals.Exists(goal => !basis.Goals.Contains(goal.GoalId)), AdviceGap.Goals, AdviceNeed.GoalsMessage);
        return needs;

        void AddIf(bool missing, AdviceGap gap, string text)
        {
            if (missing)
            {
                needs.Add(new AdviceNeed(gap, new AdviceRefusal(nameof(AdviceRecord.Recommendations), text)));
            }
        }
    }

    /// <summary>R27: keeps what <paramref name="basis"/> says at the give. A Keep then names the portfolio the account
    /// follows.</summary>
    internal void Keep(AdviceBasis basis)
    {
        ProfileMatch = MatchIn(basis);
        HeldPortfolioId = HeldPortfolioIn(basis);
        HeldPortfolioName = HeldPortfolioId is { } held ? basis.Portfolios[held].Name : null;
        PortfolioId = PortfolioIn(basis);
        PortfolioJson = PortfolioId is { } portfolio ? basis.Portfolios[portfolio].Json : null;
    }

    /// <summary>R26: why the action does not start from where the account is, or null.</summary>
    private string? AccountRefusal(AdviceAccount account)
    {
        if (!account.IsOpenCustodial)
        {
            return AdviceRecordContent.AccountMessage;
        }

        if (Action == AdviceAction.Assign)
        {
            return account.HeldPortfolioId is null ? null : AdviceNeed.AssignMessage;
        }

        if (account.HeldPortfolioId is null)
        {
            return AdviceNeed.HeldMessage;
        }

        return Action == AdviceAction.Change && account.HeldPortfolioId == PortfolioId ? AdviceNeed.SamePortfolioMessage : null;
    }

    internal static AdviceRecommendation Create(
        int tenantId, int position, AdviceRecommendationEntry entry, AdviceReferences references)
    {
        var recommendation = new AdviceRecommendation
        {
            PublicId = entry.Id ?? Guid.NewGuid(),
            TenantId = tenantId,
            Position = position,
            AccountId = entry.AccountId is { } account ? references.Accounts[account] : null,
            Action = entry.Action!.Value,
            PortfolioId = entry.PortfolioId is { } portfolio ? references.Portfolios[portfolio] : null,
            Reasons = AdviceRecordContent.Normalise(entry.Reasons),
            Benefits = AdviceRecordContent.Normalise(entry.Benefits),
            Risks = AdviceRecordContent.Normalise(entry.Risks),
            Alternatives = AdviceRecordContent.Normalise(entry.Alternatives),
            WhatChanges = AdviceRecordContent.Normalise(entry.WhatChanges),
            DepartureReason = AdviceRecordContent.Normalise(entry.DepartureReason)
        };
        recommendation._goals.AddRange(
            entry.GoalIds.Select(goal => AdviceRecommendationGoal.Create(tenantId, references.Goals[goal])));
        return recommendation;
    }
}
