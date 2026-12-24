using System.Globalization;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.Enums.DisclosureSection;
using static MyWealthV2.Domain.UnitTests.Disclosure.DisclosureStatements;

namespace MyWealthV2.Domain.UnitTests.Disclosure;

/// <summary>Advice-disclosure R24 to R29: what a Customer has been given, worked out from the versions, the lines and a day.</summary>
public class DisclosureStateTests
{
    private static readonly DisclosureSection[] FirstStage = [Products, Limits, Fees, Conflicts];

    /// <summary>Version 1 on 2026-12-21, version 2 with a new fee on 2027-03-10.</summary>
    private static readonly DisclosureStatementVersion V1 = On(Write(null, Six), new DateOnly(2026, 12, 21));

    private static readonly DisclosureStatementVersion V2 = On(Write(V1, Six, Fees), new DateOnly(2027, 3, 10));

    /// <summary>A correction that is not material, on the day of version 2.</summary>
    private static readonly DisclosureStatementVersion V3 = On(Write(V2, Six), new DateOnly(2027, 3, 10));

    private static readonly AdviserStatementVersion Alex1 = Adviser(21, null, new DateOnly(2026, 12, 21));

    [Test]
    public void WithNothingWritten_EachStageIsIncomplete_AndThereIsNoSection()
    {
        var state = DisclosureStates.Of([], [], []);

        (state.Statement, state.Sections.Count).ShouldBe((null, 0));
        state.Adviser.ShouldBe(new AdviserDisclosure(null, AdviserStatementState.NoStatement, null));
        Stages(state).ShouldBe((StageState.Incomplete, StageState.Incomplete));
    }

    [Test]
    public void ALineOfTheFirstStage_CompletesIt_AndNotTheSecond()
    {
        var line = Line(V1, FirstStage, Alex1);

        var state = DisclosureStates.Of([V1], [Alex1], [line]);

        state.Statement.ShouldBe(V1);
        States(state).ShouldBe(
        [
            (Products, SectionState.Given), (Limits, SectionState.Given), (Fees, SectionState.Given), (Conflicts, SectionState.Given),
            (Complaints, SectionState.NotGiven), (Duties, SectionState.NotGiven)
        ]);
        state.Sections[0].Given.ShouldBe(line);
        state.Sections[4].Given.ShouldBeNull();
        state.Adviser.ShouldBe(new AdviserDisclosure(Alex1, AdviserStatementState.Given, line));
        Stages(state).ShouldBe((StageState.Complete, StageState.Incomplete));
        Stages(DisclosureStates.Of([V1], [Alex1], [line, Line(V1, [Complaints, Duties])]))
            .ShouldBe((StageState.Complete, StageState.Complete));
    }

    [Test]
    public void OnePartOfTheFirstStageLeftOut_LeavesItIncomplete()
    {
        foreach (var missing in FirstStage)
        {
            Stages(DisclosureStates.Of([V1], [Alex1], [Line(V1, FirstStage.Except([missing]), Alex1)])).Item1
                .ShouldBe(StageState.Incomplete, missing.ToString());
        }

        Stages(DisclosureStates.Of([V1], [Alex1], [Line(V1, FirstStage)])).Item1.ShouldBe(StageState.Incomplete);
        Stages(DisclosureStates.Of([V1], [], [Line(V1, FirstStage)])).Item1.ShouldBe(StageState.Incomplete);
    }

    [Test]
    public void AMaterialChange_ReadsChanged_AndACorrectionDoesNot()
    {
        var line = Line(V1, FirstStage, Alex1);

        var state = DisclosureStates.Of([V1, V2, V3], [Alex1], [line]);

        state.Statement.ShouldBe(V3);
        States(state).Take(4).ShouldBe(
            [(Products, SectionState.Given), (Limits, SectionState.Given), (Fees, SectionState.Changed), (Conflicts, SectionState.Given)]);
        state.Sections[2].Changes.ShouldBe([V2]);
        state.Sections[2].ChangedIn.ShouldBe(2);
        state.Sections[1].Changes.ShouldBeEmpty();
        Stages(state).Item1.ShouldBe(StageState.Incomplete);

        var given = Line(V3, [Fees]);
        state = DisclosureStates.Of([V1, V2, V3], [Alex1], [line, given]);
        (state.Sections[2].State, state.Sections[2].Given, state.Sections[2].Changes.Count).ShouldBe((SectionState.Given, given, 0));
        Stages(state).Item1.ShouldBe(StageState.Complete);
    }

    [Test]
    public void TheHighestVersionCounts_AndTheLatestDayAmongEquals()
    {
        var newer = Line(V3, [Fees], day: new DateOnly(2027, 3, 11));
        var older = Line(V1, [Fees, Limits], day: new DateOnly(2027, 4, 1));
        var again = Line(V1, [Limits], day: new DateOnly(2027, 4, 2));

        var state = DisclosureStates.Of([V1, V2, V3], [Alex1], [older, again, newer]);

        (SectionOf(state, Fees)?.Given).ShouldBe(newer);
        (SectionOf(state, Limits)?.Given).ShouldBe(again);
    }

    [Test]
    public void ASectionWithNoTextInTheCurrentVersion_IsNotAsked_AndOneThatComesBackIsChanged()
    {
        var without = On(Write(V1, Six.Except([Limits])), new DateOnly(2027, 1, 5));
        var back = On(Write(without, Six), new DateOnly(2027, 1, 6));
        var line = Line(V1, FirstStage, Alex1);

        var state = DisclosureStates.Of([V1, without], [Alex1], [line]);
        SectionOf(state, Limits).ShouldBeNull();
        Stages(state).Item1.ShouldBe(StageState.Complete);

        var returned = SectionOf(DisclosureStates.Of([V1, without, back], [Alex1], [line]), Limits);
        (returned?.State).ShouldBe(SectionState.Changed);
        returned!.Changes.ShouldBe([back]);
    }

    [Test]
    public void AStatementWithNoTextOfAStage_LeavesThatStageIncomplete()
    {
        var late = On(Write(null, [Complaints, Duties]), new DateOnly(2026, 12, 21));

        Stages(DisclosureStates.Of([late], [Alex1], [Line(late, [Complaints, Duties], Alex1)]))
            .ShouldBe((StageState.Incomplete, StageState.Complete));
    }

    [Test]
    public void TheAdviserStatement_FollowsTheSameRule_AndALineOfAnotherAdviserCountsForNothing()
    {
        var alex2 = Adviser(21, Alex1, new DateOnly(2027, 2, 1), material: true);
        var alex3 = Adviser(21, alex2, new DateOnly(2027, 2, 2), material: false);
        var bob = Adviser(22, null, new DateOnly(2026, 12, 21));
        var line = Line(null, [], Alex1);

        DisclosureStates.Of([], [Alex1], []).Adviser.State.ShouldBe(AdviserStatementState.NotGiven);
        DisclosureStates.Of([], [Alex1], [line]).Adviser.State.ShouldBe(AdviserStatementState.Given);
        DisclosureStates.Of([], [Alex1, alex2, alex3], [line]).Adviser
            .ShouldBe(new AdviserDisclosure(alex3, AdviserStatementState.Changed, line));
        DisclosureStates.Of([], [Alex1, alex2, alex3], [line, Line(null, [], alex2)]).Adviser.State
            .ShouldBe(AdviserStatementState.Given);
        DisclosureStates.Of([], [bob], [line]).Adviser.ShouldBe(new AdviserDisclosure(bob, AdviserStatementState.NotGiven, null));
    }

    [Test]
    public void AWithdrawnLine_CountsForNothing()
    {
        var line = Line(V1, FirstStage, Alex1);
        line.Withdraw("Recorded under the wrong customer.", new AdvicePerson(21, "Alex Adviser"), At(new DateOnly(2027, 1, 5)));

        var state = DisclosureStates.Of([V1], [Alex1], [line]);

        States(state).ShouldAllBe(entry => entry.Item2 == SectionState.NotGiven);
        state.Adviser.State.ShouldBe(AdviserStatementState.NotGiven);
        DisclosureStates.FeeScheduleChangedOn([line], [new DateOnly(2027, 1, 1)]).ShouldBeNull();
    }

    [Test]
    public void AsOfADay_OnlyWhatWasWrittenAndGivenByThen_Counts()
    {
        var given = Line(V1, FirstStage, Alex1, new DateOnly(2026, 12, 23));

        StageOn(new DateOnly(2026, 12, 20)).ShouldBe(StageState.Incomplete);
        DisclosureStates.Of([V1, V2], [Alex1], [given], new DateOnly(2026, 12, 20)).Statement.ShouldBeNull();
        DisclosureStates.Of([V1, V2], [Alex1], [given], new DateOnly(2026, 12, 20)).Adviser.State
            .ShouldBe(AdviserStatementState.NoStatement);
        StageOn(new DateOnly(2026, 12, 22)).ShouldBe(StageState.Incomplete);
        StageOn(new DateOnly(2026, 12, 23)).ShouldBe(StageState.Complete);
        StageOn(new DateOnly(2027, 3, 9)).ShouldBe(StageState.Complete);
        StageOn(new DateOnly(2027, 3, 10)).ShouldBe(StageState.Incomplete);

        StageState StageOn(DateOnly day) => DisclosureStates.Of([V1, V2], [Alex1], [given], day).NatureAndScope;
    }

    [Test]
    public void AVersionWrittenOnAMorningInNewZealand_IsNotOneOfTheDayBefore()
    {
        // 09:00 on 10 March in New Zealand, and 20:00 on 9 March in UTC.
        var morning = new DateTimeOffset(2027, 3, 9, 20, 0, 0, TimeSpan.Zero);
        var given = Line(V1, FirstStage, Alex1, new DateOnly(2026, 12, 23));
        var v2 = WrittenAt(Write(V1, Six, Fees), morning);
        var alex2 = Adviser(21, Alex1, morning);

        var before = DisclosureStates.Of([V1, v2], [Alex1, alex2], [given], new DateOnly(2027, 3, 9));
        (before.Statement, before.Adviser.Statement, before.NatureAndScope).ShouldBe((V1, Alex1, StageState.Complete));

        var onTheDay = DisclosureStates.Of([V1, v2], [Alex1, alex2], [given], new DateOnly(2027, 3, 10));
        (onTheDay.Statement, onTheDay.Adviser.Statement, onTheDay.NatureAndScope).ShouldBe((v2, alex2, StageState.Incomplete));
    }

    [TestCase("2027-03-10T10:59:59Z", "2027-03-10")]
    [TestCase("2027-03-10T11:00:00Z", "2027-03-11")]
    [TestCase("2027-07-10T11:59:59Z", "2027-07-10")]
    [TestCase("2027-07-10T12:00:00Z", "2027-07-11")]
    public void TheDayOfAVersion_ChangesAtMidnightInNewZealand(string writtenAt, string day)
    {
        var version = WrittenAt(Write(null, Six), DateTimeOffset.Parse(writtenAt, CultureInfo.InvariantCulture));
        var first = DateOnly.Parse(day, CultureInfo.InvariantCulture);

        DisclosureStates.Of([version], [], [], first.AddDays(-1)).Statement.ShouldBeNull();
        DisclosureStates.Of([version], [], [], first).Statement.ShouldBe(version);
    }

    [Test]
    public void TheMarkOfANewFeeSchedule_IsTheLatestFirstDayAfterTheLatestLineOfFees()
    {
        var first = Line(V3, [Fees], day: new DateOnly(2027, 3, 11));
        var later = Line(V1, [Fees], day: new DateOnly(2027, 4, 1));

        DisclosureStates.FeeScheduleChangedOn(
            [first, later], [new DateOnly(2027, 3, 20), new DateOnly(2027, 4, 1)]).ShouldBeNull();
        DisclosureStates.FeeScheduleChangedOn(
                [first, later], [new DateOnly(2027, 4, 2), new DateOnly(2027, 5, 1), new DateOnly(2027, 1, 1)])
            .ShouldBe(new DateOnly(2027, 5, 1));
        DisclosureStates.FeeScheduleChangedOn([Line(V1, [Limits])], [new DateOnly(2027, 5, 1)]).ShouldBeNull();
    }

    private static SectionDisclosure? SectionOf(DisclosureState state, DisclosureSection section) =>
        state.Sections.SingleOrDefault(entry => entry.Section == section);

    private static (StageState, StageState) Stages(DisclosureState state) => (state.NatureAndScope, state.Advice);

    private static (DisclosureSection, SectionState)[] States(DisclosureState state) =>
        state.Sections.Select(entry => (entry.Section, entry.State)).ToArray();
}
