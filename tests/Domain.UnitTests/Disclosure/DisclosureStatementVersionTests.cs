using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.Enums.DisclosureSection;
using static MyWealthV2.Domain.UnitTests.Disclosure.DisclosureStatements;

namespace MyWealthV2.Domain.UnitTests.Disclosure;

/// <summary>Advice-disclosure R5 to R9: the versions of a disclosure statement, and in which version a section last changed
/// materially.</summary>
public class DisclosureStatementVersionTests
{
    [Test]
    public void TheSevenSections_AreInTheirOrder_AndTheLastTwoAreGivenWithTheAdvice()
    {
        DisclosureSections.All.ShouldBe([Products, Limits, Reliability, Fees, Conflicts, Complaints, Duties]);
        DisclosureSections.All.Where(section => DisclosureSections.StageOf(section) == DisclosureStage.Advice)
            .ShouldBe([Complaints, Duties]);
    }

    [Test]
    public void AFirstVersion_HasNumber1_AndEachTextIsChangedInIt_TrimmedAndInOrder()
    {
        var content = new DisclosureStatementContent(
            [Text(Fees, "  We charge no fee.  "), Text(Reliability, "   "), Text(Products, "Our own portfolios."), Text(Limits, null)],
            [], "  The first.  ");

        content.Refusals().ShouldBeEmpty();
        var version = DisclosureStatementVersion.Write(TenantId, content, null);

        (version.TenantId, version.Number, version.ChangeNote).ShouldBe((TenantId, 1, "The first."));
        version.SectionsInOrder().Select(row => (row.TenantId, row.Section, row.Text, row.ChangedIn)).ShouldBe(
            [(TenantId, Products, "Our own portfolios.", 1), (TenantId, Fees, "We charge no fee.", 1)]);
        version.SectionOf(Reliability).ShouldBeNull();
        version.MaterialChanges().ShouldBe([Products, Fees]);
    }

    [Test]
    public void AVersionWithNoText_IsTaken_AndIsNumbered()
    {
        var first = Write(null, []);
        var second = DisclosureStatementVersion.Write(TenantId, new DisclosureStatementContent([], [], "  "), first);

        (first.Number, second.Number, second.ChangeNote).ShouldBe((1, 2, null));
        second.Sections.ShouldBeEmpty();
        second.MaterialChanges().ShouldBeEmpty();
    }

    [Test]
    public void ANewTextThatIsNotNamed_KeepsTheVersionThatChangedItBefore()
    {
        var second = DisclosureStatementVersion.Write(TenantId, Of(Six, text: "Another text."), Write(null, Six));

        second.ChangedIn().ShouldBe(Six.Select(section => (section, 1)));
        second.SectionOf(Limits)!.Text.ShouldBe("Another text.");
        second.MaterialChanges().ShouldBeEmpty();
    }

    [Test]
    public void ANamedSectionWithTheSameText_IsChangedInTheNewVersion_AndStaysSo()
    {
        var second = Write(Write(null, Six), Six, Fees);
        var third = Write(second, Six);

        second.MaterialChanges().ShouldBe([Fees]);
        third.Number.ShouldBe(3);
        third.ChangedIn().ShouldBe([(Products, 1), (Limits, 1), (Fees, 2), (Conflicts, 1), (Complaints, 1), (Duties, 1)]);
        third.MaterialChanges().ShouldBeEmpty();
    }

    [Test]
    public void ASectionThatLosesItsText_AndGetsOneAgain_IsChangedThen()
    {
        var second = Write(Write(null, [Products, Limits]), [Products]);
        var third = Write(second, [Products, Limits]);

        second.ChangedIn().ShouldBe([(Products, 1)]);
        third.ChangedIn().ShouldBe([(Products, 1), (Limits, 3)]);
    }

    [Test]
    public void TheLongestTexts_AreTaken_AndOneCharacterMoreIsRefused()
    {
        Refused(new DisclosureStatementContent([Text(Fees, $" {new string('a', 4000)} ")], [], new string('a', 1000))).ShouldBeEmpty();
        Refused(new DisclosureStatementContent([Text(Fees, new string('a', 4001))], [], null)).ShouldBe(["Sections"]);
        Refused(new DisclosureStatementContent([], [], new string('a', 1001))).ShouldBe(["ChangeNote"]);
    }

    [Test]
    public void ASectionTwice_AnUnknownOne_AndNoList_AreRefused()
    {
        Refused(new DisclosureStatementContent([Text(Fees), Text(Limits), Text(Fees, null)], [], null)).ShouldBe(["Sections"]);
        Refused(new DisclosureStatementContent([new DisclosureSectionEntry(null, "A text.")], [], null)).ShouldBe(["Sections"]);
        Refused(new DisclosureStatementContent(null, [], null)).ShouldBe(["Sections"]);
    }

    [Test]
    public void AMaterialChange_MustNameASectionWithAText_Once()
    {
        Refused(Of([Fees], [Fees])).ShouldBeEmpty();
        Refused(Of([Fees], [Limits])).ShouldBe(["MaterialChanges"]);
        Refused(new DisclosureStatementContent([Text(Fees, " ")], [Fees], null)).ShouldBe(["MaterialChanges"]);
        Refused(Of([Fees], [Fees, Fees])).ShouldBe(["MaterialChanges"]);
        Refused(new DisclosureStatementContent([Text(Fees)], [null], null)).ShouldBe(["MaterialChanges"]);
        Refused(new DisclosureStatementContent([Text(Fees)], null, null)).ShouldBe(["MaterialChanges"]);
    }

    [Test]
    public void ContentThatIsRefused_IsNeverAVersion()
    {
        Should.Throw<DomainException>(() => DisclosureStatementVersion.Write(TenantId, Of([Fees], [Limits]), null))
            .Message.ShouldBe(DisclosureStatementContent.MaterialChangesMessage);
    }

    [Test]
    public void TheVersionBefore_IsOfTheSameTenant()
    {
        var other = DisclosureStatementVersion.Write(8, Of(Six), null);

        Should.Throw<DomainException>(() => Write(other, Six));
    }

    /// <summary>The keys of the refusals.</summary>
    private static string[] Refused(DisclosureStatementContent content) =>
        content.Refusals().Select(refusal => refusal.Field).ToArray();
}
