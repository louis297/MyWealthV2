using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.Enums.DisclosureSection;
using static MyWealthV2.Domain.UnitTests.Disclosure.DisclosureStatements;

namespace MyWealthV2.Domain.UnitTests.Disclosure;

/// <summary>Advice-disclosure R32: whether advice may be given under the firm's setting, and which part fails, in its order.</summary>
public class DisclosureGateTests
{
    private static readonly DateOnly Written = new(2026, 12, 21);
    private static readonly DisclosureSection[] FirstStage = [Products, Limits, Fees, Conflicts];
    private static readonly DisclosureStatementVersion V1 = On(Write(null, Six), Written);
    private static readonly AdviserStatementVersion Alex1 = Adviser(21, null, Written);

    private static readonly DisclosureState Nothing = DisclosureStates.Of([], [], []);
    private static readonly DisclosureState Complete = DisclosureStates.Of([V1], [Alex1], [Line(V1, FirstStage, Alex1)]);

    [Test]
    public void WithTheSettingOff_NothingFails()
    {
        DisclosureGate.Check(new DisclosureSettings(false), Nothing, Nothing).ShouldBeNull();
        DisclosureGate.Check(new DisclosureSettings(false), Nothing, Complete).ShouldBeNull();
    }

    [Test]
    public void ACompleteStageOnTheDay_IsTaken_WhateverItIsNow()
    {
        ShouldFail(Nothing, Nothing, DisclosureGatePart.NoStatement);
        DisclosureGate.Check(new DisclosureSettings(true), Complete, Complete).ShouldBeNull();
        DisclosureGate.Check(new DisclosureSettings(true), Complete, Nothing).ShouldBeNull();
    }

    [Test]
    public void AStatementWithNoTextOfTheStage_IsNoStatement()
    {
        var late = On(Write(null, [Complaints, Duties]), Written);

        ShouldFail(DisclosureStates.Of([late], [], [Line(late, [Complaints, Duties])]), Nothing, DisclosureGatePart.NoStatement);
    }

    [Test]
    public void TheSectionsNotGivenOrChanged_AreNamed_AndComeBeforeTheAdviser()
    {
        var v2 = On(Write(V1, Six, Fees), Written);
        var none = DisclosureStates.Of([V1], [], []);
        var changed = DisclosureStates.Of([V1, v2], [], [Line(V1, [Products, Fees, Conflicts])]);

        ShouldFail(none, none, DisclosureGatePart.Sections, FirstStage);
        ShouldFail(changed, changed, DisclosureGatePart.Sections, Limits, Fees);
    }

    [Test]
    public void TheAdviserStatement_IsTheLastPart()
    {
        var line = Line(V1, FirstStage);
        var alex2 = Adviser(21, Alex1, Written, material: true);
        var unwritten = DisclosureStates.Of([V1], [], [line]);
        var notGiven = DisclosureStates.Of([V1], [Alex1], [line]);
        var changed = DisclosureStates.Of([V1], [Alex1, alex2], [Line(V1, FirstStage, Alex1)]);

        ShouldFail(unwritten, unwritten, DisclosureGatePart.NoAdviserStatement);
        ShouldFail(notGiven, notGiven, DisclosureGatePart.AdviserStatement);
        ShouldFail(changed, changed, DisclosureGatePart.AdviserStatement);
    }

    [Test]
    public void CompleteNow_AndNotOnTheDay_IsGivenLater_WhateverWasMissingThen()
    {
        ShouldFail(Nothing, Complete, DisclosureGatePart.GivenLater);
        ShouldFail(DisclosureStates.Of([V1], [], []), Complete, DisclosureGatePart.GivenLater);
    }

    private static void ShouldFail(
        DisclosureState onTheDay, DisclosureState now, DisclosureGatePart part, params DisclosureSection[] sections)
    {
        var failure = DisclosureGate.Check(new DisclosureSettings(true), onTheDay, now);

        (failure?.Part).ShouldBe(part);
        failure!.Sections.ShouldBe(sections);
    }
}
