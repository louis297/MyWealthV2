using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Events;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.Ledger;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Performance;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.PricingErrorFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund pricing errors R27, R28, R30 and R32 to R34 (docs/features/fund-pricing-errors.md): what a pricing error writes
/// on the register, the ledger, a settlement, a statement line and a fund valuation, with the figures of §1.1.</summary>
public class PricingErrorPostingsTests
{
    private const int Unit = 71;
    private const int ClientMoney = 41;
    private const int FundBank = 42;

    /// <summary>The pricing day of the run that applies the error, at 1.1012.</summary>
    private static readonly DateOnly AppliedDay = new(2027, 6, 21);
    private const decimal AppliedPrice = 1.1012m;

    private static readonly BankReceipt Receipt = new(new DateOnly(2027, 6, 24), "PE-8A41C09D2E7B", "North Funds", "****1100");

    private readonly ManagedFund _fund = Fund();

    private static PricingError ApprovedError()
    {
        var error = Approved();
        error.Id = 5;
        foreach (var line in error.Lines)
        {
            line.Id = 300 + line.AccountId;
        }

        return error;
    }

    private static ClientMoneyAccount Bank(int id, int? fundId = null)
    {
        var bank = ClientMoneyAccount.Create(
            DealingFixtures.TenantId, DealingFixtures.Nzd, "Simulated Bank", $"Account {id}", $"02-0000-{id}", "sim", managedFundId: fundId);
        bank.Id = id;
        return bank;
    }

    private DealingSettlement Settlement(ClientMoneyAccount? clientMoney, ClientMoneyAccount? fundBank, decimal amount = 14.65m)
    {
        var settlement = DealingSettlement.ForCompensation(_fund, AppliedDay, amount, clientMoney, fundBank);
        settlement.Id = 60;
        return settlement;
    }

    private static Transaction Issue(PricingErrorCompensationLine line, int accountId = Sam) =>
        Transaction.PostUnitIssue(DealingFixtures.AccountOf(accountId), line, Unit, AppliedDay, AppliedPrice, Applied);

    private static Transaction Money(PricingErrorCompensationLine line, int accountId = Taylor) =>
        Transaction.PostUnitCompensation(DealingFixtures.AccountOf(accountId), line, Applied);

    // --- The register (R27) ---

    [Test]
    public void ARegisterLine_OfACompensation_IsAnIssue_ThatNamesTheCompensationLine()
    {
        var line = UnitRegisterLine.Issue(
            _fund, DealingFixtures.AccountOf(Sam), AppliedDay, 88.7397m, DealingFixtures.Settings(_fund), AppliedDay, [],
            UnitRegisterSource.ForCompensation(321, 801), Applied);

        (line.Kind, line.Reason, line.Date, line.Units, line.SignedUnits)
            .ShouldBe((UnitRegisterLineKind.Issue, UnitRegisterLineReason.PricingErrorCompensation, AppliedDay, 88.7397m, 88.7397m));
        (line.PricingErrorCompensationLineId, line.DealingInstructionId, line.TransactionId).ShouldBe((321, null, 801));
    }

    [Test]
    public void ARegisterLine_OfACompensation_CancelsNothing_AndNamesOneSource()
    {
        var compensation = UnitRegisterSource.ForCompensation(321, 801);
        UnitRegisterLine Issued(UnitRegisterSource source) => UnitRegisterLine.Issue(
            _fund, DealingFixtures.AccountOf(Sam), AppliedDay, 1m, DealingFixtures.Settings(_fund), AppliedDay, [], source, Applied);
        Should.NotThrow(() => Issued(compensation));

        Should.Throw<DomainException>(() => Issued(compensation with { PricingErrorCompensationLineId = null }));
        Should.Throw<DomainException>(() => Issued(compensation with { DealingInstructionId = 401 }));
        Should.Throw<DomainException>(() => Issued(compensation with { TransactionId = 0 }));
        Should.Throw<DomainException>(() => Issued(
            new UnitRegisterSource(UnitRegisterLineReason.Application, 401, 501) { PricingErrorCompensationLineId = 321 }));
        Should.Throw<DomainException>(() => UnitRegisterLine.Cancel(
            _fund, DealingFixtures.AccountOf(Sam), AppliedDay, 1m, DealingFixtures.Settings(_fund), AppliedDay, [Issued(compensation)],
            compensation, Applied));
    }

    // --- The ledger (R27, R28, R30) ---

    [Test]
    public void TheUnitsOfACompensation_AreIssuedAtNoCost_WithNoCash()
    {
        var line = LineOf(ApprovedError(), Sam);

        var issue = Issue(line);

        (issue.TenantId, issue.Type, issue.BookedAt, issue.Memo, issue.Reference)
            .ShouldBe((DealingFixtures.TenantId, TransactionType.UnitIssue, Applied, "Pricing error compensation", null));
        issue.Source.ShouldBe(TransactionSource.PricingErrorCompensation(line.PublicId));
        issue.CashLegs.ShouldBeEmpty();
        var units = issue.SecurityLegs.ShouldHaveSingleItem();
        (units.AccountId, units.InstrumentId, units.Quantity, units.CostAmount, units.CostCurrency).ShouldBe((Sam, Unit, 88.7397m, 0m, "NZD"));
        var detail = issue.UnitDealingDetail.ShouldNotBeNull();
        (detail.ManagedFundId, detail.PricingDay, detail.UnitPrice, detail.Units)
            .ShouldBe((DealingFixtures.FundId, AppliedDay, AppliedPrice, 88.7397m));
        issue.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<TransactionPosted>();
    }

    [Test]
    public void TheMoneyOfACompensation_IsOneCashLeg_AndNoUnits()
    {
        var line = LineOf(ApprovedError(), Taylor);

        var money = Money(line);

        (money.TenantId, money.Type, money.BookedAt, money.Memo, money.Reference)
            .ShouldBe((DealingFixtures.TenantId, TransactionType.UnitCompensation, Applied, "Pricing error compensation", null));
        money.Source.ShouldBe(TransactionSource.PricingErrorCompensation(line.PublicId));
        var cash = money.CashLegs.ShouldHaveSingleItem();
        (cash.AccountId, cash.Role, cash.Amount, cash.Currency).ShouldBe((Taylor, CashLegRole.Principal, 14.65m, "NZD"));
        money.SecurityLegs.ShouldBeEmpty();
        money.UnitDealingDetail.ShouldBeNull();
        money.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<TransactionPosted>();
    }

    [Test]
    public void ACompensation_IsPostedOnItsOwnAccount_AndOnlyForALineThatIsOwed()
    {
        var error = ApprovedError();
        Should.NotThrow(() => Issue(LineOf(error, Sam)));
        Should.NotThrow(() => Money(LineOf(error, Taylor)));

        Should.Throw<DomainException>(() => Issue(LineOf(error, Sam), Taylor));
        Should.Throw<DomainException>(() => Money(LineOf(error, Taylor), Sam));
        Should.Throw<DomainException>(() => Issue(LineOf(error, Jordan), Jordan));
        Should.Throw<DomainException>(() => Money(LineOf(error, Riley), Riley));
    }

    /// <summary>R30: neither is reversed, by hand or by a flow.</summary>
    [Test]
    public void ACompensation_IsNotReversed()
    {
        var error = ApprovedError();
        foreach (var transaction in new[] { Issue(LineOf(error, Sam)), Money(LineOf(error, Taylor)) })
        {
            Should.Throw<DomainException>(() => transaction.Reverse(
                    TransactionSource.Manual, Applied, new Dictionary<int, decimal> { [Sam] = 100m, [Taylor] = 100m }))
                .Message.ShouldBe("A compensation for a pricing error is corrected by its fund.");
        }
    }

    [Test]
    public void TheSourcesOfAPricingError_NeedAnId()
    {
        var id = Guid.NewGuid();
        TransactionSource.PricingErrorCompensation(id).Kind.ShouldBe(TransactionSourceKind.PricingErrorCompensation);
        TransactionSource.PricingErrorPayment(id).Kind.ShouldBe(TransactionSourceKind.PricingErrorPayment);
        TransactionSource.PricingErrorPayment(id).PublicId.ShouldBe(id);
        Should.Throw<DomainException>(() => TransactionSource.PricingErrorCompensation(Guid.Empty));
        Should.Throw<DomainException>(() => TransactionSource.PricingErrorPayment(Guid.Empty));
    }

    /// <summary>R30: an acquisition for nothing, and no event for the money.</summary>
    [Test]
    public void ToTheTaxYear_TheUnitsAreAnAcquisitionFor0_AndTheMoneyIsNoEvent()
    {
        var events = TaxLedger.Build(
        [
            new LedgerFact(
                1, Guid.NewGuid(), Applied, TransactionType.UnitIssue, false, [],
                [new LedgerSecurityLeg(1, Sam, CustodyMode.Custodial, Unit, 88.7397m, 0m, "NZD")]),
            new LedgerFact(
                2, Guid.NewGuid(), Applied, TransactionType.UnitCompensation, false,
                [new LedgerCashLeg(Taylor, CustodyMode.Custodial, CashLegRole.Principal, 14.65m, "NZD")], [])
        ]);

        var units = events.ShouldHaveSingleItem();
        (units.Kind, units.LedgerType, units.Quantity, units.Trade)
            .ShouldBe((TaxEventKind.Acquisition, TransactionType.UnitIssue, 88.7397m, new TaxTradeFigures("NZD", 0m, 0m)));
    }

    /// <summary>R30: a compensation is return of the account, not money that came from outside.</summary>
    [Test]
    public void ToTheReturnOfAnAccount_ACompensationIsNoFlow()
    {
        LegEffects.OfCash(TransactionType.UnitCompensation, CashLegRole.Principal, null, null, null).ShouldBe(LegEffect.None);
        LegEffects.OfSecurity(TransactionType.UnitIssue, null, 0m).ShouldBe(LegEffect.None);
    }

    // --- The settlement (R32) ---

    [Test]
    public void ACompensationSettlement_AwaitsTheFundsCash_AndIsPaidByTheFund()
    {
        var settlement = Settlement(Bank(ClientMoney), Bank(FundBank, DealingFixtures.FundId));

        (settlement.Direction, settlement.Status, settlement.PricingDay, settlement.Amount, settlement.Currency)
            .ShouldBe((DealingDirection.Compensation, DealingSettlementStatus.AwaitingCash, AppliedDay, 14.65m, "NZD"));
        (settlement.PayingAccountId, settlement.ReceivingAccountId).ShouldBe((FundBank, ClientMoney));
        settlement.Reference.ShouldStartWith("DS-");
    }

    [Test]
    public void ACompensationSettlement_WithoutABankAccount_HasFailed_AndOneOfNothingIsNotStored()
    {
        var failed = Settlement(null, Bank(FundBank, DealingFixtures.FundId));

        (failed.Status, failed.Failure).ShouldBe((DealingSettlementStatus.PaymentFailed, DealingSettlementFailure.NoBankAccount));
        Should.Throw<DomainException>(() => Settlement(Bank(ClientMoney), Bank(FundBank, DealingFixtures.FundId), 0m));
    }

    [Test]
    public void TheFund_PaysACompensation_WithItsOwnMemo()
    {
        var posted = Transaction.PostDealingPayment(
            DealingFixtures.TenantId, 12, "NZD", 14.65m, Applied, TransactionSource.DealingSettlement(Guid.NewGuid()),
            new BankPayment(AppliedDay, "DS-8A41C09D2E7B", "Client money", "****7702"), DealingDirection.Compensation);

        (posted.Type, posted.Memo, posted.CashLegs.Single().Amount).ShouldBe((TransactionType.TransferOut, "Compensation", -14.65m));
    }

    // --- The firm's payment (R33) ---

    [Test]
    public void TheFirmsPayment_ComesIntoTheAccountOfTheFund()
    {
        var error = AppliedError();

        var posted = Transaction.PostPricingErrorPayment(DealingFixtures.FundAccount(), error, Applied, Receipt);

        (posted.TenantId, posted.Type, posted.BookedAt, posted.Memo, posted.Reference)
            .ShouldBe((DealingFixtures.TenantId, TransactionType.TransferIn, Applied, "Pricing error compensation", null));
        posted.Source.ShouldBe(TransactionSource.PricingErrorPayment(error.PublicId));
        var cash = posted.CashLegs.ShouldHaveSingleItem();
        (cash.AccountId, cash.Role, cash.Amount, cash.Currency).ShouldBe((12, CashLegRole.Principal, 239.30m, "NZD"));
        posted.BankReceiptDetail.ShouldNotBeNull().PayerName.ShouldBe("North Funds");
        posted.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<TransactionPosted>();
    }

    [Test]
    public void TheFirmsPayment_IsPostedOnAnAccountOfItsFundOnly()
    {
        Should.NotThrow(() => Transaction.PostPricingErrorPayment(DealingFixtures.FundAccount(), AppliedError(), Applied, Receipt));
        Should.Throw<DomainException>(() => Transaction.PostPricingErrorPayment(DealingFixtures.AccountOf(Sam), AppliedError(), Applied, Receipt));
    }

    [Test]
    public void TheStatementLineOfTheFirmsPayment_NamesTheErrorAlone_AndStaysMatched()
    {
        var line = StatementLine(BankLineDirection.Credit);

        line.MarkPricingErrorPayment(5, Applied);

        (line.Status, line.MatchMethod, line.MatchedAt, line.PricingErrorId)
            .ShouldBe((BankStatementLineStatus.Matched, StatementLineMatchMethod.PricingErrorPayment, Applied, 5));
        (line.MatchedAccountId, line.MatchedTransactionId, line.DealingSettlementId, line.FundChargePaymentId).ShouldBe((null, null, null, null));
        Should.Throw<StatementLineStatusException>(line.EnsureCanUnmatch)
            .Message.ShouldBe("This line is the firm's payment for a pricing error and cannot be unmatched.");
        Should.Throw<DomainException>(() => line.MarkPricingErrorPayment(5, Applied));
        Should.Throw<DomainException>(() => StatementLine(BankLineDirection.Debit).MarkPricingErrorPayment(5, Applied));
    }

    private static BankStatementLine StatementLine(BankLineDirection direction)
    {
        var line = BankStatementLine.Receive(
            DealingFixtures.TenantId, FundBank, "simulator", "w-L9", new DateOnly(2027, 6, 24), direction, 239.30m, "NZD", "North Funds",
            "****1100", "PE-8A41C09D2E7B", Applied);
        line.Id = 50;
        return line;
    }

    // --- The fund valuation (R34) ---

    [Test]
    public void WhatTheFirmOwes_IsAnAssetLine_CountedWithNoRate()
    {
        var error = AppliedError();
        error.Id = 5;

        var line = FundValuationLine.ForFirmPayment(error, 12);

        (line.TenantId, line.Kind, line.Side, line.AccountId, line.PricingErrorId, line.Currency, line.Amount)
            .ShouldBe((DealingFixtures.TenantId, FundValuationLineKind.CompensationReceivable, FundValuationLineSide.Asset, 12, 5, "NZD", 239.30m));
        (line.Status, line.FxRate, line.Value, line.DealingSettlementId).ShouldBe((FundValuationLineStatus.Counted, null, 239.30m, null));
    }

    [Test]
    public void WhatTheFundOwes_IsALiabilityLine_ThatNamesTheSettlement()
    {
        var line = FundValuationLine.ForSettlement(
            Settlement(Bank(ClientMoney), Bank(FundBank, DealingFixtures.FundId)), 12,
            FundValuationRules.Fold(14.65m, "NZD", "NZD", 2, null, AppliedDay));

        (line.Kind, line.Side, line.AccountId, line.DealingSettlementId, line.PricingErrorId, line.Value)
            .ShouldBe((FundValuationLineKind.CompensationPayable, FundValuationLineSide.Liability, 12, 60, null, 14.65m));
    }

    [Test]
    public void AnErrorThatIsNotApplied_HasNoReceivable() =>
        Should.Throw<DomainException>(() => FundValuationLine.ForFirmPayment(ApprovedError(), 12));
}
