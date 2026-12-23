using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.Disclosure.DisclosureStatements;

namespace MyWealthV2.Domain.UnitTests.Disclosure;

/// <summary>Advice-disclosure R13, R14: the versions of what a firm states about one Adviser.</summary>
public class AdviserStatementVersionTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 21, 3, 10, 0, TimeSpan.Zero);

    private static readonly AdvicePerson Tess = new(3, "Tess Admin");

    [Test]
    public void AFirstVersion_KeepsWhatWasSent_AndWhoWroteIt()
    {
        var first = AdviserStatementVersion.Write(Adviser(), new AdviserStatementContent(true, "  A censure on 1 March 2026. ", false), null, Tess, At);

        (first.TenantId, first.AdviserId, first.Number).ShouldBe((TenantId, 21, 1));
        (first.FinancialAdviser, first.Reliability).ShouldBe((true, "A censure on 1 March 2026."));
        (first.WrittenByUserId, first.WrittenByName, first.WrittenAt).ShouldBe((3, "Tess Admin", At));
    }

    [Test]
    public void ChangedIn_IsTheOwnNumberOfVersion1_AndOfAMaterialOne_AndOtherwiseThatOfTheVersionBefore()
    {
        var first = Write(null, material: false);
        var second = Write(first, material: false);
        var third = Write(second, material: true);
        var fourth = Write(third, material: false);

        new[] { first, second, third, fourth }.Select(version => (version.Number, version.ChangedIn, version.Material))
            .ShouldBe([(1, 1, true), (2, 1, false), (3, 3, true), (4, 3, false)]);
    }

    [Test]
    public void AnEmptyReliability_IsNone()
    {
        AdviserStatementVersion.Write(Adviser(), new AdviserStatementContent(false, "  ", true), null, Tess, At)
            .ShouldSatisfyAllConditions(
                version => version.Number.ShouldBe(1),
                version => version.FinancialAdviser.ShouldBeFalse(),
                version => version.Reliability.ShouldBeNull());
    }

    [Test]
    public void EachPartThatCannotBeStored_IsRefusedAtItsKey()
    {
        Refused(new AdviserStatementContent(true, $" {new string('a', 2000)} ", false)).ShouldBeEmpty();
        Refused(new AdviserStatementContent(null, null, true)).ShouldBe(["FinancialAdviser"]);
        Refused(new AdviserStatementContent(true, new string('a', 2001), true)).ShouldBe(["Reliability"]);
        Refused(new AdviserStatementContent(true, null, null)).ShouldBe(["Material"]);
    }

    [Test]
    public void OnlyAnAdviserHasOne_AndTheVersionBeforeIsOfTheSamePerson()
    {
        var content = new AdviserStatementContent(true, null, true);

        Should.Throw<DomainException>(() => AdviserStatementVersion.Write(Person(UserRole.TenantAdmin, 22), content, null, Tess, At));
        Should.Throw<DomainException>(() => AdviserStatementVersion.Write(Adviser(23), content, Write(null, true), Tess, At));
        Should.Throw<DomainException>(
            () => AdviserStatementVersion.Write(Adviser(), new AdviserStatementContent(null, null, true), null, Tess, At));
    }

    private static AdviserStatementVersion Write(AdviserStatementVersion? previous, bool material) =>
        AdviserStatementVersion.Write(Adviser(), new AdviserStatementContent(true, null, material), previous, Tess, At);

    private static User Adviser(int id = 21) => Person(UserRole.Adviser, id);

    private static string[] Refused(AdviserStatementContent content) =>
        content.Refusals().Select(refusal => refusal.Field).ToArray();
}
