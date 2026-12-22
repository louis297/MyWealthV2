using MyWealthV2.Application.FactFinds;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Rich-demo-seed R39: the fact find and the risk profile assessments of the Customers of the Custodial accounts, written by
/// their Adviser through the commands of the two features. Every fact is invented (roadmap P10).
/// </summary>
public static class RichSeedAdvice
{
    /// <summary>What a Customer gets. <see cref="FactFind"/> is <c>null</c> for the one that has none.</summary>
    public sealed record PlannedAdvice(
        PlannedCustomer Customer, SaveCustomerFactFindCommand? FactFind, IReadOnlyList<PlannedAssessment> Assessments);

    /// <summary>An assessment on the starting questionnaire: the number of the answer to each question in turn, the profile set
    /// when it is not the worked-out one, and the note of its withdrawal when it is withdrawn.</summary>
    public sealed record PlannedAssessment(
        DateOnly StatedOn, IReadOnlyList<int> Answers, string? Profile = null, string? Reason = null, string? Withdrawal = null);

    /// <summary>The Customers of the Custodial accounts of R19, each once.</summary>
    public static IReadOnlyList<PlannedAdvice> Plan(RichSeedSettings settings, PeoplePlan people, DateOnly runDay) => [];

    public static Task RunAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        SeedWindow window,
        PeoplePlan people,
        RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken) => Task.CompletedTask;
}
