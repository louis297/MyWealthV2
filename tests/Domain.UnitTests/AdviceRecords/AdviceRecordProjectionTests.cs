using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.GoalProjections;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.AdviceRecords.AdviceContents;

namespace MyWealthV2.Domain.UnitTests.AdviceRecords;

/// <summary>Goal-projections R27, R28, R30, R31: the projections of an advice record: what cannot be stored, that a write keeps
/// the inputs and nothing else, and that a give keeps the figures.</summary>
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

    [Test]
    public void AGive_KeepsTheFigures_WithWhatTheyWereWorkedOutFrom()
    {
        var record = Open(ToGive(
            Projection(Goal, accounts: [AnAccount], other: 1_000m), Projection(OtherGoal, added: null, spending: null)));
        record.Projections.ShouldAllBe(row => row.AsOf == null && row.Projected == null && row.AssumptionsVersion == null);
        var assumptions = ProjectionAssumptionsVersion.Starting(TenantId);

        Give(record, WorkedOut(record, assumptions, new ProjectedGoal(400_000m, "NZD", Later), new ProjectedAccount(true, 49_000m, false)));

        var (first, second) = (record.ProjectionsInOrder()[0], record.ProjectionsInOrder()[1]);
        (first.AsOf, first.Years, first.StartingAmount, first.StartingComplete, first.Projected, first.Comparison, first.Difference, first.Weekly)
            .ShouldBe((Day, 25, 50_000m, false, 326_000m, ProjectionComparison.Short, -74_000m, 270m));
        first.AssumptionsVersion.ShouldBeSameAs(assumptions);
        (first.ReturnPercent, first.InflationPercent, first.ContributionGrowthPercent, first.SpendingReturnPercent)
            .ShouldBe((4.5m, 2m, 3.5m, 2.5m));
        first.Accounts.Select(account => (account.AccountId, account.Value, account.Complete)).ShouldBe([(AccountId, 49_000m, false)]);
        (second.StartingComplete, second.Projected, second.Weekly).ShouldBe((true, 92_000m, null));
    }

    [Test]
    public void AProjectionThatCannotBeWorkedOut_StopsTheGive_AndIsRefusedOnce()
    {
        var record = Open(ToGive(Projection(Goal), Projection(OtherGoal)));
        var basis = WorkedOut(record, ProjectionAssumptionsVersion.Starting(TenantId), new ProjectedGoal(null, null, null), null);

        record.GiveRefusals(basis, Day).ShouldBe([new AdviceRefusal("Projections", AdviceNeed.ProjectionMessage)]);
        Should.Throw<DomainException>(() => Give(record, basis)).Message.ShouldBe(AdviceNeed.ProjectionMessage);

        record.Status.ShouldBe(AdviceRecordStatus.InPreparation);
        record.Projections.ShouldAllBe(row => row.AsOf == null);
        record.Needs(basis).ShouldBeEmpty("R30: the gap is on the projection, not on the record");
    }

    private static readonly DateOnly Later = Day.AddYears(25);

    private static void Give(AdviceRecord record, AdviceBasis basis) =>
        record.Give(basis, Day, AdviceChannel.Email, new AdvicePerson(8, "Tess"), new AdvicePerson(AdviserId, "Alex"), At);

    private static AdviceRecordContent ToGive(params GoalProjectionInputs[] projections) => new(
        Title, new AdviceScope("An investment plan.", null, Day), otherAdvice: "Keep some cash.", projections: projections);

    /// <summary>What the give is handed: each projection as the domain works it out, each account at
    /// <paramref name="account"/>.</summary>
    private static AdviceBasis WorkedOut(
        AdviceRecord record, ProjectionAssumptionsVersion assumptions, ProjectedGoal goal, ProjectedAccount? account) => new()
    {
        NetWorthJson = "{net}",
        Projections = record.Projections.ToDictionary(row => row.GoalId, row =>
        {
            var accounts = row.Accounts.ToDictionary(counted => counted.AccountId, _ => account!);
            return new AdviceProjectionBasis(GoalProjection.WorkOut(row, goal, accounts.Values.ToList(), assumptions, Day), accounts);
        })
    };

    private static string[] Refusals(params GoalProjectionInputs[] projections)
    {
        var refusals = Projecting(projections).Refusals();
        refusals.ShouldAllBe(refusal => refusal.Field == "Projections");
        return refusals.Select(refusal => refusal.Message).ToArray();
    }
}
