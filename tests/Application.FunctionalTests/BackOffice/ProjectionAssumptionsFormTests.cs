extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;
using BackOfficeHost::MyWealthV2.BackOffice.Components.Pages;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>Back-office-advice BO-A18: the form of a new version of the projection assumptions.</summary>
public class ProjectionAssumptionsFormTests
{
    private static readonly string[] Profiles = ["Cash only", "Steady", "Middle", "Bold"];

    /// <summary>A row for each profile of the current list, in its order and with the return of the version, whatever the case of
    /// the name; and what is left behind.</summary>
    [Test]
    public void TheForm_StartsWithTheContentOfTheVersion_ForTheProfilesOfToday()
    {
        var form = ProjectionAssumptionsForm.From(ProjectionAssumptionsDocuments.Written(), ["Cash only", "steady", "Middle", "Bold"]);

        (form.Replaces, form.Basis).ShouldBe((3, "Our investment committee's view."));
        (form.InflationPercent, form.ContributionGrowthPercent, form.SpendingReturnPercent).ShouldBe((2m, 3m, 2.5m));
        form.Returns.Select(row => (row.Profile, row.Percent))
            .ShouldBe([("Cash only", (decimal?)null), ("steady", 2m), ("Middle", 3.25m), ("Bold", 4m)]);
        form.NotCarriedOver.ShouldBe(["Growth"]);
        form.HasProblem.ShouldBeFalse();
    }

    [Test]
    public void TheBody_IsTheWholeDocument_WithTheReturnsThatAreThere()
    {
        var form = ProjectionAssumptionsForm.From(ProjectionAssumptionsDocuments.Written(), Profiles);
        form.Basis = "  ";
        form.InflationPercent = 0m;
        form.Returns[0].Percent = 0m;
        form.Returns[3].Percent = null;

        var body = form.ToBody();

        (body.Replaces, body.Basis, body.InflationPercent, body.ContributionGrowthPercent, body.SpendingReturnPercent)
            .ShouldBe((3, null, 0m, 3m, 2.5m));
        body.Returns.ShouldBe(
            [new ProfileReturnInput("Cash only", 0m), new ProfileReturnInput("Steady", 2m), new ProfileReturnInput("Middle", 3.25m)]);
        form.Basis = " Our own view. ";
        form.ToBody().Basis.ShouldBe("Our own view.");
    }

    [TestCase(null, false)]
    [TestCase(-0.01, false)]
    [TestCase(0, true)]
    [TestCase(3.25, true)]
    [TestCase(3.255, false)]
    [TestCase(20, true)]
    [TestCase(20.01, false)]
    public void APercentage_IsFrom0To20_WithTwoDecimalPlaces(double? value, bool taken)
    {
        var percent = (decimal?)value;
        ProjectionAssumptionsForm.ProblemOf(percent).ShouldBe(taken ? null : ProjectionAssumptionsForm.PercentProblem);

        foreach (var set in new Action<ProjectionAssumptionsForm>[]
                 {
                     form => form.InflationPercent = percent, form => form.ContributionGrowthPercent = percent,
                     form => form.SpendingReturnPercent = percent
                 })
        {
            var form = ProjectionAssumptionsForm.From(ProjectionAssumptionsDocuments.Written(), Profiles);
            set(form);
            form.HasProblem.ShouldBe(!taken);
        }
    }

    [Test]
    public void AReturnThatIsNone_IsNamed_AndOneProfileNeedsAReturn()
    {
        var form = ProjectionAssumptionsForm.From(ProjectionAssumptionsDocuments.Written(), Profiles);
        form.ReturnProblems().ShouldBeEmpty();

        form.Returns[1].Percent = 21m;
        form.ReturnProblems().ShouldBe([$"Steady: {ProjectionAssumptionsForm.PercentProblem}"]);
        form.HasProblem.ShouldBeTrue();

        foreach (var row in form.Returns)
        {
            row.Percent = null;
        }

        form.ReturnProblems().ShouldBe([ProjectionAssumptionsForm.NoReturnProblem]);
        form.HasProblem.ShouldBeTrue();
    }
}
