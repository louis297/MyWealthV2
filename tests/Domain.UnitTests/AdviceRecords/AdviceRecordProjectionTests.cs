using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.GoalProjections;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.AdviceRecords.AdviceContents;

namespace MyWealthV2.Domain.UnitTests.AdviceRecords;

/// <summary>Goal-projections R27, R28: the projections of an advice record: what cannot be stored, and that a write keeps the
/// inputs and nothing else.</summary>
public class AdviceRecordProjectionTests
{
    [Test]
    public void AWrite_KeepsTheInputs_InTheOrderSent()
    {
        var record = Open(Projecting(
            Projection(OtherGoal, accounts: [OtherAccount, AnAccount], other: null, added: null, spending: null),
            Projection(Goal, currency: "NZD", profile: " growth ")));

        var rows = record.ProjectionsInOrder();
        rows.Select(row => (row.TenantId, row.Position, row.GoalId, row.Currency, row.OtherAmount, row.ContributionPerYear, row.ReturnProfile, row.SpendingYears))
            .ShouldBe(
            [
                (TenantId, 0, OtherGoalId, "NZD", null, null, "Growth", null),
                (TenantId, 1, GoalId, "NZD", 50_000m, 6_000m, "Growth", 25)
            ]);
        rows[0].Accounts.Select(account => (account.TenantId, account.AccountId))
            .ShouldBe([(TenantId, OtherAccountId), (TenantId, AccountId)], ignoreOrder: true);
        rows[0].Accounts.ShouldAllBe(account => account.AdviceRecord == record);
        rows[1].Accounts.ShouldBeEmpty();
    }

    [Test]
    public void AWrite_ReplacesThem_AndClearsWhatItLeavesOut()
    {
        var record = Open(Projecting(Projection(Goal), Projection(OtherGoal)));

        record.Write(Projecting(Projection(OtherGoal, other: 1m)), References, AdviserId, At);
        record.Projections.Select(row => (row.Position, row.GoalId, row.OtherAmount)).ShouldBe([(0, OtherGoalId, 1m)]);

        record.Write(new AdviceRecordContent(Title), References, AdviserId, At);
        record.Projections.ShouldBeEmpty();
    }

    [Test]
    public void AProjectionAlone_IsNotContent() =>
        Open(Projecting(Projection(Goal))).Needs(Basis()).Select(need => need.Gap).ShouldContain(AdviceGap.Content);

    [Test]
    public void AGoalAndAnAccount_AreOfOneProjection()
    {
        Refusals(Projection(Goal), Projection(Goal)).ShouldBe([AdviceRecordContent.ProjectionGoalTwiceMessage]);
        Refusals(Projection(Goal, accounts: [AnAccount]), Projection(OtherGoal, accounts: [OtherAccount, AnAccount]))
            .ShouldBe([AdviceRecordContent.ProjectionAccountTwiceMessage]);
        Refusals(Projection(Goal, accounts: [AnAccount]), Projection(OtherGoal, accounts: [OtherAccount])).ShouldBeEmpty();
    }

    [Test]
    public void ARecordHolds20ProjectionsAtMost()
    {
        Refusals(Enumerable.Range(0, 20).Select(_ => Projection(Guid.NewGuid())).ToArray()).ShouldBeEmpty();
        Refusals(Enumerable.Range(0, 21).Select(_ => Projection(Guid.NewGuid())).ToArray())
            .ShouldBe([AdviceRecordContent.ProjectionsLimitMessage]);
    }

    /// <summary>R28: every refusal of the inputs is at one key, each message once.</summary>
    [Test]
    public void WhatTheInputsRefuse_IsRefusedAtProjections()
    {
        Refusals(Projection(null, spending: 0), Projection(null, currency: null)).ShouldBe(
            [GoalProjectionInputs.GoalMessage, GoalProjectionInputs.SpendingYearsMessage, GoalProjectionInputs.CurrencyMessage]);
        Refusals(Projection(Goal, other: null, added: null)).ShouldBe([GoalProjectionInputs.NothingMessage]);
        Should.Throw<DomainException>(() => Open(Projecting(Projection(Goal, other: -1m))))
            .Message.ShouldBe(GoalProjectionInputs.OtherAmountMessage);
    }

    private static string[] Refusals(params GoalProjectionInputs[] projections)
    {
        var refusals = Projecting(projections).Refusals();
        refusals.ShouldAllBe(refusal => refusal.Field == "Projections");
        return refusals.Select(refusal => refusal.Message).ToArray();
    }
}
