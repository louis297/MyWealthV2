using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.FactFinds;
using MyWealthV2.Application.NetWorth;
using MyWealthV2.Application.Portfolios;
using MyWealthV2.Application.Reports.CustomerAdviceDocument;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Application.UnitTests.AdviceDocuments.AdviceDocumentFixture;

namespace MyWealthV2.Application.UnitTests.AdviceDocuments;

/// <summary>Advice-document R19 to R29: every word of a document, from what was read for it.</summary>
public class AdviceDocumentContentTests
{
    private const string Covers = "What this advice covers";
    private const string Recommend = "What we recommend";
    private const string RestsOn = "What this advice rests on";
    private const string Costs = "What it costs";
    private const string AboutFirm = $"About {Firm}";

    // R19.
    [Test]
    public void TheHeaderAndTheFooter_NameTheFirmTheCustomerAndTheRecord()
    {
        var content = Build();

        content.FirmBlock.ShouldBe([Firm, "1 Queen Street", "Auckland 1010", "help@firm.example", "Example only."]);
        (content.Title, content.Subject).ShouldBe(("Advice Document", "Investing your savings for retirement"));
        content.Header.ShouldBe(
        [
            "For: Riley Chen", "Given on 2026-12-29, by email, by Tess Admin", "Your adviser: Alex Adviser", "Reference: 0d3b7a51",
            "Generated: 2026-12-29 03:20 (UTC)"
        ]);
        (content.CustomerName, content.FooterTitle).ShouldBe(("Riley Chen", "Advice Document 0d3b7a51"));
    }

    [Test]
    public void TheRecordOfTheExample_HasTheSevenParts_InOrder() =>
        Build().Parts.Select(part => part.Heading)
            .ShouldBe([Covers, Recommend, "Other advice", RestsOn, Costs, AboutFirm, "About this document"]);

    // R19: with no firm details a document prints the name of the Tenant.
    [Test]
    public void AFirmWithNoDetails_GoesByTheNameOfItsTenant()
    {
        var content = Build(Sources with { FirmDetails = FirmDetails.None });

        content.FirmBlock.ShouldBe(["Demo Wealth"]);
        content.Parts.Select(part => part.Heading).ShouldContain("About Demo Wealth");
    }

    [Test]
    public void APartWithNothing_IsLeftOut_WithItsHeading()
    {
        var content = Build(Sources with
        {
            Record = Record with { Scope = null, Recommendations = [], OtherAdvice = null },
            AdvisoryFees = [], TradeFees = [], Statement = null, Adviser = null
        });

        content.Parts.Select(part => part.Heading).ShouldBe([RestsOn, "About this document"]);
    }

    // R20.
    [Test]
    public void TheScope_HasItsLimitsAndTheDayItWasExplained() => Lines(Build(), Covers).ShouldBe(
    [
        "An investment plan for the savings you hold at the bank.", "# What it does not cover", "We give no advice on the mortgage.",
        "We explained this to you on 2026-12-23."
    ]);

    [Test]
    public void ARecordThatReplacesOne_NamesIt_WhenTheCustomerReadsTheEarlierOne()
    {
        var replacing = Record with
        {
            Replaces = new AdviceRecordRefDto(Guid.NewGuid(), "A first plan", new DateOnly(2026, 6, 1)),
            ChangeFromEarlier = "You now have ten years less to invest."
        };

        Lines(Build(Sources with { Record = replacing, ReplacedIsRead = true }), Covers).TakeLast(3).ShouldBe(
        [
            "# What this changes", "This advice replaces our advice \"A first plan\" of 2026-06-01.",
            "You now have ten years less to invest."
        ]);
        Lines(Build(Sources with { Record = replacing, ReplacedIsRead = false }), Covers).ShouldNotContain("# What this changes");
    }

    // R21.
    [Test]
    public void ARecommendation_HasThePortfolioAsItWas_TheMatch_TheTexts_AndTheGoals() => Lines(Build(), Recommend).ShouldBe(
    [
        "# 1. A new account: put this account into the portfolio Growth 80/20.",
        "- The portfolio as it was on 2026-12-29",
        "Four fifths in shares and one fifth in bonds.",
        "Growth over ten years or more.",
        "Symbol | Name | Weight",
        "SHR | World Share Fund | 80 %",
        "BND | Kiwi Bond Fund | 20 %",
        "Kind of asset | Share",
        "International equities | 80 %",
        "New Zealand fixed interest | 20 %",
        "Growth share: 80 %",
        "Our firm lists this portfolio for your risk profile (Growth).",
        "# Why we recommend this",
        "You will not need this money for 25 years.",
        "# What it may bring",
        "More growth than the bank pays.",
        "# What can go wrong",
        "The value can fall by a third or more in a bad year.",
        "# What else we looked at",
        "A term deposit and a balanced portfolio.",
        "The goals this serves: Retire at 65"
    ]);

    [Test]
    public void TheFirstLine_NamesTheAccountTheActionAndThePortfolioItFollowed()
    {
        var account = new AdviceAccountDto(Guid.NewGuid(), "Long-term savings", "NZD");
        var held = new AdviceHeldPortfolioDto(Guid.NewGuid(), "Balanced 50/50");
        var none = Assign with
        {
            Account = account, HeldPortfolio = held, Portfolio = null, ProfileMatch = null, Goals = [], Benefits = null, Risks = null,
            Alternatives = null, WhatChanges = "You sell nothing."
        };

        var content = BuildWith(record => record with
        {
            Recommendations =
            [
                none with { Action = "Keep" }, none with { Action = "Change", Portfolio = Growth }, none with { Action = "Remove" }
            ]
        });

        Lines(content, Recommend).Where(line => line.StartsWith("# ", StringComparison.Ordinal) && char.IsDigit(line[2])).ShouldBe(
        [
            "# 1. Long-term savings (NZD): keep the portfolio the account has, Balanced 50/50.",
            "# 2. Long-term savings (NZD): change the account to this portfolio, Growth 80/20. The account had Balanced 50/50.",
            "# 3. Long-term savings (NZD): take the portfolio off the account, Balanced 50/50."
        ]);
        Lines(content, Recommend).TakeLast(5).ShouldBe(
        [
            "# 3. Long-term savings (NZD): take the portfolio off the account, Balanced 50/50.",
            "# Why we recommend this", "You will not need this money for 25 years.", "# What changes for you", "You sell nothing."
        ], "no portfolio, so no lines, no mix and no sentence about the profile");
    }

    [Test]
    public void AMixThatIsNotAllCategorised_SaysHowMuch_AndHasNoGrowthShare()
    {
        var mixed = Growth with
        {
            Description = null, Objective = null,
            AssetMix = new AssetMixDto([new AssetShareDto("CashAndCashEquivalents", 12.5m)], 87.5m, null)
        };

        var lines = Lines(BuildWith(record => record with { Recommendations = [Assign with { Portfolio = mixed }] }), Recommend);

        lines.Skip(1).Take(7).ShouldBe(
        [
            "- The portfolio as it was on 2026-12-29", "Symbol | Name | Weight", "SHR | World Share Fund | 80 %",
            "BND | Kiwi Bond Fund | 20 %", "Kind of asset | Share", "Cash and cash equivalents | 12.5 %", "Not categorised | 87.5 %"
        ]);
        lines.ShouldNotContain(line => line.StartsWith("Growth share", StringComparison.Ordinal));
    }

    // R22: plain text in the same place, and the firm's reason where one is asked for. A record that was given before a reason was
    // asked for with NotStated has none.
    [TestCase("Named", null, "Our firm lists this portfolio for your risk profile (Growth).")]
    [TestCase("NotStated", null, "Our firm lists no risk profile for this portfolio.")]
    [TestCase("NotStated", "You asked for less risk than your profile allows.",
        "Our firm lists no risk profile for this portfolio. Our reason for recommending it to you:",
        "You asked for less risk than your profile allows.")]
    [TestCase("NoProfile", null, "No risk profile was recorded for you when this advice was given.")]
    [TestCase("NotNamed", "You asked for less risk than your profile allows.",
        "Our firm does not list this portfolio for your risk profile (Growth). Our reason for recommending it to you:",
        "You asked for less risk than your profile allows.")]
    public void TheMatch_IsOneSentence_WithTheReasonThatWasAskedFor(string match, string? reason, params string[] sentences)
    {
        var row = Assign with { ProfileMatch = match, DepartureReason = reason };

        var lines = Lines(BuildWith(record => record with { Recommendations = [row] }), Recommend);

        lines.SkipWhile(line => line != "Growth share: 80 %").Skip(1).TakeWhile(line => line != "# Why we recommend this").ShouldBe(sentences);
    }

    // R24.
    [Test]
    public void WhatTheAdviceRestsOn_IsTheFactFindTheProfileAndTheNetWorth() => Lines(Build(), RestsOn).ShouldBe(
    [
        "# What you told us",
        "As you told us; version 1.",
        "- Your financial situation",
        "You told us on 2026-12-23.",
        "Kind | Name | Amount",
        "Income (a year) | Salary | 92,000.00 NZD",
        "Spending (a year) | Living | 61,000.00 NZD",
        "Something you own | Savings at the bank | 180,000.00 NZD",
        "Something you owe | Mortgage | 240,000.00 NZD",
        "Together | Income (a year) | Spending (a year) | What you own | What you owe",
        "NZD | 92,000.00 | 61,000.00 | 180,000.00 | 240,000.00",
        "You can put aside in a year: 18,000.00 NZD",
        "The house is shared with a partner.",
        "- What you need",
        "You told us on 2026-12-23.",
        "A plan for the money at the bank.",
        "- What you have invested in before",
        "You told us on 2026-12-23.",
        "Has held a share fund before.",
        "- Your goals",
        "You told us on 2026-12-23.",
        "Goal | How much it matters | Amount in today's money | By",
        "Retire at 65 | Essential | 900,000.00 NZD | 2051-06-30",
        "Travel | Nice to have |  | ",
        "# Your risk profile",
        "Growth",
        "You accept large falls for more growth.",
        "From the answers you gave on 2026-12-23.",
        "# What you hold, as the platform recorded it at 2026-12-29 03:20 (UTC)",
        "Together: 35,304.27 NZD",
        "Currency | Amount",
        "AUD | 1,200.00 AUD",
        "NZD | 34,000.50 NZD"
    ]);

    [Test]
    public void WithNoFactFindAndNoProfile_ItSaysSo_AndAnEmptyNetWorthIsLeftOut()
    {
        var content = Build(Sources with
        {
            FactFind = null,
            Record = Record with
            {
                FactFind = null, RiskProfile = null,
                NetWorth = new FactFindNetWorthDto(GeneratedAt, [], new FoldedTotalDto("NZD", 0m, true, []), [])
            }
        });

        Lines(content, RestsOn).ShouldBe(
        [
            "# What you told us", "This advice rests on no record of your financial situation and goals.",
            "# Your risk profile", "No risk profile was recorded for you when this advice was given."
        ]);
    }

    [Test]
    public void WhatTheFactFindLacked_IsNamed_AndAFoldThatIsNotCompleteSaysSo()
    {
        var content = Build(Sources with
        {
            FactFind = Sources.FactFind! with { Situation = null, Needs = null, Goals = null },
            Record = Record with
            {
                FactFind = new AdviceFactFindDto(1, ["FinancialSituation", "Needs", "Goals"]),
                NetWorth = Record.NetWorth! with { Folded = new FoldedTotalDto("NZD", 34000.5m, false, []) }
            }
        });

        var lines = Lines(content, RestsOn);
        lines.ShouldContain("Not recorded when this advice was given: your financial situation, what you need, your goals");
        lines[^1].ShouldBe("Not everything could be converted to NZD.");
    }

    // R25.
    [Test]
    public void TheCosts_AreTheSchedulesOfTheGivenDay_AndNoFeeInMoney() => Lines(Build(), Costs).ShouldBe(
    [
        $"The fees of {Firm} on 2026-12-29.",
        "# Advisory fee, a year, on the value of an account",
        "NZD | Rate", "From 0.00 NZD | 1.1 %", "From 500,000.00 NZD | 0.75 %",
        "# Fee on a trade",
        "NZD | Rate", "From 0.00 NZD | 0.35 %", "At least 15.00 NZD", "At most 400.00 NZD",
        "USD | Rate", "From 0.00 USD | 0.5 %",
        "The fees can change. The fees that apply to an account are shown on its page."
    ]);

    [Test]
    public void AKindOfFeeWithNoSchedule_IsLeftOut()
    {
        Lines(Build(Sources with { TradeFees = [] }), Costs).ShouldNotContain("# Fee on a trade");
        Lines(Build(Sources with { AdvisoryFees = [] }), Costs).ShouldNotContain("# Advisory fee, a year, on the value of an account");
    }

    // R27.
    [Test]
    public void AboutTheFirm_HasTheAdviserAndTheSectionsOfTheVersion_InTheirOrder()
    {
        Lines(Build(), AboutFirm).ShouldBe(
        [
            $"Alex Adviser is a financial adviser and gives advice on behalf of {Firm}.",
            "# Reliability events", "Censured on 1 March 2026.",
            "# What we give advice on", "We give advice on our own model portfolios.",
            "# Complaints", "Write to complaints@firm.example.",
            $"This is the disclosure statement of {Firm}, version 1."
        ]);
        Lines(Build(Sources with { Statement = null, Adviser = Sources.Adviser! with { FinancialAdviser = false } }), AboutFirm)
            .ShouldBe(["# Reliability events", "Censured on 1 March 2026."]);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void AStatementWithNoText_AndNothingOfTheAdviser_LeavesThePartOut(bool versionZero)
    {
        var content = Build(Sources with { Statement = versionZero ? null : new AdviceDocumentStatement(2, []), Adviser = null });

        content.Parts.Select(part => part.Heading).ShouldNotContain(AboutFirm);
    }

    // R28.
    [Test]
    public void AboutTheDocument_IsFourStatements_WithTheContactLineOfTheFirm()
    {
        string[] first =
        [
            $"This is a record of the advice {Firm} gave you on 2026-12-29. It is not new advice.",
            $"The words of the advice are those of {Firm} and of the person who gave it. The figures about you are what {Firm} recorded.",
            $"Check that what this document says about you is right. If it is not, or if you do not understand a part of it, tell {Firm}."
        ];
        string[] last =
        [
            "You decide whether to follow this advice. Tell your adviser what you decide.",
            $"Every date is a UTC date, except the days that you or {Firm} stated."
        ];

        Lines(Build(), "About this document").ShouldBe([.. first, "help@firm.example", .. last]);
        Lines(Build(Sources with { FirmDetails = FirmDetails.Create(Firm, null, null, null) }), "About this document")
            .ShouldBe([.. first, .. last]);
    }

    // R29: the firm's notes, a decision, the disclosure state and a withdrawn assessment are nowhere.
    [Test]
    public void WhatTheFirmKeepsToItself_IsNotInTheContent()
    {
        var text = string.Join('\n', AllText(Build()));

        foreach (var hidden in new[] { Conflicts, ExtraCare, DecisionNote, StatedBy, "Incomplete", "Accepted", "withdrawn", "suitable" })
        {
            text.ShouldNotContain(hidden, Case.Insensitive);
        }
    }
}
