using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Events;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.PricingErrorFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund pricing errors R9 to R14, R17 to R29, R33 and R36 (docs/features/fund-pricing-errors.md): the record with its
/// working, its two people, its follow-up, and what applying it leaves, with the figures of §1.1.</summary>
public class PricingErrorTests
{
    [Test]
    public void ADraft_HasTheWordsOfThePerson_AndTheTwoDays()
    {
        var error = Draft(terms: Terms with { Cause = "  A late consolidation.  ", NoticeText = "  A holding was counted too high.  " });

        (error.TenantId, error.ManagedFundId, error.Status, error.Currency)
            .ShouldBe((DealingFixtures.TenantId, DealingFixtures.FundId, PricingErrorStatus.Draft, "NZD"));
        (error.Cause, error.NoticeText, error.FoundOn).ShouldBe(("A late consolidation.", "A holding was counted too high.", Today));
        (error.EnteredByUserId, error.EnteredAt).ShouldBe((Alex, Now));
        (error.FirstDay, error.LastDay, error.ReachesThreshold).ShouldBe((Tuesday, Wednesday, true));
        (error.MinimumCompensationAmount, error.UnitDecimals).ShouldBe((5.00m, 4));
        (error.ProposedOutcome, error.ApprovedByUserId, error.AppliedDay, error.CorrectedOn).ShouldBe((null, null, null, null));
        error.FirmPaymentStatus.ShouldBe(FirmPaymentStatus.None);
        error.FirmPaymentReference.ShouldBe("PE-" + error.PublicId.ToString("N")[..12].ToUpperInvariant());
        error.DomainEvents.ShouldBeEmpty();
    }

    [Test]
    public void TheDays_KeepThePublishedPrice_BesideTheCorrectOne()
    {
        var error = Draft();

        error.Days.Select(day => (day.Date, day.UnitPriceId, day.PublishedPrice, day.PricedNetAssetValue, day.UnitsOnIssue, day.CorrectNetAssetValue, day.CorrectPrice))
            .ShouldBe([
                (Tuesday, 71, 1.1059m, 1_107_560.00m, 1_001_508.1781m, 1_102_160.00m, 1.1005m),
                (Wednesday, 72, 1.1078m, 1_126_950.00m, 1_017_305.7184m, 1_121_550.00m, 1.1025m)
            ]);
        error.Days.Select(day => (day.ErrorPercent, day.ThresholdPercent, day.ReachesThreshold, day.Overstatement, day.ManagementFeeExcess, day.Live))
            .ShouldBe([(0.49m, 0.30m, true, 5_400.00m, 0.14794521m, true), (0.48m, 0.30m, true, 5_400.00m, 0.14794521m, true)]);
        error.Days.Select(day => (day.Basis, day.PriceDecimals)).Distinct().ShouldBe([(UnitPriceBasis.NetAssetValue, 4)]);
    }

    [Test]
    public void TheDeals_AreWorkedOutAgain_AndBelongToTheLineOfTheirAccount()
    {
        var error = Draft();

        error.Deals.Select(deal => (deal.DealingInstructionId, deal.Day.Date, deal.CompensationLine.AccountId, deal.HeldBefore, deal.Units, deal.Amount))
            .ShouldBe([
                (201, Tuesday, Sam, 0m, 18_084.8177m, 20_000.00m),
                (202, Tuesday, Taylor, 0m, 2_712.7226m, 3_000.00m),
                (203, Tuesday, Jordan, 60_000m, 5_000m, 5_529.50m),
                (204, Wednesday, Riley, 0m, 451.3450m, 500.00m),
                (205, Wednesday, Casey, 40_000m, 40_000m, 44_312.00m)
            ]);
        error.Deals.Select(deal => (deal.CorrectUnits, deal.CorrectAmount, deal.UnitsShort, deal.CashShort, deal.Loss))
            .ShouldBe([
                (18_173.5574m, 20_000.00m, 88.7397m, 0m, 97.66m),
                (2_726.0336m, 3_000.00m, 13.3110m, 0m, 14.65m),
                (5_000m, 5_502.50m, 0m, -27.00m, -27.00m),
                (453.5147m, 500.00m, 2.1697m, 0m, 2.39m),
                (40_000m, 44_100.00m, 0m, -212.00m, -212.00m)
            ]);
    }

    [Test]
    public void TheLinesAndTheAmounts_AreTheOnesOfTheExample()
    {
        var error = Draft();

        error.Lines.Select(line => (line.AccountId, line.Position, line.Loss, line.Units, line.Amount, line.BelowMinimum, line.IsOwed)).ShouldBe([
            (Sam, CompensationPosition.Disadvantaged, 97.66m, 88.7397m, 97.66m, false, true),
            (Taylor, CompensationPosition.Disadvantaged, 14.65m, 13.3110m, 14.65m, false, true),
            (Jordan, CompensationPosition.Advantaged, -27.00m, null, null, false, false),
            (Riley, CompensationPosition.Disadvantaged, 2.39m, 2.1697m, 2.39m, true, false),
            (Casey, CompensationPosition.Advantaged, -212.00m, null, null, false, false)
        ]);
        error.Lines.Select(line => line.PublicId).Distinct().Count().ShouldBe(5);
        error.Lines.ShouldAllBe(line => line.Remedy == null && line.PricingError == error);
        (error.FundLoss, error.ManagementFeeExcess, error.FirmPaymentAmount).ShouldBe((239.00m, 0.29589042m, 239.30m));
    }

    [Test]
    public void TheDealsOfAnAccountOnSeveralDays_MakeOneLine()
    {
        var fund = Fund();
        var wednesday = WednesdayOf(fund);
        var error = Draft(fund, working: new PricingErrorWorking(
            [
                wednesday with { Deals = [Redemption(fund, Sam, 206, Wednesday, RedemptionForm.Units, 5_000m, 18_084.8177m, 1.1078m)] },
                TuesdayOf(fund) with { Deals = [Application(fund, Sam, 201, Tuesday, 20_000.00m, 1.1059m)] }
            ],
            5.00m, 4, 2));

        // 97.66 too little on Tuesday, 26.50 too much on Wednesday.
        error.Lines.Single().ShouldSatisfyAllConditions(
            line => line.Loss.ShouldBe(71.16m),
            line => line.Units.ShouldBe(64.7034m),
            line => line.Position.ShouldBe(CompensationPosition.Disadvantaged));
        error.Days.Select(day => day.Date).ShouldBe([Tuesday, Wednesday]);
        error.FundLoss.ShouldBe(0m);
        error.FirmPaymentAmount.ShouldBe(0.30m);
    }

    [Test]
    public void ADayWithNoDeal_LeavesNoLine()
    {
        var fund = Fund();
        var error = Draft(fund, working: new PricingErrorWorking([TuesdayOf(fund) with { Deals = [], Fees = [] }], 0m, 4, 2));

        error.Lines.ShouldBeEmpty();
        error.FirmPaymentAmount.ShouldBe(0m);
    }

    [Test]
    public void AStatedValue_IsWhatThePriceWasWorkedOutFrom()
    {
        var fund = Fund();
        var price = PriceOf(fund, Tuesday, 1_107_560.00m, 1_001_508.1781m, 71, held: true);
        price.StateValue(1_110_000.00m, 2, "The value of our custodian.", Alex, Now);
        price.ApproveStatedValue(Blair, Now);
        var error = Draft(fund, working: new PricingErrorWorking([TuesdayOf(fund) with { Price = price, Deals = [] }], 0m, 4, 2));

        var day = error.Days.Single();
        (day.Basis, day.PublishedPrice, day.PricedNetAssetValue, day.Overstatement)
            .ShouldBe((UnitPriceBasis.StatedValue, 1.1083m, 1_110_000.00m, 7_840.00m));
    }

    [TestCase("")]
    [TestCase("   ")]
    public void ACauseOfNothing_IsRefused(string cause) =>
        Should.Throw<PricingErrorFieldException>(() => Draft(terms: Terms with { Cause = cause })).Field.ShouldBe("Cause");

    [Test]
    public void TheWordsOfAnError_HaveTheirLengths()
    {
        var error = Draft(terms: Terms with { Cause = new string('c', 2_000), NoticeText = new string('n', 1_000) });
        (error.Cause.Length, error.NoticeText!.Length).ShouldBe((2_000, 1_000));

        Should.Throw<PricingErrorFieldException>(() => Draft(terms: Terms with { Cause = new string('c', 2_001) })).Field.ShouldBe("Cause");
        Should.Throw<PricingErrorFieldException>(() => Draft(terms: Terms with { NoticeText = new string('n', 1_001) }))
            .Field.ShouldBe("NoticeText");
        Draft(terms: Terms with { NoticeText = "  " }).NoticeText.ShouldBeNull();
    }

    [TestCase("2027-06-07", false)]
    [TestCase("2027-06-08", true)]
    [TestCase("2027-06-21", true)]
    [TestCase("2027-06-22", false)]
    public void AnErrorIsFound_FromItsFirstDay_ToToday(string foundOn, bool allowed)
    {
        var terms = Terms with { FoundOn = DateOnly.Parse(foundOn) };

        if (allowed)
        {
            Draft(terms: terms).FoundOn.ShouldBe(terms.FoundOn);
            return;
        }

        var refusal = Should.Throw<PricingErrorFieldException>(() => Draft(terms: terms));
        (refusal.Field, refusal.Message).ShouldBe(("FoundOn", PricingError.FoundOnMessage));
    }

    [Test]
    public void ADay_HasAPublishedPriceOfTheFund_IsDealt_AndIsNamedOnce()
    {
        var fund = Fund();
        var tuesday = TuesdayOf(fund) with { Deals = [] };
        PricingErrorWorking Of(params WorkedDay[] days) => new(days, 0m, 4, 2);

        Should.Throw<DomainException>(() => Draft(fund, working: Of()));
        Should.Throw<DomainException>(() => Draft(fund, working: Of(tuesday, tuesday)));
        Should.Throw<DomainException>(() => Draft(fund, working: Of(tuesday with { Price = PriceOf(fund, Tuesday, 1_107_560m, 1_001_508.1781m, 71, held: true) })));
        Should.Throw<DomainException>(() => Draft(fund, working: Of(tuesday with { Price = PriceOf(fund, Tuesday, 0m, 0m, 71) })));
        Should.Throw<DomainException>(() => Draft(fund, working: Of(tuesday with { Price = PriceOf(fund, new DateOnly(2027, 6, 18), 1_107_560m, 1_001_508.1781m, 71) })));
        Should.Throw<DomainException>(() => Draft(fund, working: Of(
            tuesday with { Price = PriceOf(DealingFixtures.Fund(id: 4), Tuesday, 1_107_560m, 1_001_508.1781m, 71) })));
    }

    [Test]
    public void ADeal_IsAnInstructionDealtAtThePriceOfItsDay()
    {
        var fund = Fund();
        var tuesday = TuesdayOf(fund);

        Should.Throw<DomainException>(() => Draft(fund, working: new PricingErrorWorking(
            [tuesday with { Deals = WednesdayOf(fund).Deals }], 0m, 4, 2)));
    }

    [TestCase(0, "CorrectNetAssetValue must be above 0, with at most 2 decimal places.")]
    [TestCase(-1, "CorrectNetAssetValue must be above 0, with at most 2 decimal places.")]
    [TestCase(1_102_160.001, "CorrectNetAssetValue must be above 0, with at most 2 decimal places.")]
    [TestCase(1_107_560, "The correct price of 2027-06-08 is the published price, 1.1059.")]
    [TestCase(1_107_600, "The correct price of 2027-06-08 is the published price, 1.1059.")]
    [TestCase(1, "This value gives 2027-06-08 no price above 0.")]
    [TestCase(1_000_000_000_000_000.0, "The figures of 2027-06-08 at this value are too large to store. Check the value.")]
    public void ANetAssetValueThatCannotBeTheOneOfTheDay_IsRefused(decimal value, string message)
    {
        var fund = Fund();
        var tuesday = TuesdayOf(fund, value);

        tuesday.Refusal(2).ShouldBe(message);
        Should.Throw<DomainException>(() => Draft(fund, working: new PricingErrorWorking([tuesday], 0m, 4, 2))).Message.ShouldBe(message);
    }

    [Test]
    public void ANetAssetValueWhoseFiguresDoNotFit_IsRefused()
    {
        var fund = Fund();
        var price = PriceOf(fund, Tuesday, 99_000_000_000_000m, 1_001_508.1781m, 71);
        var tuesday = TuesdayOf(fund) with { Price = price, Deals = [], Fees = [] };

        // A price of 98,850,915 against 0.0001 is a difference of 98,850,915,000,000%.
        (tuesday with { CorrectNetAssetValue = 100.20m }).Refusal(2).ShouldBe(
            "The figures of 2027-06-08 at this value are too large to store. Check the value.");
        TuesdayOf(fund).Refusal(2).ShouldBeNull();

        // 20,000,000,000.00 at a price of 0.0001 is 200,000,000,000,000 units.
        var large = TuesdayOf(fund, 100.20m) with { Deals = [Application(fund, Sam, 201, Tuesday, 20_000_000_000.00m, 1.1059m)] };
        large.Refusal(2).ShouldBe("The figures of 2027-06-08 at this value are too large to store. Check the value.");
    }

    [Test]
    public void AChange_WorksItOutAgain_AndItsCallerIsThePersonWhoEnteredIt()
    {
        var fund = Fund();
        var error = Draft(fund);
        var (publicId, reference) = (error.PublicId, error.FirmPaymentReference);

        error.Change(
            fund, new PricingErrorTerms("Another cause.", Wednesday), new PricingErrorWorking([WednesdayOf(fund)], 1.00m, 4, 2),
            Blair, Today, Now.AddHours(1));

        (error.PublicId, error.FirmPaymentReference).ShouldBe((publicId, reference));
        (error.Cause, error.NoticeText, error.FoundOn).ShouldBe(("Another cause.", null, Wednesday));
        (error.EnteredByUserId, error.EnteredAt).ShouldBe((Blair, Now.AddHours(1)));
        (error.FirstDay, error.LastDay).ShouldBe((Wednesday, Wednesday));
        error.Days.Single().Date.ShouldBe(Wednesday);
        error.Lines.Select(line => (line.AccountId, line.BelowMinimum)).ShouldBe([(Riley, false), (Casey, false)]);
        error.Deals.Count.ShouldBe(2);
        (error.FundLoss, error.ManagementFeeExcess, error.FirmPaymentAmount).ShouldBe((212.00m, 0.14794521m, 212.15m));
    }

    [Test]
    public void OnlyADraft_IsChanged()
    {
        var fund = Fund();
        foreach (var error in new[] { Proposed(), Approved(), AppliedError(), Approved(PricingErrorOutcome.NotMaterial) })
        {
            Should.Throw<PricingErrorStatusException>(() => error.Change(fund, Terms, Working(fund), Alex, Today, Now))
                .Message.ShouldBe($"This pricing error is {error.Status} and cannot be changed.");
            Should.Throw<PricingErrorStatusException>(() => error.Propose(PricingErrorOutcome.Material, "Again.", Alex, Now))
                .Message.ShouldBe($"This pricing error is {error.Status} and cannot be proposed.");
        }
    }

    [Test]
    public void AChange_CannotMoveTheFirstDayPastTheDayTheCauseWasPutRight()
    {
        var fund = Fund();
        var error = Draft(fund);
        error.WriteFollowUp(Tuesday, null, Today);

        var refusal = Should.Throw<PricingErrorFieldException>(() => error.Change(
            fund, Terms, new PricingErrorWorking([WednesdayOf(fund)], 5.00m, 4, 2), Alex, Today, Now));
        (refusal.Field, refusal.Message).ShouldBe((
            "Days", "The cause was put right on 2027-06-08, before the first day of the error. Change the follow-up first."));
        error.Change(fund, Terms, Working(fund), Alex, Today, Now);
    }

    [Test]
    public void AProposal_HasItsOutcome_ItsReason_AndItsPerson()
    {
        var error = Draft();
        error.Propose(PricingErrorOutcome.Material, "  Both days are above the threshold.  ", Alex, Now);

        (error.Status, error.ProposedOutcome, error.OutcomeReason, error.ProposedByUserId, error.ProposedAt)
            .ShouldBe((PricingErrorStatus.Proposed, PricingErrorOutcome.Material, "Both days are above the threshold.", Alex, Now));
        (error.ApprovedByUserId, error.ApprovedAt).ShouldBe((null, null));
    }

    [Test]
    public void AProposal_GivesAReason_OfAtMost500Characters()
    {
        Should.Throw<PricingErrorFieldException>(() => Draft().Propose(PricingErrorOutcome.NotMaterial, " ", Alex, Now)).Field.ShouldBe("Reason");
        Should.Throw<PricingErrorFieldException>(() => Draft().Propose(PricingErrorOutcome.NotMaterial, new string('r', 501), Alex, Now))
            .Field.ShouldBe("Reason");
    }

    [Test]
    public void AMaterialError_NeedsTheTextOfItsNotice_AndAnotherDoesNot()
    {
        var error = Draft(terms: Terms with { NoticeText = null });

        var refusal = Should.Throw<PricingErrorFieldException>(() => error.Propose(PricingErrorOutcome.Material, "Above.", Alex, Now));
        (refusal.Field, refusal.Message).ShouldBe(("NoticeText", PricingError.NoticeTextMessage));
        error.Status.ShouldBe(PricingErrorStatus.Draft);

        error.Propose(PricingErrorOutcome.NotMaterial, "Below.", Alex, Now);
        error.Status.ShouldBe(PricingErrorStatus.Proposed);
    }

    [Test]
    public void AWithdrawal_MakesItADraftAgain_AndDropsTheProposal()
    {
        var error = Proposed();
        error.Withdraw();

        (error.Status, error.ProposedOutcome, error.OutcomeReason, error.ProposedByUserId, error.ProposedAt)
            .ShouldBe((PricingErrorStatus.Draft, null, null, null, null));
        foreach (var other in new[] { Draft(), Approved(), Approved(PricingErrorOutcome.NotMaterial) })
        {
            Should.Throw<PricingErrorStatusException>(other.Withdraw).Message.ShouldBe(PricingError.NotProposedMessage);
        }
    }

    [Test]
    public void ThePersonWhoProposed_CannotApprove()
    {
        var error = Proposed();

        Should.Throw<PricingErrorStatusException>(() => error.Approve(Alex, Now)).Message.ShouldBe(PricingError.SecondPersonMessage);
        error.Status.ShouldBe(PricingErrorStatus.Proposed);
        Should.Throw<PricingErrorStatusException>(() => Draft().Approve(Blair, Now)).Message.ShouldBe(PricingError.NotProposedMessage);
        Should.Throw<PricingErrorStatusException>(() => Approved().Approve(Blair, Now)).Message.ShouldBe(PricingError.NotProposedMessage);
    }

    [Test]
    public void AnApprovedMaterialError_WaitsForTheRun_AndPostsNothing()
    {
        var error = Approved();

        (error.Status, error.ApprovedByUserId, error.ApprovedAt).ShouldBe((PricingErrorStatus.Approved, Blair, Now.AddMinutes(90)));
        error.Days.ShouldAllBe(day => day.Live);
        error.FirmPaymentStatus.ShouldBe(FirmPaymentStatus.None);
        error.DomainEvents.ShouldBeEmpty();
    }

    [Test]
    public void AnErrorThatIsNotMaterial_LeavesTheRecord_AndFreesItsDays()
    {
        var error = Approved(PricingErrorOutcome.NotMaterial);

        (error.Status, error.ApprovedByUserId, error.FundLoss, error.FirmPaymentAmount, error.FirmPaymentStatus)
            .ShouldBe((PricingErrorStatus.NotMaterial, Blair, 239.00m, 239.30m, FirmPaymentStatus.None));
        error.Days.ShouldAllBe(day => !day.Live);
        error.DomainEvents.ShouldBeEmpty();
        Should.Throw<DomainException>(() => error.MarkApplied(Today, RunId, Applied));
        Should.Throw<DomainException>(() => LineOf(error, Sam).ApplyUnits(801, 901, Applied));
    }

    [Test]
    public void TheStepsAnErrorTakes_FollowItsStatus()
    {
        Draft().Allowed.ShouldBe([PricingErrorStep.Change, PricingErrorStep.Delete, PricingErrorStep.Propose]);
        Proposed().Allowed.ShouldBe([PricingErrorStep.Withdraw, PricingErrorStep.Approve]);
        Approved().Allowed.ShouldBeEmpty();
        AppliedError().Allowed.ShouldBeEmpty();
        Approved(PricingErrorOutcome.NotMaterial).Allowed.ShouldBeEmpty();
    }

    [Test]
    public void TheFollowUp_IsWrittenInAnyStatus_AndChangesNoFigure()
    {
        foreach (var error in new[] { Draft(), Proposed(), Approved(), AppliedError(), Approved(PricingErrorOutcome.NotMaterial) })
        {
            var status = error.Status;
            error.WriteFollowUp(new DateOnly(2027, 6, 11), "  Every holding is checked each morning.  ", Today);

            (error.CorrectedOn, error.PreventionSteps).ShouldBe((new DateOnly(2027, 6, 11), "Every holding is checked each morning."));
            (error.Status, error.FirmPaymentAmount).ShouldBe((status, 239.30m));
            error.WriteFollowUp(null, null, Today);
            (error.CorrectedOn, error.PreventionSteps).ShouldBe((null, null));
        }
    }

    [Test]
    public void TheFollowUp_HasItsShapes()
    {
        var error = Draft();

        Should.Throw<PricingErrorFieldException>(() => error.WriteFollowUp(Tuesday.AddDays(-1), null, Today)).Field.ShouldBe("CorrectedOn");
        Should.Throw<PricingErrorFieldException>(() => error.WriteFollowUp(Today.AddDays(1), null, Today)).Field.ShouldBe("CorrectedOn");
        Should.Throw<PricingErrorFieldException>(() => error.WriteFollowUp(null, " ", Today)).Field.ShouldBe("PreventionSteps");
        Should.Throw<PricingErrorFieldException>(() => error.WriteFollowUp(null, new string('p', 2_001), Today)).Field.ShouldBe("PreventionSteps");
        error.WriteFollowUp(Today, new string('p', 2_000), Today);
        error.CorrectedOn.ShouldBe(Today);
    }

    [Test]
    public void ALine_GetsOneRemedy_AndOnlyWhenItsErrorIsApproved()
    {
        Should.Throw<DomainException>(() => LineOf(Draft(), Sam).ApplyUnits(801, 901, Applied));
        Should.Throw<DomainException>(() => LineOf(Proposed(), Sam).ApplyUnits(801, 901, Applied));

        var error = Approved();
        var sam = LineOf(error, Sam);
        sam.NeedsRemedy.ShouldBeTrue();
        sam.ApplyUnits(801, 901, Applied);
        (sam.Remedy, sam.TransactionId, sam.UnitRegisterLineId, sam.AppliedAt, sam.NeedsRemedy)
            .ShouldBe((CompensationRemedy.Units, 801, 901L, Applied, false));
        Should.Throw<DomainException>(() => sam.ApplyPayment(803, Applied));

        var taylor = LineOf(error, Taylor);
        taylor.ApplyPayment(802, Applied);
        (taylor.Remedy, taylor.TransactionId, taylor.UnitRegisterLineId, taylor.DealingSettlementId)
            .ShouldBe((CompensationRemedy.Payment, 802, null, null));
    }

    [Test]
    public void ALineThatIsOwedNothing_GetsNoRemedy()
    {
        var error = Approved();
        foreach (var account in new[] { Jordan, Riley, Casey })
        {
            LineOf(error, account).NeedsRemedy.ShouldBeFalse();
            Should.Throw<DomainException>(() => LineOf(error, account).MarkOutsidePlatform(Applied));
        }
    }

    [Test]
    public void ASettlement_IsAttachedOnce_ToMoneyThatWasCredited()
    {
        var error = Approved();
        var taylor = LineOf(error, Taylor);
        Should.Throw<DomainException>(() => taylor.AttachSettlement(91));

        taylor.ApplyPayment(802, Applied);
        taylor.AttachSettlement(91);

        taylor.DealingSettlementId.ShouldBe(91);
        Should.Throw<DomainException>(() => taylor.AttachSettlement(92));
        LineOf(error, Sam).ApplyUnits(801, 901, Applied);
        Should.Throw<DomainException>(() => LineOf(error, Sam).AttachSettlement(91));
    }

    [Test]
    public void AnError_IsApplied_OnceEachOfItsLinesHasItsRemedy()
    {
        var error = Approved();
        LineOf(error, Sam).ApplyUnits(801, 901, Applied);
        Should.Throw<DomainException>(() => error.MarkApplied(Today, RunId, Applied));
        LineOf(error, Taylor).ApplyPayment(802, Applied);

        error.MarkApplied(Today, RunId, Applied);

        (error.Status, error.AppliedDay, error.AppliedAt, error.ValuationRunId, error.FirmPaymentStatus)
            .ShouldBe((PricingErrorStatus.Applied, Today, Applied, RunId, FirmPaymentStatus.AwaitingReceipt));
        var applied = error.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<PricingErrorApplied>();
        (applied.TenantId, applied.PricingErrorId, applied.OccurredAt).ShouldBe((error.TenantId, error.PublicId, Applied));
        Should.Throw<DomainException>(() => error.MarkApplied(Today, RunId, Applied));
    }

    [Test]
    public void AnErrorByWhichTheFundLostNothing_AwaitsNoPayment()
    {
        var fund = Fund();
        var error = Draft(fund, working: new PricingErrorWorking([TuesdayOf(fund) with { Deals = [], Fees = [] }], 0m, 4, 2));
        error.Propose(PricingErrorOutcome.Material, "Above.", Alex, Now);
        error.Approve(Blair, Now);
        error.MarkApplied(Today, RunId, Applied);

        error.FirmPaymentStatus.ShouldBe(FirmPaymentStatus.None);
        error.IsSettled(settlementsCompleted: true).ShouldBeTrue();
        Should.Throw<DomainException>(() => error.ReceiveFirmPayment(Applied, 803));
    }

    [Test]
    public void ThePaymentOfTheFirm_IsReceivedOnce()
    {
        Should.Throw<DomainException>(() => Approved().ReceiveFirmPayment(Applied, 803));

        var error = AppliedError();
        error.ReceiveFirmPayment(Applied.AddDays(1), 803);

        (error.FirmPaymentStatus, error.FirmPaymentReceivedAt, error.FirmPaymentTransactionId)
            .ShouldBe((FirmPaymentStatus.Received, Applied.AddDays(1), 803));
        Should.Throw<DomainException>(() => error.ReceiveFirmPayment(Applied, 804));
    }

    [Test]
    public void APaymentOutsideThePlatform_IsRecordedOnce_WithItsPerson()
    {
        var taylor = LineOf(AppliedError(outsidePlatform: true), Taylor);
        (taylor.Remedy, taylor.TransactionId).ShouldBe((CompensationRemedy.OutsidePlatform, null));

        taylor.RecordPaymentOutside(Today, "  Paid by cheque.  ", Blair, Today.AddDays(4), Applied.AddDays(2));

        (taylor.PaidOutsideOn, taylor.PaidOutsideNote, taylor.PaidOutsideByUserId, taylor.PaidOutsideAt)
            .ShouldBe((Today, "Paid by cheque.", Blair, Applied.AddDays(2)));
        Should.Throw<PricingErrorStatusException>(() => taylor.RecordPaymentOutside(Today, "Again.", Blair, Today, Applied))
            .Message.ShouldBe(PricingErrorCompensationLine.AlreadyRecordedMessage);
    }

    [Test]
    public void APaymentOutsideThePlatform_HasItsShapes()
    {
        var taylor = LineOf(AppliedError(outsidePlatform: true), Taylor);
        var today = Today.AddDays(4);

        Should.Throw<PricingErrorFieldException>(() => taylor.RecordPaymentOutside(Today.AddDays(-1), "Paid.", Blair, today, Applied))
            .Field.ShouldBe("PaidOn");
        Should.Throw<PricingErrorFieldException>(() => taylor.RecordPaymentOutside(today.AddDays(1), "Paid.", Blair, today, Applied))
            .Field.ShouldBe("PaidOn");
        Should.Throw<PricingErrorFieldException>(() => taylor.RecordPaymentOutside(today, " ", Blair, today, Applied)).Field.ShouldBe("Note");
        Should.Throw<PricingErrorFieldException>(() => taylor.RecordPaymentOutside(today, new string('n', 501), Blair, today, Applied))
            .Field.ShouldBe("Note");
        Should.Throw<PricingErrorStatusException>(() => LineOf(AppliedError(), Taylor).RecordPaymentOutside(today, "Paid.", Blair, today, Applied))
            .Message.ShouldBe(PricingErrorCompensationLine.NotOutsideMessage);
    }

    [Test]
    public void AnAppliedError_IsSettled_WhenTheFirmPaid_TheSettlementsAreCompleted_AndTheRestIsRecorded()
    {
        var error = AppliedError();
        error.IsSettled(settlementsCompleted: true).ShouldBeFalse();
        error.ReceiveFirmPayment(Applied, 803);
        error.IsSettled(settlementsCompleted: false).ShouldBeFalse();
        error.IsSettled(settlementsCompleted: true).ShouldBeTrue();

        var outside = AppliedError(outsidePlatform: true);
        outside.ReceiveFirmPayment(Applied, 803);
        outside.IsSettled(settlementsCompleted: true).ShouldBeFalse();
        LineOf(outside, Taylor).RecordPaymentOutside(Today, "Paid.", Blair, Today, Applied);
        outside.IsSettled(settlementsCompleted: true).ShouldBeTrue();
    }

    [Test]
    public void AnError_IsOpen_UntilItIsSettled_OrNotMaterial()
    {
        Draft().IsOpen(settlementsCompleted: true).ShouldBeTrue();
        Proposed().IsOpen(settlementsCompleted: true).ShouldBeTrue();
        Approved().IsOpen(settlementsCompleted: true).ShouldBeTrue();
        Approved(PricingErrorOutcome.NotMaterial).IsOpen(settlementsCompleted: true).ShouldBeFalse();

        var error = AppliedError();
        error.IsOpen(settlementsCompleted: true).ShouldBeTrue();
        error.ReceiveFirmPayment(Applied, 803);
        error.IsOpen(settlementsCompleted: true).ShouldBeFalse();
    }
}
