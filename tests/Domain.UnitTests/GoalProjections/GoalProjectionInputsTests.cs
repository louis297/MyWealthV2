using MyWealthV2.Domain.GoalProjections;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.GoalProjections;

/// <summary>Goal-projections R12 to R18: what of the seven inputs cannot be taken, each with its key and its message.</summary>
public class GoalProjectionInputsTests
{
    private static readonly Guid Account = Guid.NewGuid();

    [Test]
    public void TheInputsOfTheExample_AreTaken() => Refusals().ShouldBeEmpty();

    /// <summary>R18: one of the three is enough.</summary>
    [Test]
    public void AnAccount_OtherMoney_OrMoneyAdded_IsEnough()
    {
        Refusals(accounts: [Account], other: null, added: null).ShouldBeEmpty();
        Refusals(accounts: [], other: 0.0001m, added: null).ShouldBeEmpty();
        Refusals(accounts: [], other: null, added: 0.0001m).ShouldBeEmpty();
        Refusals(accounts: [], other: 0m, added: 1m).ShouldBeEmpty();
    }

    [Test]
    public void NothingToCount_IsRefused()
    {
        var nothing = new[] { ("Projection", GoalProjectionInputs.NothingMessage) };

        Refusals(accounts: [], other: null, added: null).ShouldBe(nothing);
        Refusals(accounts: [], other: 0m, added: 0m).ShouldBe(nothing);
        Refusals(accounts: [], other: 0m, added: null).ShouldBe(nothing);
    }

    [Test]
    public void WhatIsRequired_IsRefusedWhenItIsNotThere()
    {
        Refusals(withGoal: false).ShouldBe([("GoalId", GoalProjectionInputs.GoalMessage)]);
        Refusals(currency: " ").ShouldBe([("Currency", GoalProjectionInputs.CurrencyMessage)]);
        Refusals(profile: null).ShouldBe([("ReturnProfile", GoalProjectionInputs.ReturnProfileMessage)]);
        Refusals(profile: " ").ShouldBe([("ReturnProfile", GoalProjectionInputs.ReturnProfileMessage)]);
    }

    [Test]
    public void Accounts_AreAtMost20_EachOnce()
    {
        Refusals(accounts: Enumerable.Range(0, 20).Select(_ => Guid.NewGuid()).ToArray()).ShouldBeEmpty();
        Refusals(accounts: Enumerable.Range(0, 21).Select(_ => Guid.NewGuid()).ToArray())
            .ShouldBe([("AccountIds", GoalProjectionInputs.AccountsMessage)]);
        Refusals(accounts: [Account, Guid.NewGuid(), Account]).ShouldBe([("AccountIds", GoalProjectionInputs.AccountsMessage)]);
    }

    /// <summary>R14, R15: 0 or more, below the limit, with at most 4 decimal places.</summary>
    [TestCase("0", true)]
    [TestCase("0.0001", true)]
    [TestCase("999999999999.9999", true)]
    [TestCase("1000000000000", false)]
    [TestCase("0.00001", false)]
    [TestCase("-0.01", false)]
    public void TheTwoAmounts_HaveTheSameLimits(string sent, bool taken)
    {
        var amount = decimal.Parse(sent, System.Globalization.CultureInfo.InvariantCulture);

        Refusals(accounts: [Account], other: amount)
            .ShouldBe(taken ? [] : [("OtherAmount", GoalProjectionInputs.OtherAmountMessage)]);
        Refusals(accounts: [Account], added: amount)
            .ShouldBe(taken ? [] : [("ContributionPerYear", GoalProjectionInputs.ContributionMessage)]);
    }

    /// <summary>An amount that is refused already is not refused again as nothing to count.</summary>
    [Test]
    public void AnAmountBelow0_IsRefusedOnce() =>
        Refusals(accounts: [], other: -1m, added: null).ShouldBe([("OtherAmount", GoalProjectionInputs.OtherAmountMessage)]);

    [TestCase(null, true)]
    [TestCase(1, true)]
    [TestCase(60, true)]
    [TestCase(0, false)]
    [TestCase(61, false)]
    [TestCase(-1, false)]
    public void TheYearsOfSpending_AreFrom1To60(int? years, bool taken) =>
        Refusals(spending: years).ShouldBe(taken ? [] : [("SpendingYears", GoalProjectionInputs.SpendingYearsMessage)]);

    private static (string, string)[] Refusals(
        bool withGoal = true,
        string? currency = "NZD",
        Guid[]? accounts = null,
        decimal? other = 50_000m,
        decimal? added = 6_000m,
        string? profile = "Growth",
        int? spending = 25) =>
        new GoalProjectionInputs(withGoal ? Guid.NewGuid() : null, currency, accounts ?? [], other, added, profile, spending)
            .Refusals()
            .Select(refusal => (refusal.Field, refusal.Message))
            .ToArray();
}
