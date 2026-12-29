using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundLimitFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund-limits R15 to R18, R28 (docs/features/fund-limits.md): the breaches of a fund, on §1.1.</summary>
public class FundLimitBreachTests
{
    private const string MeasuredMessage = "A breach that the platform measured is ended by a check and cannot be withdrawn.";
    private const string By = "Alex Admin";
    private static readonly DateOnly Today = new(2028, 5, 16);
    private static readonly DateTimeOffset Now = new(2028, 5, 16, 1, 0, 0, TimeSpan.Zero);

    private static FundLimitBreachChanges Follow(FundLimitCheck check, params FundLimitBreach[] open) =>
        FundLimitBreach.Follow(check, open, NetAssetValue, At);

    /// <summary>The breach of §1.1, on its first day.</summary>
    private static FundLimitBreach Opened(FundLimitCheck? check = null) => Follow(check ?? Check()).Opened.ShouldHaveSingleItem();

    private static FundLimitBreach Recorded(FundLimitGroup group = FundLimitGroup.PieRequirement) => FundLimitBreach.Record(
        Fund, group, " Shareholding in KORU Limited above 20% ", " 21% on the register. ", new DateOnly(2028, 5, 2), 870_000m, 41, By, Today, Now);

    private static LimitBreachStatement Statement(LimitBreachOutcome outcome = LimitBreachOutcome.Material) => new(
        outcome, new DateOnly(2028, 5, 10), " KORU rose by 3.5% in four days. ", "Above its range for four days.");

    /// <summary>§1.1: the week of 8 May 2028.</summary>
    [Test]
    public void TheBreachOfTheExample_OpensContinuesAndEnds()
    {
        var check = Check();
        Follow(Check(FirstDay.AddDays(-1), Mix(432_000m))).Opened.ShouldBeEmpty();

        var (opened, ended) = Follow(check);

        ended.ShouldBeEmpty();
        var breach = opened.ShouldHaveSingleItem();
        check.Lines[2].Breach.ShouldBeSameAs(breach);
        check.Lines.Where((_, index) => index != 2).ShouldAllBe(line => line.Breach == null);
        breach.PublicId.ShouldNotBe(Guid.Empty);
        (breach.TenantId, breach.ManagedFundId, breach.Source, breach.Group, breach.Kind, breach.Category, breach.Status, breach.EndReason).ShouldBe(
            (DealingFixtures.TenantId, DealingFixtures.FundId, LimitBreachSource.Measured, FundLimitGroup.InvestmentPolicy, FundLimitKind.MixRange,
                AssetCategory.AustralasianEquities, LimitBreachStatus.Open, null));
        (breach.FirstDay, breach.LastDay, breach.Min, breach.Max, breach.NetAssetValueOnFirstDay, breach.FoundAt).ShouldBe(
            (FirstDay, FirstDay, 35, 50, NetAssetValue, At));
        Measures(breach).ShouldBe((50.19m, 50.19m, 50.19m));

        foreach (var (day, koru, last, peak) in new[] { (9, 442_500m, 50.45m, 50.45m), (10, 447_000m, 50.70m, 50.70m), (11, 444_000m, 50.53m, 50.70m) })
        {
            var next = Check(new DateOnly(2028, 5, day), Mix(koru));
            var changes = Follow(next, breach);
            (changes.Opened.Count, changes.Ended.Count).ShouldBe((0, 0));
            next.Lines[2].Breach.ShouldBeSameAs(breach);
            breach.LastDay.ShouldBe(new DateOnly(2028, 5, day));
            Measures(breach).ShouldBe((50.19m, last, peak));
        }

        var inside = Check(new DateOnly(2028, 5, 12), Mix(414_400m, 129_600m));
        Follow(inside, breach).Ended.ShouldBe([breach]);
        inside.Lines[2].Breach.ShouldBeNull();
        (breach.Status, breach.EndReason, breach.LastDay, breach.Days(Today)).ShouldBe(
            (LimitBreachStatus.Ended, LimitBreachEndReason.BackInside, new DateOnly(2028, 5, 11), 4));

        static (decimal?, decimal?, decimal?) Measures(FundLimitBreach breach) => (breach.FirstMeasured, breach.LastMeasured, breach.PeakMeasured);
    }

    /// <summary>R16: furthest from the range of that day, below it too, and the earliest day on a tie.</summary>
    [Test]
    public void ThePeak_IsMeasuredFromTheRangeOfItsDay()
    {
        var breach = Opened(Check(target: Target(new(AssetCategory.AustralasianEquities, 60, 55, 70), new(AssetCategory.Other, 40))));
        breach.PeakMeasured.ShouldBe(50.19m);
        breach.PeakDistance.ShouldBe(4.81m);

        // 1.08 from the range of the next day, though its measure is further from the first range.
        Follow(Check(FirstDay.AddDays(1), Mix(400_000m), Target(new(AssetCategory.AustralasianEquities, 60, 49, 70), new(AssetCategory.Other, 40))), breach);
        (breach.LastMeasured, breach.PeakMeasured, breach.Min).ShouldBe((47.92m, 50.19m, 55));

        Follow(Check(FirstDay.AddDays(2), Mix(300_000m), Target(new(AssetCategory.AustralasianEquities, 60, 49, 70), new(AssetCategory.Other, 40))), breach);
        (breach.PeakMeasured, breach.PeakDistance).ShouldBe((40.84m, 8.16m));
    }

    /// <summary>R15: a day that could not be checked leaves the breach as it is.</summary>
    [Test]
    public void ADayThatIsNotChecked_LeavesTheBreach()
    {
        var breach = Opened();

        var changes = Follow(Check(FirstDay.AddDays(1), complete: false), breach);

        (changes.Opened.Count, changes.Ended.Count, breach.Status, breach.LastDay).ShouldBe((0, 0, LimitBreachStatus.Open, FirstDay));
        Follow(Check(FirstDay, complete: false)).Opened.ShouldBeEmpty();
    }

    /// <summary>R15: the row has no range any more, or the fund is no longer taxed.</summary>
    [Test]
    public void ALimitThatIsNoMore_EndsItsBreach()
    {
        var mix = Opened();
        var investors = Follow(Check(investors: Investors(60m, 40m), taxed: true)).Opened;
        investors.Select(row => (row.Group, row.Kind, row.Category, row.Min, row.Max, row.FirstMeasured)).ShouldBe(
        [
            (FundLimitGroup.InvestmentPolicy, FundLimitKind.MixRange, AssetCategory.AustralasianEquities, 35, 50, 50.19m),
            (FundLimitGroup.PieRequirement, FundLimitKind.MinimumInvestors, null, 20, null, 2m),
            (FundLimitGroup.PieRequirement, FundLimitKind.MaximumInvestorInterest, null, null, 20, 60m)
        ]);

        var changes = Follow(
            Check(FirstDay.AddDays(1), target: Target(new TargetMixRowInput(AssetCategory.Other, 100)), investors: Investors(60m, 40m)), mix, investors[1],
            investors[2]);

        changes.Ended.ShouldBe([mix, investors[1], investors[2]], ignoreOrder: true);
        changes.Ended.ShouldAllBe(row => row.EndReason == LimitBreachEndReason.LimitRemoved && row.LastDay == FirstDay && row.Days(Today) == 1);
    }

    [Test]
    public void AfterAnEnd_AnotherBreachOpens()
    {
        var first = Opened();
        Follow(Check(FirstDay.AddDays(1), Mix(432_000m)), first).Ended.Count.ShouldBe(1);

        var second = Opened(Check(FirstDay.AddDays(2)));

        second.ShouldNotBeSameAs(first);
        (second.FirstDay, first.LastDay).ShouldBe((FirstDay.AddDays(2), FirstDay));
        Should.Throw<DomainException>(() => Follow(Check(FirstDay.AddDays(3)), first));
        Should.Throw<DomainException>(() => Follow(Check(), Recorded()));
    }

    /// <summary>R17.</summary>
    [Test]
    public void ARecordedBreach_IsOpenUntilAPersonEndsIt()
    {
        var breach = Recorded();

        (breach.Source, breach.Group, breach.Kind, breach.Category, breach.Title, breach.Description, breach.Status, breach.FirstMeasured).ShouldBe(
            (LimitBreachSource.Recorded, FundLimitGroup.PieRequirement, null, null, "Shareholding in KORU Limited above 20%", "21% on the register.",
                LimitBreachStatus.Open, null));
        (breach.FirstDay, breach.LastDay, breach.Days(Today), breach.NetAssetValueOnFirstDay, breach.FoundAt, breach.RecordedByUserId, breach.RecordedByName)
            .ShouldBe((new DateOnly(2028, 5, 2), null, 15, 870_000m, Now, 41, By));

        Should.Throw<DomainException>(() => breach.EndByPerson(new DateOnly(2028, 5, 1), Today));
        Should.Throw<DomainException>(() => breach.EndByPerson(Today.AddDays(1), Today));
        breach.EndByPerson(new DateOnly(2028, 5, 2), Today);
        (breach.Status, breach.EndReason, breach.LastDay, breach.Days(Today)).ShouldBe(
            (LimitBreachStatus.Ended, LimitBreachEndReason.ByPerson, new DateOnly(2028, 5, 2), 1));
        Should.Throw<DomainException>(() => breach.EndByPerson(Today, Today)).Message.ShouldBe("The breach is not open.");
    }

    [Test]
    public void ARecordedBreach_HasAGroupTwoTextsAndADayThatHasCome()
    {
        var start = Fund.StartDate;
        FundLimitBreach.Record(Fund, FundLimitGroup.InvestmentPolicy, new string('t', 200), new string('d', 2000), start, null, 41, By, Today, Now).FirstDay.ShouldBe(start);

        foreach (var (title, description, firstDay) in new[]
                 {
                     (" ", "d", start), (new string('t', 201), "d", start), ("t", " ", start), ("t", new string('d', 2001), start),
                     ("t", "d", start.AddDays(-1)), ("t", "d", Today.AddDays(1))
                 })
        {
            Should.Throw<DomainException>(
                () => FundLimitBreach.Record(Fund, FundLimitGroup.InvestmentPolicy, title, description, firstDay, null, 41, By, Today, Now));
        }

        Should.Throw<DomainException>(() => FundLimitBreach.Record(Fund, (FundLimitGroup)2, "t", "d", start, null, 41, By, Today, Now));
    }

    /// <summary>R17: kept with the reason, also after an end, whose last day stays.</summary>
    [Test]
    public void ARecordedBreach_MayBeWithdrawn()
    {
        var (open, ended) = (Recorded(), Recorded());
        ended.EndByPerson(new DateOnly(2028, 5, 10), Today);

        foreach (var breach in new[] { open, ended })
        {
            Should.Throw<DomainException>(() => breach.Withdraw(" ", 41, By, Now));
            Should.Throw<DomainException>(() => breach.Withdraw(new string('r', 501), 41, By, Now));
            breach.Withdraw(" The register showed 12%. ", 41, By, Now);
            (breach.Status, breach.EndReason, breach.WithdrawnReason, breach.WithdrawnByUserId, breach.WithdrawnByName, breach.WithdrawnAt).ShouldBe(
                (LimitBreachStatus.Withdrawn, null, "The register showed 12%.", 41, By, Now));
            Should.Throw<DomainException>(() => breach.Withdraw("Again", 41, By, Now)).Message.ShouldBe("The breach is withdrawn.");
            Should.Throw<DomainException>(() => breach.EndByPerson(Today, Today)).Message.ShouldBe("The breach is not open.");
        }

        (open.LastDay, open.Days(Today), ended.LastDay, ended.Days(Today)).ShouldBe((null, null, new DateOnly(2028, 5, 10), 9));
    }

    [Test]
    public void AMeasuredBreach_RefusesAPerson()
    {
        var breach = Opened();

        Should.Throw<DomainException>(() => breach.EndByPerson(Today, Today)).Message.ShouldBe(MeasuredMessage);
        Should.Throw<DomainException>(() => breach.Withdraw("Wrong", 41, By, Now)).Message.ShouldBe(MeasuredMessage);
    }

    /// <summary>R18: the two outcomes of the group of the breach, and no other.</summary>
    [TestCase(LimitBreachOutcome.Material, FundLimitGroup.InvestmentPolicy)]
    [TestCase(LimitBreachOutcome.NotMaterial, FundLimitGroup.InvestmentPolicy)]
    [TestCase(LimitBreachOutcome.RequirementNotMet, FundLimitGroup.PieRequirement)]
    [TestCase(LimitBreachOutcome.ExceptionApplies, FundLimitGroup.PieRequirement)]
    public void AnOutcome_IsOneOfItsGroup(LimitBreachOutcome outcome, FundLimitGroup group)
    {
        foreach (var other in Enum.GetValues<FundLimitGroup>())
        {
            Statement(outcome).RefusalFor(Recorded(other), Today)?.Field.ShouldBe(other == group ? null : "Outcome");
            (Statement(outcome).RefusalFor(Recorded(other), Today) is null).ShouldBe(other == group);
        }

        Statement((LimitBreachOutcome)4).RefusalFor(Recorded(group), Today)?.Field.ShouldBe("Outcome");
    }

    /// <summary>R18: every assessment is kept, and the latest is the current one.</summary>
    [Test]
    public void AnAssessment_IsKeptBesideTheNext()
    {
        var breach = Opened();
        breach.CurrentAssessment.ShouldBeNull();

        var first = breach.Assess(Statement(), 41, By, Today, Now);
        first.PublicId.ShouldNotBe(Guid.Empty);
        (first.TenantId, first.Outcome, first.AwareOn, first.Cause, first.Reason, first.CorrectionSteps, first.PreventionSteps, first.Timeframe, first.ReportedOn)
            .ShouldBe((DealingFixtures.TenantId, LimitBreachOutcome.Material, new DateOnly(2028, 5, 10), "KORU rose by 3.5% in four days.",
                "Above its range for four days.", null, null, null, null));
        (first.AssessedByUserId, first.AssessedByName, first.AssessedAt).ShouldBe((41, By, Now));
        var second = breach.Assess(
            Statement(LimitBreachOutcome.NotMaterial) with { CorrectionSteps = " Sold ", PreventionSteps = " Reviewed ", Timeframe = " Soon ", ReportedOn = Today },
            42, "Bo Admin", Today, Now);

        breach.Assessments.ShouldBe([first, second]);
        breach.CurrentAssessment.ShouldBeSameAs(second);
        (second.CorrectionSteps, second.PreventionSteps, second.Timeframe, second.ReportedOn).ShouldBe(("Sold", "Reviewed", "Soon", Today));
        breach.Status.ShouldBe(LimitBreachStatus.Open);
    }

    [Test]
    public void AStatement_OutsideItsShape_IsRefusedAtItsField()
    {
        var breach = Opened();
        foreach (var (statement, field) in new[]
                 {
                     (Statement() with { AwareOn = FirstDay.AddDays(-1) }, "AwareOn"), (Statement() with { AwareOn = Today.AddDays(1) }, "AwareOn"),
                     (Statement() with { Cause = " " }, "Cause"), (Statement() with { Reason = new string('r', 2001) }, "Reason"),
                     (Statement() with { CorrectionSteps = "" }, "CorrectionSteps"), (Statement() with { PreventionSteps = new string('p', 2001) }, "PreventionSteps"),
                     (Statement() with { Timeframe = new string('t', 501) }, "Timeframe"),
                     (Statement() with { ReportedOn = new DateOnly(2028, 5, 9) }, "ReportedOn"), (Statement() with { ReportedOn = Today.AddDays(1) }, "ReportedOn")
                 })
        {
            statement.RefusalFor(breach, Today)?.Field.ShouldBe(field);
            Should.Throw<DomainException>(() => breach.Assess(statement, 41, By, Today, Now));
        }

        breach.Assessments.ShouldBeEmpty();
        var withdrawn = Recorded();
        withdrawn.Withdraw("Wrong", 41, By, Now);
        Should.Throw<DomainException>(() => withdrawn.Assess(Statement(LimitBreachOutcome.RequirementNotMet), 41, By, Today, Now)).Message
            .ShouldBe("The breach is withdrawn.");
    }

    /// <summary>R28: a day of the quarter outside, and a limit of the investment policy.</summary>
    [Test]
    public void ABreach_IsOfEveryQuarterItWasOutsideIn()
    {
        var ended = Recorded(FundLimitGroup.InvestmentPolicy);
        ended.EndByPerson(new DateOnly(2028, 5, 10), Today);
        Quarters(ended).ShouldBe([new DateOnly(2028, 6, 30)]);
        Quarters(Recorded(FundLimitGroup.InvestmentPolicy)).ShouldBe([new DateOnly(2028, 6, 30), new DateOnly(2028, 9, 30)]);
        Quarters(Recorded()).ShouldBeEmpty();
        var withdrawn = Recorded(FundLimitGroup.InvestmentPolicy);
        withdrawn.Withdraw("Wrong", 41, By, Now);
        Quarters(withdrawn).ShouldBeEmpty();

        static IEnumerable<DateOnly> Quarters(FundLimitBreach breach) =>
            new DateOnly[] { new(2028, 3, 31), new(2028, 6, 30), new(2028, 9, 30) }.Where(breach.IsOfQuarter);
    }
}
