using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund income R4 to R6 (docs/features/fund-income.md): what the tax settings of a fund state, for which fund, and that a day
/// that has come never changes.</summary>
public class FundTaxSettingsTests
{
    private const int Alex = 41;
    private const int Blair = 42;
    private static readonly DateOnly Today = new(2027, 9, 20);
    private static readonly DateOnly October = new(2027, 10, 1);
    private static readonly DateTimeOffset Now = new(2027, 9, 20, 3, 14, 0, TimeSpan.Zero);

    private static FundTaxSettings Settings(DateOnly? from = null) =>
        FundTaxSettings.State(DealingFixtures.Fund(), from ?? October, Alex, Today, Now);

    private static ManagedFund FundIn(string currency, DateOnly? start = null) => ManagedFund.Open(
        DealingFixtures.TenantId, "Fund", Currency.Create(currency, "A currency", 2), start ?? new DateOnly(2027, 2, 1), null, null,
        new DateOnly(2027, 1, 20));

    [Test]
    public void TheSettings_AreOfTheirFund_WithWhoStatedThemAndWhen()
    {
        var settings = Settings();

        (settings.TenantId, settings.ManagedFundId, settings.MultiRatePieFrom).ShouldBe((DealingFixtures.TenantId, DealingFixtures.FundId, October));
        (settings.StatedByUserId, settings.StatedAt).ShouldBe((Alex, Now));
        settings.PublicId.ShouldNotBe(Guid.Empty);
    }

    /// <summary>Fund-tax-statements R7: the IRD number is no part of the statement, so it is written in every state.</summary>
    [Test]
    public void TheIrdNumberOfTheFund_IsWrittenAndRemoved_AndTheStatementStays()
    {
        var settings = Settings();
        var number = IrdNumber.TryParse("49091850")!;

        settings.SetIrdNumber(number);
        (settings.IrdNumber, settings.MultiRatePieFrom, settings.StatedByUserId, settings.StatedAt).ShouldBe((number, October, Alex, Now));

        settings.SetIrdNumber(null);
        settings.IrdNumber.ShouldBeNull();
    }

    [Test]
    public void AFundWithNoUnit_MayHaveThem() =>
        FundTaxSettings.State(DealingFixtures.Fund(withUnit: false), October, Alex, Today, Now).MultiRatePieFrom.ShouldBe(October);

    [Test]
    public void AFundInAnotherCurrency_IsRefused() =>
        Should.Throw<ManagedFundStatusException>(() => FundTaxSettings.State(FundIn("USD"), October, Alex, Today, Now))
            .Message.ShouldBe("The income of a fund is worked out for a fund in NZD only.");

    [Test]
    public void AClosedFund_IsRefused()
    {
        var fund = DealingFixtures.Fund();
        var settings = Settings();
        fund.Close(hasOpenAccount: false);

        Should.Throw<ManagedFundStatusException>(() => FundTaxSettings.State(fund, October, Alex, Today, Now)).Message.ShouldBe("The fund is closed.");
        Should.Throw<ManagedFundStatusException>(() => settings.Change(fund, October.AddDays(1), Alex, Today, Now)).Message.ShouldBe("The fund is closed.");
    }

    [Test]
    public void ADayThatIsNotAfterToday_IsRefused()
    {
        foreach (var day in new[] { Today, Today.AddDays(-1) })
        {
            Should.Throw<DomainException>(() => Settings(day)).Message.ShouldBe("MultiRatePieFrom must be after today (UTC).");
        }

        Settings(Today.AddDays(1)).MultiRatePieFrom.ShouldBe(Today.AddDays(1));
    }

    [Test]
    public void ADayBeforeTheStartDayOfTheFund_IsRefused_AndTheStartDayIsTaken()
    {
        var fund = FundIn("NZD", October);

        Should.Throw<DomainException>(() => FundTaxSettings.State(fund, October.AddDays(-1), Alex, Today, Now))
            .Message.ShouldBe("MultiRatePieFrom cannot be before the start day of the fund.");
        FundTaxSettings.State(fund, October, Alex, Today, Now).MultiRatePieFrom.ShouldBe(October);
    }

    [Test]
    public void PendingSettings_AreChanged_AndTheCallerStatesThem()
    {
        var settings = Settings();

        settings.IsInEffect(October.AddDays(-1)).ShouldBeFalse();
        settings.EnsurePending(October.AddDays(-1));
        settings.Change(DealingFixtures.Fund(), October.AddMonths(1), Blair, Today.AddDays(2), Now.AddDays(2));

        (settings.MultiRatePieFrom, settings.StatedByUserId, settings.StatedAt).ShouldBe((October.AddMonths(1), Blair, Now.AddDays(2)));
        Should.Throw<DomainException>(() => settings.Change(DealingFixtures.Fund(), Today, Alex, Today, Now));
        settings.MultiRatePieFrom.ShouldBe(October.AddMonths(1));
    }

    [Test]
    public void SettingsInEffect_FromTheirDay_AreNeverChanged()
    {
        var settings = Settings();

        settings.IsInEffect(October).ShouldBeTrue();
        Should.Throw<FundTaxSettingsInEffectException>(() => settings.EnsurePending(October));
        Should.Throw<FundTaxSettingsInEffectException>(
            () => settings.Change(DealingFixtures.Fund(), October.AddDays(9), Blair, October, Now.AddDays(11)));
        (settings.MultiRatePieFrom, settings.StatedByUserId).ShouldBe((October, Alex));
    }

    [Test]
    public void TheSettings_AreChangedForTheirOwnFundOnly() =>
        Should.Throw<DomainException>(() => Settings().Change(DealingFixtures.Fund(id: 99), October.AddDays(1), Alex, Today, Now));
}
