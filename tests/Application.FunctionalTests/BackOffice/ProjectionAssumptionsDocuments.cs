extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>The projection assumptions the Back Office tests read: the platform's starting ones, and version 3 of the firm whose
/// risk profiles are those of <see cref="RiskQuestionnaireDocuments.Written"/>.</summary>
internal static class ProjectionAssumptionsDocuments
{
    public static ProjectionAssumptionsItem Starting()
    {
        var version = ProjectionAssumptionsVersion.Starting(1);
        return new ProjectionAssumptionsItem(
            version.Number, version.IsStarting, null, version.Basis, version.InflationPercent, version.ContributionGrowthPercent,
            version.SpendingReturnPercent,
            version.ReturnsInOrder().Select(row => new ProfileReturnItem(row.ProfileName, row.ReturnPercent, true)).ToList(), []);
    }

    /// <summary>One profile of the list has no return, and one return is of a profile that left the list. The percentages have
    /// the decimal places of their columns.</summary>
    public static ProjectionAssumptionsItem Written() => new(
        3, false, RiskQuestionnaireDocuments.WrittenAt, "Our investment committee's view.", 2.00m, 3.00m, 2.50m,
        [
            new ProfileReturnItem("Growth", 5.00m, false), new ProfileReturnItem("Bold", 4.00m, true),
            new ProfileReturnItem("Middle", 3.25m, true), new ProfileReturnItem("Steady", 2.00m, true)
        ],
        ["Cash only"]);
}
