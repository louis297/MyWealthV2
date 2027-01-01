using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Accounts.Commands.CreateAccount;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.ManagedFunds.Dealing;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Domain.Common;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Rich-demo-seed R43 (docs/adviser-portal/adviser-portal-managed-funds.md S2): a managed fund with a past, the accounts that hold
/// its units, and its work in progress. The past is written as rows through the Domain factories with the clock of its days,
/// because <c>POST /managed-funds</c> takes no start day in the past and no flow books on a past day (R20). The runs of
/// <see cref="RichSeedClose"/> value and price it. Every name is invented and says that it is an example.
/// </summary>
public static class RichSeedManagedFund
{
    public const string Name = "Example Balanced Fund";
    public const string UnitSymbol = "EXBF";

    /// <summary>The fund starts about this many days before the run day.</summary>
    internal const int PastDays = 120;

    private const string Base = "NZD";
    private const string Foreign = "USD";
    private const string InvestorAccountName = "Fund savings account";

    /// <summary>The accounts of the Customers of the seed that hold units; the account after them has money and no unit.</summary>
    private const int UnitHolders = 5;

    /// <summary>The part of the fund that stays as cash in its base currency, and the part of its cash in USD.</summary>
    private const decimal BaseCashPart = 0.10m;
    private const decimal ForeignCashPart = 0.02m;

    private static readonly string[] Currencies = [Base, Foreign];

    private static readonly Dictionary<string, string[]> Symbols = new(StringComparer.Ordinal)
    {
        [Base] = ["AIA", "FPH", "MEL"],
        [Foreign] = ["VTI", "AAPL", "MSFT"]
    };

    /// <summary>The Instruments of the demo catalog that the fund may hold.</summary>
    public static IReadOnlyList<string> InstrumentSymbols { get; } = [.. Symbols.Values.SelectMany(symbols => symbols)];

    /// <summary>The fund the seed wrote and the accounts of its investors: the five of rich-demo-seed R43 that hold units, the one that has
    /// money and no unit, and then the twenty of rich-seed-fund-tax R5, which hold units too.</summary>
    public sealed record SeededFund(Guid Id, IReadOnlyList<Investor> Investors);

    /// <summary><paramref name="Application"/>: for the start day; none for the account that holds no unit.</summary>
    public sealed record Investor(Guid AccountId, string AdviserEmail, decimal Deposit, decimal? Application);

    /// <summary>An account of an investor as it is planned: opened <paramref name="DaysBeforeStart"/> days before the start day with
    /// <paramref name="Deposit"/>, and its application for the start day; none for the account that holds no unit.</summary>
    public sealed record PlannedAccount(PlannedCustomer Customer, string Name, int DaysBeforeStart, decimal Deposit, decimal? Application);

    /// <summary>The accounts of the investors in the order they are opened: six of the approved Customers of R19 in turn, without the
    /// Customer the seed restricts, of which the last holds no unit; then one of each Customer of rich-seed-fund-tax R4.</summary>
    public static IReadOnlyList<PlannedAccount> PlanAccounts(RichSeedSettings settings, PeoplePlan people)
    {
        var restricted = RichSeedDueDiligence.RestrictedCustomers(settings, people).Restricted;
        var customers = RichSeedDueDiligence.CustodialCustomers(settings, people).Where(customer => customer != restricted).ToList();
        var ofTheSeed = Enumerable.Range(0, UnitHolders + 1).Select(index => (Customer: customers[index % customers.Count], Round: index / customers.Count));
        var ofTheFund = RichSeedFundTaxPlan.Investors.Select(investor => (investor.Customer, Round: 0));
        return [.. ofTheSeed.Concat(ofTheFund).Select((account, index) => PlanAccount(settings, account.Customer, account.Round, index))];
    }

    private static PlannedAccount PlanAccount(RichSeedSettings settings, PlannedCustomer customer, int round, int index)
    {
        var random = RichSeedRandom.For(settings.Seed, "fund-investor", index);
        var daysBeforeStart = 3 + random.Next(12);
        var deposit = Hundreds(80_000m + 30_000m * (decimal)random.NextDouble());

        // Between 30% and 40% of a deposit of 80,000 to 110,000, so no Customer can have a fifth of the units, also with two accounts.
        decimal? application = index == UnitHolders
            ? null
            : Hundreds(deposit * (0.30m + 0.10m * (decimal)RichSeedRandom.For(settings.Seed, "fund-application", index).NextDouble()));
        return new PlannedAccount(customer, InvestorAccountName + (round > 0 ? $" {round + 1}" : ""), daysBeforeStart, deposit, application);
    }

    /// <summary>The first weekday on or after <see cref="PastDays"/> days before the run day: a weekend day is no pricing
    /// day.</summary>
    public static DateOnly StartDay(DateOnly runDay) => RichSeedCustodial.Weekday(runDay.AddDays(-PastDays));

    /// <summary>When the fund that starts on <paramref name="start"/> was set up, a week before.</summary>
    internal static DateTimeOffset SetUpTime(DateOnly start) => Time(start.AddDays(-RichSeedFundTaxPlan.SetUpDaysBeforeStart), 10, 0);

    /// <summary>The past, from the fund itself to its <c>Holdings</c> rows. The ledger check of the Tenant, which compares the
    /// register of the units with the holdings too, must agree afterwards.</summary>
    public static async Task<SeededFund> RunAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        SeedWindow window,
        PeoplePlan people,
        RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken)
    {
        var start = StartDay(window.RunDay);
        var investors = await OpenInvestorsAsync(services, settings, start, people, directory, cancellationToken);

        Guid fundId;
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var world = await WriteFundAsync(db, scope.ServiceProvider.GetRequiredService<IDepositReferenceSource>(), start, cancellationToken);
            var money = await WriteDealsAsync(db, world, start, investors, directory, cancellationToken);
            await WriteHistoryAsync(db, world, settings, window, start, money, cancellationToken);
            fundId = world.Fund.PublicId;
        }

        await RichSeedCustodial.EnsureLedgerAgreesAsync(services, directory, cancellationToken);
        return new SeededFund(fundId, investors);
    }

    /// <summary>Settles the price of the day the fund waits at, as the demo TenantAdmin: released, or passed over where a release
    /// is not allowed. False when no price is held.</summary>
    public static async Task<bool> SettleHeldPriceAsync(
        IServiceProvider services, RichSeedPeopleDirectory directory, CancellationToken cancellationToken)
    {
        UnitPrice? held;
        Guid fundId;
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            held = await db.UnitPrices.IgnoreQueryFilters().AsNoTracking()
                .Where(row => row.Status == UnitPriceStatus.Held
                              && db.Tenants.Any(tenant => tenant.Id == row.TenantId && tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode))
                .OrderBy(row => row.Date).FirstOrDefaultAsync(cancellationToken);
            if (held is null)
            {
                return false;
            }

            fundId = await db.ManagedFunds.IgnoreQueryFilters().Where(row => row.Id == held.ManagedFundId).Select(row => row.PublicId)
                .SingleAsync(cancellationToken);
        }

        var actor = services.GetRequiredService<IRichSeedActor>();
        var tenantAdmin = directory[DevelopmentIdentitySeeder.TenantAdminEmail];
        var (date, rowVersion) = (held.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Convert.ToBase64String(held.RowVersion));
        if (held.Allowed.Contains(UnitPriceWayOut.Release))
        {
            await actor.SendAsync(tenantAdmin, new ReleaseUnitPriceCommand
            {
                FundId = fundId, Date = date, RowVersion = rowVersion, Reason = RichSeedClose.Note
            }, cancellationToken);
        }
        else
        {
            await actor.SendAsync(tenantAdmin, new PassOverUnitPriceCommand
            {
                FundId = fundId, Date = date, RowVersion = rowVersion, Reason = RichSeedClose.Note
            }, cancellationToken);
        }

        return true;
    }

    /// <summary>The work in progress, through the commands and by the people the flows name (R24). It comes after the runs, so
    /// the instructions wait for a day the runs did not price.</summary>
    public static async Task WorkInProgressAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        SeedWindow window,
        SeededFund fund,
        RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var keys = new IdempotencyKeys(settings);
        var tenantAdmin = directory[DevelopmentIdentitySeeder.TenantAdminEmail];
        var later = window.RunDay.AddDays(30);
        var terms = Terms;
        await actor.SendAsync(tenantAdmin, new AddUnitPricingSettingsCommand
        {
            FundId = fund.Id,
            EffectiveFrom = later,
            PricingWeekdays = [.. terms.PricingWeekdays.Days.Select(day => day.ToString())],
            PriceDecimals = terms.PriceDecimals,
            UnitDecimals = terms.UnitDecimals,
            PriceMoveLimitPercent = terms.PriceMoveLimitPercent,
            CutOffTime = "03:00",
            MinimumApplicationAmount = terms.MinimumApplicationAmount,
            MinimumHoldingUnits = terms.MinimumHoldingUnits
        }, cancellationToken);
        await actor.SendAsync(tenantAdmin, new AddManagementFeeRateCommand
        {
            FundId = fund.Id, EffectiveFrom = later, RatePercent = 0.95m
        }, cancellationToken);

        async Task<Guid> ExpenseAsync(string name, decimal amount) =>
            await actor.SendAsync(tenantAdmin, new EnterFundExpenseCommand
            {
                FundId = fund.Id,
                Name = name,
                Amount = amount,
                From = window.RunDay.AddDays(1),
                To = window.RunDay.AddDays(90)
            }, cancellationToken);

        await ExpenseAsync("Example audit fee", 900m);
        var supervisorFee = await ExpenseAsync("Example supervisor fee", 450m);
        await actor.SendAsync(directory[DevelopmentIdentitySeeder.DemoSecondTenantAdminEmail], new ApproveFundExpenseCommand
        {
            FundId = fund.Id,
            ExpenseId = supervisorFee,
            RowVersion = await RowVersionAsync(services, db => db.FundExpenses.Where(row => row.PublicId == supervisorFee).Select(row => row.RowVersion), cancellationToken)
        }, cancellationToken);

        async Task<Guid> EnterAsync(int investor, DealingInstructionKind kind, decimal? amount, decimal? units, string memo) =>
            CreatedId(await actor.SendAsync(directory[fund.Investors[investor].AdviserEmail], new EnterDealingInstructionCommand
            {
                Kind = kind.ToString(),
                ManagedFundId = fund.Id,
                AccountId = fund.Investors[investor].AccountId,
                Amount = amount,
                Form = units is null ? null : nameof(RedemptionForm.Units),
                Units = units,
                Memo = memo,
                IdempotencyKey = keys.For("dealing-instruction", investor)
            }, cancellationToken));

        await EnterAsync(0, DealingInstructionKind.Application, 5_000m, null, "Customer asked to add to the fund");
        await EnterAsync(1, DealingInstructionKind.Redemption, null, 2_500m, "Customer needs part of the money");
        var cancelled = await EnterAsync(2, DealingInstructionKind.Application, 3_000m, null, "Entered in error");
        await actor.SendAsync(directory[fund.Investors[2].AdviserEmail], new CancelDealingInstructionCommand
        {
            Id = cancelled,
            RowVersion = await RowVersionAsync(services, db => db.DealingInstructions.Where(row => row.PublicId == cancelled).Select(row => row.RowVersion), cancellationToken)
        }, cancellationToken);
        await EnterAsync(UnitHolders, DealingInstructionKind.Application, 10_000m, null, "First application of this customer");
    }

    /// <summary>The starting values, except a limit that lets the walk of the seeded prices hold no day of the past.</summary>
    private static UnitPricingTerms Terms => UnitPricingTerms.Starting with { PriceMoveLimitPercent = 25m };

    /// <summary>What the parts of the past share: the fund, its accounts by currency, its unit and the row it is priced by.</summary>
    private sealed record World(
        ManagedFund Fund,
        IReadOnlyDictionary<string, Account> Accounts,
        IReadOnlyDictionary<string, ClientMoneyAccount> BankAccounts,
        Instrument Unit,
        UnitPricingSettings Settings);

    /// <summary>The Custodial accounts of the investors, each opened by the Customer's Adviser. The opening day is moved back to before the
    /// start of the fund, and the deposit of that day is written as R20 writes one.</summary>
    private static async Task<IReadOnlyList<Investor>> OpenInvestorsAsync(
        IServiceProvider services, RichSeedSettings settings, DateOnly start, PeoplePlan people, RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var investors = new List<Investor>();
        foreach (var planned in PlanAccounts(settings, people))
        {
            var id = await actor.SendAsync(directory[planned.Customer.AdviserEmail], new CreateAccountCommand
            {
                CustomerId = directory[planned.Customer.Email],
                Name = planned.Name,
                Type = nameof(AccountType.Brokerage),
                CustodyMode = nameof(CustodyMode.Custodial),
                Currency = Base
            }, cancellationToken);

            await using var scope = services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var account = await db.Accounts.SingleAsync(row => row.PublicId == id, cancellationToken);
            account.Created = Time(start.AddDays(-planned.DaysBeforeStart), 10, 0);
            Add(db, Transaction.Post(
                account.TenantId, account.Id, TransactionType.TransferIn, planned.Deposit, account.Currency, account.Created, "Initial funding",
                null, TransactionSource.Seed, 0m, 0));
            await db.SaveChangesAsync(cancellationToken);
            investors.Add(new Investor(id, planned.Customer.AdviserEmail, planned.Deposit, planned.Application));
        }

        return investors;
    }

    /// <summary>The fund as if it was set up a week before its start: its accounts at the bank and at the custodian, the bank
    /// account of the firm, its unit, its settings and its rate. Its fund accounts open on the start day.</summary>
    private static async Task<World> WriteFundAsync(
        ApplicationDbContext db, IDepositReferenceSource depositReferences, DateOnly start, CancellationToken cancellationToken)
    {
        var tenant = await db.Tenants.SingleAsync(row => row.Code == DevelopmentIdentitySeeder.DemoTenantCode, cancellationToken);
        var currencies = await db.Set<Currency>().Where(row => Currencies.Contains(row.Code)).ToDictionaryAsync(row => row.Code, cancellationToken);
        var (setUpDay, setUpAt) = (start.AddDays(-RichSeedFundTaxPlan.SetUpDaysBeforeStart), SetUpTime(start));

        var fund = ManagedFund.Open(
            tenant.Id, Name, currencies[Base], start, "Example Supervisors Limited", "Example Custody Nominees Limited", setUpDay);
        await SaveAsync(db, setUpAt, [fund], cancellationToken);

        var bankAccounts = Currencies.ToDictionary(
            code => code,
            code => ClientMoneyAccount.Create(
                tenant.Id, currencies[code], "Simulator Bank", Name, $"SIM-DEMO-FUND-{code}", SeedBase.SimulatorBankConnection, managedFundId: fund.Id),
            StringComparer.Ordinal);
        var safekeeping = Currencies.Select(code => SafekeepingAccount.Create(
            tenant.Id, currencies[code], "Simulator Custody", Name, $"SIM-DEMO-FUND-CUSTODY-{code}", SeedBase.SimulatorCustodianConnection,
            managedFundId: fund.Id));
        var firm = FirmBankAccount.Create(tenant.Id, currencies[Base], "Example Bank", $"{tenant.Name} Operating Account", $"EXAMPLE-FIRM-{Base}");
        fund.SetUpUnit(1m, Terms.PriceDecimals);
        var unit = Instrument.CreateUnit(fund, UnitSymbol, TaxYear.Of(Time(start, 0, 0)));
        var settings = UnitPricingSettings.First(fund, Terms);
        var rate = ManagementFeeRate.From(fund, start, 1m, setUpDay);
        // Rich-seed-fund-tax R7: no command takes a day that is not after today.
        var statedBy = await db.DomainUsers.Where(person => person.TenantId == tenant.Id && person.Email == DevelopmentIdentitySeeder.TenantAdminEmail)
            .Select(person => person.Id).SingleAsync(cancellationToken);
        var tax = RichSeedFundTaxPlan.SettingsOf(fund, statedBy);
        await SaveAsync(
            db, setUpAt, [.. bankAccounts.Values, .. safekeeping, firm, unit, .. unit.FifTreatments, settings, rate, tax], cancellationToken);

        // Before the first instruction, and before the cut-off of the start day.
        var accounts = Currencies.ToDictionary(
            code => code,
            code => Account.CreateForFund(tenant.Id, fund.Id, $"{Name} {code}", currencies[code], depositReferences.Next()),
            StringComparer.Ordinal);
        await SaveAsync(db, Time(start, 0, 15), [.. accounts.Values], cancellationToken);
        return new World(fund, accounts, bankAccounts, unit, settings);
    }

    /// <summary>One application of each unit holder for the start day, dealt at the launch price when the run of the second day
    /// after it worked the price out, and the one settlement of their money, which arrived that day. Returns that money. No bank
    /// line and no outgoing payment is written for it.</summary>
    private static async Task<Transaction> WriteDealsAsync(
        ApplicationDbContext db, World world, DateOnly start, IReadOnlyList<Investor> investors, RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken)
    {
        var fund = world.Fund;
        var dealtAt = Time(start.AddDays(2), 13, 0);
        var instructions = new List<DealingInstruction>();
        foreach (var investor in investors.Where(investor => investor.Application is not null))
        {
            var account = await db.Accounts.SingleAsync(row => row.PublicId == investor.AccountId, cancellationToken);
            var adviserId = directory[investor.AdviserEmail];
            var byUserId = await db.DomainUsers.Where(person => person.PublicId == adviserId).Select(person => person.Id).SingleAsync(cancellationToken);
            var amount = investor.Application!.Value;
            var enteredAt = EnteredAt(start, instructions.Count);
            var instruction = DealingInstruction.EnterApplication(
                fund, account, amount, DealingRules.PricingDayFor(enteredAt, start, [world.Settings]), null, byUserId, enteredAt);
            await SaveAsync(db, enteredAt, [instruction], cancellationToken);

            var price = fund.LaunchPrice!.Value;
            var units = DealingRules.UnitsFor(amount, price, world.Settings.UnitDecimals);
            var issue = Transaction.PostUnitIssue(
                fund.TenantId, account.Id, Base, world.Unit.Id, new UnitDealing(fund.Id, start, price, units), amount, dealtAt,
                TransactionSource.DealingInstruction(instruction.PublicId), investor.Deposit);
            Add(db, issue);
            AddHolding(db, account, world.Unit, units, amount);
            await db.SaveChangesAsync(cancellationToken);

            var line = UnitRegisterLine.Issue(
                fund, account, start, units, world.Settings, null, [],
                new UnitRegisterSource(UnitRegisterLineReason.Application, instruction.Id, issue.Id), dealtAt);
            db.UnitRegisterLines.Add(line);
            await db.SaveChangesAsync(cancellationToken);

            // The event stays, so the worker makes the confirmation each Customer gets for a deal (fund-dealing R38).
            instruction.MarkDealt(new UnitDeal(units, price, amount, false), issue.Id, line.Id, dealtAt);
            instructions.Add(instruction);
        }

        await db.SaveChangesAsync(cancellationToken);
        var clientMoney = await db.ClientMoneyAccounts.SingleAsync(
            row => row.TenantId == fund.TenantId && row.ManagedFundId == null && row.IsActive && row.Currency == Base, cancellationToken);
        var settlement = DealingSettlement.ForApplications(
            fund, start, instructions.Sum(row => row.Amount!.Value), clientMoney, world.BankAccounts[Base]);
        await SaveAsync(db, dealtAt, [settlement], cancellationToken);
        instructions.ForEach(instruction => instruction.AttachSettlement(settlement.Id));
        settlement.MarkPaid(dealtAt.AddMinutes(5));
        settlement.MarkReceived(dealtAt.AddMinutes(10));
        var received = Transaction.PostDealingReceipt(
            fund.TenantId, world.Accounts[Base].Id, Base, settlement.Amount, dealtAt.AddMinutes(10),
            TransactionSource.DealingSettlement(settlement.PublicId),
            new BankReceipt(start.AddDays(2), settlement.Reference, clientMoney.AccountName, null));
        Add(db, received);
        await db.SaveChangesAsync(cancellationToken);
        return received;
    }

    /// <summary>The first five are entered five minutes apart and the others one minute apart, so that all are before the cut-off of
    /// 02:00.</summary>
    private static DateTimeOffset EnteredAt(DateOnly start, int index) =>
        Time(start, 1, index < UnitHolders ? 5 * index : 4 * (UnitHolders - 1) + index);

    /// <summary>What the fund did with the money, as the Custodial accounts of R20 are written: a conversion of about 40% into
    /// USD, buys of four to six Instruments over two weeks with about 10% left in cash, then a sale or a buy each month.</summary>
    private static async Task WriteHistoryAsync(
        ApplicationDbContext db, World world, RichSeedSettings settings, SeedWindow window, DateOnly start, Transaction money,
        CancellationToken cancellationToken)
    {
        var random = RichSeedRandom.For(settings.Seed, "managed-fund", 0);
        var tenantId = world.Fund.TenantId;
        var cash = world.Accounts.Keys.ToDictionary(code => code, _ => 0m, StringComparer.Ordinal);
        var codes = world.Accounts.ToDictionary(pair => pair.Value.Id, pair => pair.Key);
        var held = new Dictionary<int, (decimal Quantity, decimal Cost)>();
        void Count(Transaction transaction)
        {
            transaction.CashLegs.ForEach(leg => cash[codes[leg.AccountId]] += leg.Amount);
            foreach (var leg in transaction.SecurityLegs)
            {
                var before = held.GetValueOrDefault(leg.InstrumentId);
                held[leg.InstrumentId] = (before.Quantity + leg.Quantity, before.Cost + leg.CostAmount);
            }
        }

        void Post(Transaction transaction)
        {
            Add(db, transaction);
            Count(transaction);
        }

        Count(money);
        var total = cash[Base];

        var convertedOn = RichSeedCustodial.Weekday(start.AddDays(3));
        Post(Transaction.PostFxConversion(
            tenantId, world.Accounts[Base].Id, Base, CustodyMode.Custodial, world.Accounts[Foreign].Id, Foreign, CustodyMode.Custodial,
            await ConversionRateAsync(db, convertedOn, cancellationToken), Money.Create(Hundreds(total * 0.4m), Base), 2,
            RichSeedCustodial.At(convertedOn).AddHours(-1), "Money for shares quoted in US dollars", null, TransactionSource.Seed, cash[Base]));

        // Two or three Instruments of each currency.
        var instruments = new Dictionary<string, List<Instrument>>(StringComparer.Ordinal);
        foreach (var code in Currencies)
        {
            var symbols = Symbols[code];
            var chosen = await db.Instruments.AsNoTracking()
                .Where(row => row.TenantId == tenantId && symbols.Contains(row.Symbol)).OrderBy(row => row.Symbol).ToListAsync(cancellationToken);
            instruments[code] = [.. chosen.OrderBy(_ => random.Next()).Take(2 + random.Next(2))];
        }

        async Task BuyAsync(string code, Instrument instrument, decimal budget, DateOnly day, string memo)
        {
            var price = await RichSeedCustodial.PriceAsync(db, instrument.Id, day, cancellationToken);
            var account = world.Accounts[code];
            Post(Transaction.PostBuy(
                tenantId, account.Id, account.Type, code, instrument.Id, decimal.Floor(budget / price), Money.Create(price, code), 1m,
                RichSeedCustodial.At(day), memo, null, TransactionSource.Seed, cash[code]));
        }

        var left = new Dictionary<string, decimal>(StringComparer.Ordinal)
        {
            [Base] = total * BaseCashPart, [Foreign] = cash[Foreign] * ForeignCashPart
        };
        var budgets = Currencies.ToDictionary(code => code, code => (cash[code] - left[code]) / instruments[code].Count, StringComparer.Ordinal);
        var first = Currencies.SelectMany(code => instruments[code].Select(instrument => (Code: code, Instrument: instrument)))
            .OrderBy(_ => random.Next()).ToList();
        foreach (var ((code, instrument), index) in first.Select((buy, index) => (buy, index)))
        {
            await BuyAsync(code, instrument, budgets[code], RichSeedCustodial.Weekday(start.AddDays(4 + 2 * index)), "Opening purchase");
        }

        foreach (var ((code, sells), index) in new[] { (Base, true), (Base, false), (Foreign, true), (Foreign, false) }.Select((trade, index) => (trade, index)))
        {
            var day = RichSeedCustodial.Weekday(start.AddMonths(index + 1).AddDays(6));
            if (day > window.To)
            {
                break;
            }

            var largest = instruments[code].MaxBy(instrument => held[instrument.Id].Cost)!;
            if (!sells)
            {
                await BuyAsync(code, instruments[code].First(instrument => instrument != largest), cash[code] - left[code], day, "Monthly purchase");
                continue;
            }

            var (quantity, cost) = held[largest.Id];
            var price = await RichSeedCustodial.PriceAsync(db, largest.Id, day, cancellationToken);
            var account = world.Accounts[code];
            Post(Transaction.PostSell(
                tenantId, account.Id, account.Type, code, largest.Id, decimal.Floor(quantity / 5m), Money.Create(price, code), 1m,
                RichSeedCustodial.At(day), "Rebalancing sale", null, TransactionSource.Seed, cash[code], quantity, cost));
        }

        foreach (var (code, instrument) in first)
        {
            var (quantity, cost) = held[instrument.Id];
            AddHolding(db, world.Accounts[code], instrument, quantity, cost);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>NZD to USD as the inverse of the USD to NZD rate that values the USD account, so that the conversion itself makes
    /// no profit and no loss: the two walks of R22 are independent of each other.</summary>
    private static async Task<AppliedFxRate> ConversionRateAsync(ApplicationDbContext db, DateOnly day, CancellationToken cancellationToken)
    {
        var stored = await db.FxRates.AsNoTracking()
            .Where(row => row.BaseCurrency == Foreign && row.QuoteCurrency == Base && row.AsOfDate <= day)
            .OrderByDescending(row => row.AsOfDate)
            .FirstAsync(cancellationToken);
        return AppliedFxRate.Create(Base, Foreign, decimal.Round(1m / stored.Rate, 8), stored.AsOfDate, stored.Source);
    }

    /// <summary>Adds the rows with the day they are of. The audit of a save dates a new row now, so the day is written over it
    /// by a second save.</summary>
    private static async Task SaveAsync(
        ApplicationDbContext db, DateTimeOffset at, IReadOnlyList<BaseAuditableEntity> rows, CancellationToken cancellationToken)
    {
        foreach (var row in rows)
        {
            RichSeedCustodial.Stamp(row);
            db.Add(row);
        }

        await db.SaveChangesAsync(cancellationToken);
        foreach (var row in rows)
        {
            row.Created = at;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static void Add(ApplicationDbContext db, Transaction transaction)
    {
        RichSeedCustodial.Stamp(transaction);
        transaction.CashLegs.ForEach(RichSeedCustodial.Stamp);
        transaction.SecurityLegs.ForEach(RichSeedCustodial.Stamp);
        db.Transactions.Add(transaction);
    }

    private static void AddHolding(ApplicationDbContext db, Account account, Instrument instrument, decimal quantity, decimal cost)
    {
        var holding = Holding.Create(account.TenantId, account.Id, instrument.Id, quantity, cost, instrument.QuoteCurrency.Trim());
        RichSeedCustodial.Stamp(holding);
        db.Holdings.Add(holding);
    }

    private static DateTimeOffset Time(DateOnly day, int hour, int minute) => new(day.ToDateTime(new TimeOnly(hour, minute)), TimeSpan.Zero);

    private static decimal Hundreds(decimal amount) => decimal.Floor(amount / 100m) * 100m;

    private static Guid CreatedId(IdempotentResult result)
    {
        using var document = JsonDocument.Parse(result.Body);
        return document.RootElement.GetProperty("id").GetGuid();
    }

    internal static async Task<string> RowVersionAsync(
        IServiceProvider services, Func<ApplicationDbContext, IQueryable<byte[]>> query, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return Convert.ToBase64String(await query(db).AsNoTracking().SingleAsync(cancellationToken));
    }
}
