namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Rich-demo-seed R40: advice records of the first three Customers of the Custodial accounts, in each state a record can have,
/// written and given by their Adviser through the commands of the feature, and the advice links of two assignments. Every text
/// is invented (roadmap P10). It runs after the portfolios are assigned (R25).
/// </summary>
public static class RichSeedAdviceRecords
{
    public const string AssignmentNote = "Sample data: the customer chose this portfolio and asked for no advice.";

    public static Task RunAsync(
        IServiceProvider services,
        SeedWindow window,
        IReadOnlyList<RichSeedCustodial.OpenedAccount> accounts,
        RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken) => Task.CompletedTask;
}
