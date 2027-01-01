---
title: "Rich seed: the tax, a pricing error, the fund update and the limits of the seeded fund"
status: accepted
language: en
owner: ""
created: 2026-12-29
last_updated: 2027-01-02
related:
  - ../roadmaps/managed-fund-roadmap.md
  - rich-demo-seed.md
  - rich-seed-outside-development.md
  - demo-tenant-seed.md
  - demo-catalog-tax-years.md
  - market-data-on-demand.md
  - managed-funds.md
  - fund-valuation.md
  - fund-units.md
  - fund-dealing.md
  - fund-charges.md
  - fund-pricing-errors.md
  - fund-income.md
  - fund-tax.md
  - fund-tax-statements.md
  - fund-update.md
  - fund-limits.md
  - valuation-run.md
  - period-close.md
  - interest-run.md
  - instrument-tax-attributes.md
  - portfolio-purpose.md
  - due-diligence-decision.md
  - due-diligence-screening.md
  - reports.md
  - ../adviser-portal/adviser-portal-managed-funds.md
  - ../adviser-portal/adviser-portal-fund-pricing-errors.md
  - ../adviser-portal/adviser-portal-fund-income.md
  - ../adviser-portal/adviser-portal-fund-tax.md
  - ../adviser-portal/adviser-portal-fund-tax-statements.md
  - ../adviser-portal/adviser-portal-fund-update.md
  - ../adviser-portal/adviser-portal-fund-limits.md
  - ../customer-portal/customer-portal-fund-tax.md
  - ../backoffice/back-office-fund-tax.md
  - ../deployment.md
  - ../glossary.md
---

# Rich seed: the tax, a pricing error, the fund update and the limits of the seeded fund

What the rich seed shows of the items **MF7** to **MF12** of [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md). It is the ninth of the nine specs of §9.1 of the roadmap, the pages that the order still owes, and the one that is no page: the eight page specs written beside it leave the seed to this file, because each seeded thing rests on the one before it. Tax settings give an income, an income gives an attribution, the attributions of a quarter give its tax, and the tax gives the return after tax of a fund update; ranges give a check, and a check gives a breach.

Each of the six Feature Specs says in its §9.1 that the portal spec of its item decides what the seed shows, and each names what the seed owes in its rule "What later items rely on, and add": a pricing error ([fund-pricing-errors.md](fund-pricing-errors.md) R46), tax settings on the seeded fund ([fund-income.md](fund-income.md) R32), notices and an applied quarter ([fund-tax.md](fund-tax.md) R44), a tax year ([fund-tax-statements.md](fund-tax-statements.md) R51), settings, a target mix and a released update ([fund-update.md](fund-update.md) R48), and ranges, a breach and enough unit holders for the investor requirements ([fund-limits.md](fund-limits.md) R36; roadmap P12). This file decides each, and says plainly where the seed cannot give what was named.

It changes the platform side of the full run of `webapi --seed-rich` and nothing else. It adds no route, table, script, permission, problem code, command of a host, AppHost resource or setting, and no standing account of the simulator. It changes no rule of the six Feature Specs.

**Status is `accepted`** (2027-01-02), not landed. Its sixteen points were confirmed as recommended ("Points confirmed" in §11). The six Feature Specs it is built on have landed, and it needs none of the eight page specs: the seed writes through the commands and the runs, and a page only reads what they stored.

Nothing the seed writes says that the seeded fund is a registered scheme or a PIE, that a price was wrong in law, or that a breach is or is not material in law (roadmap P9). The fund, its people, its numbers and its texts are invented, and each text says so (roadmap P12).

---

## 1. Summary

The seeded fund of [rich-demo-seed.md](rich-demo-seed.md) R43 has a past of about four months, five accounts that hold units, a price for every pricing day and a management fee. It has no tax settings, so the items MF8 to MF10 store nothing for it. It has no target mix and no fund update settings, and nobody recorded a pricing error or a breach.

| | The seeded fund today | After this slice |
| --- | --- | --- |
| Who holds units | Five accounts, of three to five Customers | Twenty-five accounts, of twenty-three to twenty-five Customers: twenty Customers more at every scale (R4, R5) |
| The investor requirements | Not measured: the fund is not taxed | Measured from the start day, and inside both: 20 investors or more, none above 20% (R6) |
| Tax settings | None | In effect from the start day of the fund, written as a row, as its management fee rate is (R7); the IRD number of the fund (R8) |
| The rate of a unit holder | Nothing recorded | Notices at 10.5%, 17.5% and 28%, a Customer with no notice, two with no IRD number held, who are overdue, and one overseas (R9, R10) |
| Fund income and attribution | None | One of each for every day from the start day, stored by the valuation runs of the seed (R13) |
| The tax of a quarter | None | Every quarter of the fund whose last day is final is worked out, and applied where a pricing day follows it: at least one applied quarter, with its tax lines and the units it cancelled or issued (R12, R13) |
| What the fund owes Inland Revenue | Nothing | The tax of the applied quarter, not paid (R15) |
| A tax year | None | Listed. Final only for a run day from about 4 April to 29 July (§1.2, R16) |
| Target mix and ranges | None | One row from the first day, with three ranges (R11) |
| Limit checks | A check with no line for each day | Lines for three asset categories and the two investor requirements (R13) |
| Breaches | None | Three measured breaches of the first weeks, ended; one assessed. One recorded breach, assessed as material, open (R19) |
| Fund update settings | None | Written, with two key people (R17) |
| A Fund Update | None | One asked for. It is not released: a person releases it (R21) |
| A pricing error | None | One, approved by a second person; the next daily run applies it (R20) |

The rule that distinguishes this slice: **the seed writes two things about the tax as rows, and the runs of the seed store everything else.** The rows are the tax settings, with a first day in the past that no command accepts, and the applications of twenty accounts more, as R43 writes its five. No fund income, attribution, tax line, cancelled unit, limit check or measured breach is written by the seed. The valuation run stores each, by the rules of its Feature Spec, on the day a daily run would have stored it for.

### 1.1 Worked example: a run on 2026-12-29

The run day `D` is Tuesday 2026-12-29. The last final day is 2026-12-27.

| Day | What |
| --- | --- |
| Mon 2026-08-24 | The set-up day of the fund, seven days before its start. The tax settings are stated on it, for 2026-08-31 |
| Fri 2026-08-21 | `notifiedOn` of the investor rate notices: ten days before the start day |
| Mon 2026-08-31 | The start day `S`, the first weekday on or after `D − 120`. Twenty-five applications have it as their pricing day. It is the first day of income, with no unit on issue at its start |
| Wed 2026-09-02 | The applications are dealt at the launch price; the money arrives in the fund |
| 2026-09-01 to about 2026-09-16 | The fund holds an amount it is owed, then cash, then buys. Three measured breaches open and end |
| Wed 2026-09-30 | The first quarter end of the fund. Its first fund tax quarter is quarter 2 of tax year 2027, from 2026-08-31 to 2026-09-30. The recorded breach has this first day |
| Thu 2026-10-01 | The quarter is applied at the price of this day, when that price is published |
| Sat 2026-10-31 | `paymentDueOn` of the quarter. It has passed on the run day, and the payment is not recorded |
| Fri 2026-12-18 | The day of the pricing error: the latest pricing day that is seven days or more before the day the fund is dealt through |
| Thu 2026-12-24 | A second notice of one Customer, `D − 5`. It is inside quarter 3, which is not worked out yet |
| Sun 2026-12-27 | The fund is valued, priced, dealt, attributed and checked through this day |
| Thu 2026-12-31 | The next quarter end. It is after the run day: quarter 3 is worked out by the daily runs of the worker in January |

The seed starts two valuation runs before the period close: one through 2026-09-30, which works the quarter out, and one through 2026-12-27, whose dealing step of 2026-10-01 applies it. Tax year 2027 is listed and is not final. The Fund Update that the seed asks for is of the quarter end 2026-09-30.

The amounts are small. The fund holds about 800,000 NZD. What it earns that is taxed is the fair dividend rate amount of its United States shares less its management fee, and in its first two weeks it holds cash and has the fee only. A first quarter of a month comes to near nothing: a tax, or a credit, of about a dollar for each unit holder. This is an estimate from the rules, not a worked figure.

### 1.2 What the run day decides

Every date of the seed moves with `D` (rich-demo-seed R7). The quarter ends do not: they are 31 March, 30 June, 30 September and 31 December. So the run day decides how many quarters the fund has behind it. The table is for a start day of exactly `D − 120` in a year with no 29 February; a start day that a weekend moves, and a leap year, move a boundary by a day or two.

| Run day `D` | Quarter ends from the start day through the last final day | The first quarter of the fund | A tax year that is final |
| --- | --- | --- | --- |
| 30 July to 1 October | 30 June | 28 to 91 days | None |
| 2 October to 28 October | 30 June, 30 September | 1 to 27 days | None |
| 29 October to 1 January | 30 September | 28 to 92 days | None |
| 2 January to 28 January | 30 September, 31 December | 1 to 27 days | None |
| 29 January to 1 April | 31 December | 30 to 92 days | None |
| 2 April to 30 April | 31 December, 31 March | 1 to 29 days | The year that ends on that 31 March, once its quarter 4 is applied: from a run day of about 4 to 6 April |
| 1 May to 1 July | 31 March | 29 to 90 days | That year: quarter 4 is the one quarter the fund has in it |
| 2 July to 29 July | 31 March, 30 June | 1 to 28 days | That year |

What follows from it:

- **At least one quarter is applied on every run day.** The first quarter end is about four weeks or more before the run day, so a pricing day follows it.
- **A second quarter is applied only when a published pricing day follows its last day, on or before the last final day.** Otherwise the seed leaves it `Ready`, or not worked out when its last day is not final, and the next daily runs go on.
- **A first quarter of less than about four weeks is a loss.** The fund has its fee and little income then. The tax lines of such a quarter are below 0 and issue units, and its `taxPayable` is below 0: Inland Revenue owes the fund. It is an ordinary quarter ([fund-tax.md](fund-tax.md) R15, R24). On the run days that give one, a second quarter end is behind the fund too.
- **A first quarter of one day has no tax line.** When the start day is a quarter end, nobody held a unit at the start of its one day, so the quarter is stored and applied with no line ([fund-tax.md](fund-tax.md) R14, R24). The quarter after it is then always applied by the seed.
- **A tax year is final for a run day from about 4 April to 29 July, and for no other.** The seed does nothing to make one final (R16).

---

## 2. Scope

**In**

- The platform side of the full run of the rich seed: the rules of §4
- The check before the first write that rich-seed-outside-development R3 gains (R2)
- The order of the runs of rich-demo-seed R30 (R12)
- Tests: Application.UnitTests for the plan, Application.FunctionalTests for the whole run, and the whole run on a production-shaped database (§10)
- The changes to the docs of §12

**Out**

- A page. The pages are the eight specs of §9, and they are proved with fixtures
- A change to a rule of the six Feature Specs, to a script, a route, a permission or the simulator
- `TestSeed`, `webapi --seed-demo` and the Development smoke seed (R26)
- A top-up run, and a database that the rich seed has run on (R25)
- A bank line or a payment on a standing account of the fund in the simulator (rich-demo-seed R27, R29)
- What the seed does not show (R24): a credit of a dividend, an exiting unit holder and a Fund Exit Notice, a unit holder at 0%, a held quarter, income that waits, a compensation of a pricing error, a breach of a PIE requirement, a released fund update and a Fund Tax Statement
- A longer past of the seeded fund (point 4)

---

## 3. Stories

1. As the owner of the showcase, I open Fund tax, Fund updates and Fund limits for `Example Balanced Fund`, and every tab has a record that the platform stored.
2. As a developer who draws the pages, I run the seed once and have a fund with a tax quarter that is applied, a debt that is not paid, breaches that are ended and open, assessed and not, and a pricing error with its steps.
3. As a Customer, signed in as `rich-customer-02@localhost`, I read the rate I notified, my IRD number in its masked form, and what the tax of a quarter did to my units.
4. As a TenantAdmin of the showcase, I find something to do: release the Fund Update, assess a breach, record the payment of the tax.
5. As the operator, I run `webapi --seed-rich` on a database that it has run on, and nothing of the fund changes.

---

## 4. Rules

"R43" is [rich-demo-seed.md](rich-demo-seed.md) R43, and "S2" the section of that name of [adviser-portal-managed-funds.md](../adviser-portal/adviser-portal-managed-funds.md), which owns the detail of R43. `D` is the run day, `S` the start day of the fund, and `L` the last final day, `D − 2` ([valuation-run.md](valuation-run.md) R4). The demo TenantAdmin is `tenant-admin@localhost` and the second one `tenant-admin-b@localhost`.

### 4.1 Running

| ID | Rule |
| --- | --- |
| R1 | **Part of the full run.** Everything of this file is written on a full run of the platform side (rich-demo-seed R4), as steps of the managed fund of R43. No argument, key or resource starts it by itself, and nothing reads a new setting. The simulator side writes nothing more: the four standing accounts of the fund stay empty (rich-demo-seed R27). |
| R2 | **One check more before the first write.** [rich-seed-outside-development.md](rich-seed-outside-development.md) R3 gains check 6: when tenant `demo` exists, each of the six Instruments that the fund may hold, where it exists (`AIA`, `FPH`, `MEL`, `VTI`, `AAPL` and `MSFT`, read from the code; step 7 of S2 says "Instruments of the demo catalog quoted in NZD and in USD"), has a FIF treatment that the income of a fund is worked out under, `NotForeign`, `ExemptAsxListed` or `Attributing`, for the tax year of `D − 120` and for that of `D` ([fund-income.md](fund-income.md) R10; [instrument-tax-attributes.md](instrument-tax-attributes.md) R11). Why: with another treatment the income of the fund is not complete or waits, the tax of no quarter is applied, and the steps after the runs fail half-way. An Instrument that does not exist yet passes: the demo seed writes it with a treatment that passes ([demo-catalog-tax-years.md](demo-catalog-tax-years.md)). |
| R3 | **Order.** (a) In the step of the managed fund, before its rows: the twenty Customers of R4. With its rows: their accounts and applications (R5) and the tax settings (R7). (b) Right after the rows, through the commands: the IRD number of the fund (R8), the tax details of the unit holders (R9, R10) and the target mix (R11). (c) The runs of R12, in the place of the first valuation run of rich-demo-seed R30. (d) After the runs, with the work in progress of R43, in this order: R17 to R21. The things of (b) come before the first run because a run reads them once and never again: a fund tax quarter reads the profile and the notices when it is worked out ([fund-tax.md](fund-tax.md) R14), and a limit check reads the target mix when it is stored ([fund-limits.md](fund-limits.md) R8, R9). |

### 4.2 The Customers of the fund

| ID | Rule |
| --- | --- |
| R4 | **Twenty Customers more, at every scale.** `rich-investor-01@localhost` to `rich-investor-20@localhost`, created with `CreateCustomer` by the demo TenantAdmin, each a Customer of the Adviser `rich-adviser-1@localhost`, Active, with the password of rich-seed-outside-development R2. Their names come from a second fixed list of twenty invented names in the seed; none is a name of rich-demo-seed R11. Each gets an approved due diligence record through the commands, as rich-demo-seed R32 writes one for a Customer of a Custodial account: the Adviser writes it with invented particulars, an invented passport and its verification, and submits; the demo TenantAdmin records an own search with no hit and approves it with the rating `Low`. The number does not follow `RichSeed:Scale`: the requirement that R6 reads is 20 at every scale. They are in no other part of the seed: no External account, no portfolio, no request, no review reason, no alert and no advice, and no rule of the top-up run of rich-demo-seed R4 reads them. |
| R5 | **Their accounts and their units.** Each of the twenty gets one Custodial account in NZD, `Fund savings account`, by the method of step 6 of S2: opened by the Adviser with `CreateAccount`, its opening day moved back to before `S`, a deposit written as rich-demo-seed R20 writes one, and one application with the pricing day `S`, dealt at the launch price on the second day after `S`, written through the Domain factories with the clock of those days. The five applications of R43 are entered from 01:00 UTC, five minutes apart; the twenty follow one minute apart, so that all are entered before the cut-off of 02:00. The six accounts of R43 and every choice the generator makes for them stay as they are; the twenty take the next sequence numbers. So the fund has twenty-six accounts of Customers: twenty-five hold units and one, the sixth of R43, has money and no unit. The one dealing settlement of the applications of `S` (S2, step 7) names all twenty-five instructions, and its amount is their sum. The history of the fund's own accounts is planned from that money by the rules of step 7, so it is about five times as large and has the same shape. |
| R6 | **What the investor requirements then read.** An investor is a Customer, over every Account ([fund-limits.md](fund-limits.md) R3). The fund has the twenty Customers of R4 and the Customers of the five accounts of R43: five at scale 1, three at the scale of the tests, where a Customer has two of them. So 23 to 25 investors from the start day, against the 20 of the Act. The plan of step 6 of S2 gives each application 30% to 40% of a deposit of 80,000 to 110,000 NZD (read from the code; S2 says "between a fifth and a half"). A Customer with two accounts then holds 14% of the units at the most, so the largest investor is below 20% at every scale, and the two investor lines of every check read `Inside`. The margin is three investors or more, so that one redemption of all units by a visitor does not take the fund below 20. |

### 4.3 The tax settings, the numbers and the rates

| ID | Rule |
| --- | --- |
| R7 | **Tax settings from the start day, as a row.** The fund gets its fund tax settings with `multiRatePieFrom` = `S`, stated by the demo TenantAdmin on the set-up day of the fund, `S − 7`, at the time its management fee rate is written (S2, step 5). `POST /managed-funds/{id}/tax-settings` refuses a day that is not after today ([fund-income.md](fund-income.md) R5), so no command can write them for the past of a fund; the row is built by the Domain factory of the settings with the clock of the set-up day, which makes the checks of the command for that day: an Open fund in NZD, a day after the day of the statement and not before the start day. It is the method by which R43 writes the management fee rate and the pricing settings of a fund with a past. It keeps the invariant of fund-income R6: the fund itself, its past and the statement are written together, before any day of the fund is valued. The settings have no last PIE day. |
| R8 | **The IRD number of the fund.** Right after the rows, the demo TenantAdmin stores it through `PUT /managed-funds/{id}/tax-settings/ird-number`: `136410132`, one of the example numbers that Inland Revenue publishes ([fund-tax-statements.md](fund-tax-statements.md) R8). |
| R9 | **The tax details of the twenty.** Written by their Adviser through the commands, before the first run: the tax profile, then the IRD number, then the notice, by the table below. No RWT rate is chosen. A number is one of Inland Revenue's three other example numbers, `49091850`, `35901981` and `49098576`, taken in turn, so several Customers have the same one. The seed invents no IRD number: an invented number that passes the check digit could be the number of a real person. Each notice has `notifiedOn` = `S − 10`. Customer 09 gets a second notice, 17.5 with `notifiedOn` = `D − 5`: it holds from the first day of the quarter that `D − 5` is in, and changes no quarter that ends before `D − 5` ([fund-tax.md](fund-tax.md) R6, R14). The seed records it before its first run, so a quarter that the seed works out and that ends on or after `D − 5` is taxed at 17.5 for that Customer: the second quarter of a run day from 2 to 5 January, April, July or October. |
| R10 | **The first unit holder of R43.** `rich-customer-02@localhost` holds units at every scale: it is the first approved Customer of rich-demo-seed R19 after the one that the seed restricts, which is `rich-customer-01@localhost`. Its tax profile of rich-demo-seed R13 is of New Zealand with the IRD number held, at every scale. Its Adviser stores the number `49091850` and records a notice of 17.5 with `notifiedOn` = `S − 10`. It is the Customer to sign in as for the pages of [customer-portal-fund-tax.md](../customer-portal/customer-portal-fund-tax.md). The other unit holders of R43 keep the profile of R13 and get no notice: a fund tax quarter taxes each at 28%, with the basis that its profile gives. The seed stores an IRD number for no Customer whose tax profile a later step saves (§11, "Found while writing"). |

The tax details of R9:

| Customers | `taxResidency` | `irdNumberHeld` | IRD number stored | Notice | Rate and basis of a quarter |
| --- | --- | --- | --- | --- | --- |
| 01 to 04 | `NewZealand` | `true` | Yes | 10.5 | 10.5, `Notified` |
| 05 to 08 | `NewZealand` | `true` | Yes | 17.5 | 17.5, `Notified` |
| 09 to 12 | `NewZealand` | `true` | Yes | 28 | 28, `Notified`; for 09, 17.5 in a quarter that ends on or after `D − 5` (R9) |
| 13 to 15 | `NewZealand` | `true` | Yes | None | 28, `NotNotified` |
| 16, 17 | `NewZealand` | `true` | No | 17.5 | 17.5, `Notified` |
| 18, 19 | `NewZealand` | `false` | No | None: not allowed | 28, `NoIrdNumber`. `irdNumberOverdue` from the 43rd day after `S` ([fund-tax.md](fund-tax.md) R8) |
| 20 | `Overseas` | `false` | No | None: not allowed | 28, `NonResident` |

### 4.4 The target mix

| ID | Rule |
| --- | --- |
| R11 | **One row, with three ranges, before the first run.** The demo TenantAdmin writes the first target investment mix of the fund through `POST /managed-funds/{id}/target-investment-mixes`, with no `effectiveFrom`: `AustralasianEquities` 50, with `min` 30 and `max` 70; `InternationalEquities` 40, with 20 and 60; `CashAndCashEquivalents` 10, with 0 and 25. A first row holds from the first day of the fund ([fund-update.md](fund-update.md) R7), so the check of every day of the past has three mix lines. The percentages are what the plan of step 7 of S2 aims at: about half in New Zealand shares, about 40% in United States shares and about 10% in cash. The seed writes no row for a day to come. |

### 4.5 The runs

| ID | Rule |
| --- | --- |
| R12 | **One valuation run for each quarter end, then one through the last final day.** In the place of the first valuation run of rich-demo-seed R30, the SystemAdmin of the runs starts a valuation run of tenant `demo` through each quarter end `E` with `S ≤ E < L`, in order, and then one through `L`: two runs or three (§1.2). Why: one run values every day of a fund first, and works out its income, its attribution and one quarter after them ([fund-tax.md](fund-tax.md) R36). A quarter is applied in the dealing step of a pricing day that is valued after the quarter became `Ready` ([fund-tax.md](fund-tax.md) R19). One run through `L` would leave the first quarter `Ready` and apply none. With a run that stops on the quarter end, the quarter is worked out there, and the next run applies it on the first published pricing day after it: the day a daily run would have applied it on. Every Custodial account is valued by the same runs, each day once. The period close, the second valuation run, the interest run and the advisory fee run of rich-demo-seed R26 and R30 follow the last of them, as today. |
| R13 | **What the runs store.** The seed writes none of this; each is the record of its Feature Spec. For every day from `S` through `L`: a fund income, whose lines are the fair dividend rate amount of each United States holding, the proceeds of each sale as a line that is not income, and the management fee as a deduction ([fund-income.md](fund-income.md) R11, R14, R15); a fund attribution, with a line for each account that held units at the end of the day before ([fund-tax.md](fund-tax.md) R10); and a fund limit check with the three mix lines of R11 and the two investor lines ([fund-limits.md](fund-limits.md) R10, R11). For each quarter end of R12: a fund tax quarter with a tax line for each of the twenty-five accounts, or with no line when its one day is the start day (§1.2), and, once it is applied, its outcome, the `UnitCancellation` or `UnitIssue` of each line with its register line, its `taxPayable`, and, from the day after the applied day, a `TaxPayable` or `TaxReceivable` line of each fund valuation ([fund-tax.md](fund-tax.md) R20 to R27). The checks of the first days open and end the breaches of R19. |
| R14 | **Nothing is left held, and the income does not wait.** After each run of R12, while the fund has a held price, the seed settles it and starts that run again, as rich-demo-seed R30 has it. After each run, a fund tax quarter that is `Held` is released by the demo TenantAdmin through the command, with the reason `Rich seed` ([fund-tax.md](fund-tax.md) R18); the next run applies it. After the last run, the fund's `attributedThrough` must be its valued-through day: a fund whose income waits or failed makes the seed fail with code 1, and the log names the day (rich-demo-seed R4). With R2 neither is expected: every holding of the fund has a treatment that is worked out, a price on or before each day and a rate. |
| R15 | **The debt to Inland Revenue is left not paid.** An applied quarter whose `taxPayable` is not 0 has its payment `Due`, and the seed records none. Recording needs an unmatched line of the fund's bank account of exactly that amount ([fund-tax.md](fund-tax.md) R29). The simulator side runs first and knows no value of the platform (rich-demo-seed R5, R29), and the platform side writes no bank line (S2, step 8). What the debt does: it is a liability line of every fund valuation from the day after the applied day, that amount of the fund's cash in NZD is reserved, and the plain close of the fund's account in NZD, and so of the fund, is refused ([fund-tax.md](fund-tax.md) R27, R28, R34). It stops no valuation, price, deal, income, attribution or later quarter. |
| R16 | **Nothing is done for a tax year.** The fund has a fund tax year for each tax year in which it has a quarter ([fund-tax-statements.md](fund-tax-statements.md) R47). Whether one is final follows from the run day (§1.2). The seed asks for no Fund Tax Statement, starts no batch of it and makes no yearly Inland Revenue file, on any run day: on most run days each is refused, and the seed has one shape on every day. The seed states no last PIE day. |

### 4.6 After the runs

Each through the commands, by the person the flow names (rich-demo-seed R24).

| ID | Rule |
| --- | --- |
| R17 | **Fund update settings.** The demo TenantAdmin writes them once through `PUT /managed-funds/{id}/fund-update-settings`, by the table below. No risk category is stated, so a document prints what the platform worked out, which for a fund of four months is "not available" ([fund-update.md](fund-update.md) R26). `preparedUnderActStated` stays `false`. |
| R18 | **One Inland Revenue file.** The demo TenantAdmin makes the `PeriodicReturn` of the latest applied quarter through `POST /managed-funds/{id}/inland-revenue-files`. The seed drops the bytes; the record of the making stays ([fund-tax-statements.md](fund-tax-statements.md) R39). |
| R19 | **Breaches.** *Measured, by the runs.* In its first days the fund holds an amount it is owed, which is no cash in a mix ([fund-update.md](fund-update.md) R23), and then cash, so the checks read `AustralasianEquities` and `InternationalEquities` below their `min` from `S + 1`, and `CashAndCashEquivalents` above its `max` from `S + 2`. The run opens a breach for each and ends each with `BackInside` when the buys of the first two weeks bring the category inside (S2, step 7). The seed writes none of them. A breach that a later check opens, because prices moved a category outside its range, is what the platform measured, and the seed leaves it. *One assessment.* The demo TenantAdmin assesses the earliest measured breach of `CashAndCashEquivalents` as `NotMaterial`, with `awareOn` its first day, the cause `Sample data: the fund held its first money as cash while it bought its first investments.` and the reason `Sample data: an invented reason.` The other measured breaches stay not assessed. *One recorded breach.* The demo TenantAdmin records a breach of the group `InvestmentPolicy` with the first day `E1`, the first quarter end of the fund, the title `Example: more than 10% of the fund in one issuer` and the description `Sample data: an invented breach of a limit that the platform does not measure.`, and assesses it as `Material`: `awareOn` `E1 + 2`, `reportedOn` `E1 + 7`, the cause `Sample data: an invented cause.`, the reason `Sample data: an invented reason.`, the correction steps `Sample data: an invented step to end the breach.`, the prevention steps `Sample data: an invented step to prevent it.` and the timeframe `Sample data: an invented timeframe.` It stays `Open`. No breach of the group `PieRequirement` is measured (R6) and none is recorded: an open one would read as a failed requirement on every quarter end to come ([fund-limits.md](fund-limits.md) R21). |
| R20 | **One pricing error.** The demo TenantAdmin records a pricing error of one day: the latest pricing day of the fund that is seven days or more before its `dealtThrough`, whose unit price is `Published` on the basis `NetAssetValue`, and that is the applied day of no fund tax quarter. `correctNetAssetValue` is the net asset value that the price of that day was worked out from, times 1.01, rounded to the cent: the published price was about 1% too low, which is above the 0.30% of the fund's settings. `foundOn` is `D`, the cause `Sample data: an invented error. The price of one holding was entered 1% too low.` and the notice text `Sample data: an invented notice.` The same person writes the follow-up, `correctedOn` `D` and `Sample data: an invented step.`, and proposes the outcome `Material` with the reason `Sample data: an invented reason.` The second demo TenantAdmin approves it. Nothing was dealt at the price of that day, so the error has no deal and no compensation line, and an understated day has no management fee excess: the firm pays nothing ([fund-pricing-errors.md](fund-pricing-errors.md) R14, R19, R20). The seed leaves it `Approved`. The first daily valuation run after the seed applies it in the dealing step of its first published pricing day, and it is then settled ([fund-pricing-errors.md](fund-pricing-errors.md) R25, R36), as the orders and the payments of the seed reach their later statuses when the worker runs (rich-demo-seed R25). |
| R21 | **Four reports asked for, and none released.** The demo TenantAdmin asks for one execution of each, with the request command a person uses: the Fund Update of the fund for the latest quarter end whose figures are ready ([fund-update.md](fund-update.md) R16); the Limit Breach Report for `E1`; the Fund Tax Return Report for the tax year of the latest applied quarter; and the Pricing Error Report of the error of R20. Each is refused by nothing on any run day. The worker generates them after the seed, as it generates the three reports of rich-demo-seed §9. **The seed releases no fund update.** A release needs an execution that has `Succeeded` ([fund-update.md](fund-update.md) R40), and the seed does not wait for the worker (rich-demo-seed R5). So `GET /dealing-funds/{managedFundId}/fund-updates` gives an empty page, and an Adviser and a Customer read no fund update, until a TenantAdmin releases the document. The seed stores no schedule. |

The fund update settings of R17:

| Field | Value |
| --- | --- |
| `schemeName` | `Example Managed Investment Scheme` |
| `description` | `Sample data: an invented fund. It aims for growth over the long term from shares in New Zealand and the United States, with some cash.` |
| `riskProfileUrl` | `https://example.com/risk-profile` |
| `offerRegisterUrl` | `https://example.com/offer-register` |
| `currencyHedging` | `Sample data: the fund does not hedge its foreign currency.` |
| `notes` | `Sample data: every text of this document is invented.` |
| `keyPersonnel` | `Example Person One`, `Portfolio manager`, in the position since `S − 400`, before that `Analyst` at `Example Research Limited` for 36 months; and `Example Person Two`, `Chief investment officer`, since `S − 900`, with no other position |
| `statedRiskCategory` | `null` |
| `preparedUnderActStated` | `false` |

### 4.7 What it must hold

| ID | Rule |
| --- | --- |
| R22 | **A row is what the commands would have stored.** The seed writes as rows only the tax settings (R7) and the past of the twenty accounts (R5). The tax settings are built by the Domain factory that the command uses, with the clock of the set-up day, so every check of the command is made. The applications, their `UnitIssue` Transactions and their register lines are built by the factories and the dealing rules that the dealing step uses, as the five of R43 are: the units of each are `amount ÷ launch price`, rounded as the dealing step rounds them. Every other record of this file is stored by a command or by a valuation run. The tests prove it in four ways (§10): the ledger check of the Tenant agrees after the whole run, the unit register of the fund among it; the reads give the settings as `InEffect`, stated by the demo TenantAdmin on the set-up day; the totals of an applied quarter agree across the records that carry them, its lines, its register lines, its Transactions and the line of the fund valuation of the day after; and a further valuation run through the same day stores no income, no attribution, no check and no quarter. |
| R23 | **Nothing stops the showcase.** At the end of a full run: no unit price is held (S2, point 17) and no fund tax quarter is `Held` (R14). A quarter may be `Ready` (§1.2); the next daily run applies it. The pricing error is `Approved` for at most the days until the next daily run prices a day. Nothing of this file waits for a second person. What stays open is the debt of R15, the recorded breach of R19 and the two measured breaches that are not assessed: a breach stops nothing ([fund-limits.md](fund-limits.md) R14), and the debt stops only the close of the fund. The table below lists what a person can do with them. |
| R24 | **What the seed does not show.** Each is left to the fixtures of the page specs, and none is written as a row to look complete. A dividend or interest of the fund, so no imputation credit and no foreign tax credit: the past of the fund is rows, and a dividend of a Custodial account comes from a corporate action (rich-demo-seed R20). An exiting unit holder and a Fund Exit Notice: no unit holder redeems in the past of the fund. A unit holder at 0%: every Customer of the fund is an individual. A held quarter, income that is not complete and income that waits (R14). A deal and a compensation line of a pricing error, and a Pricing Error Notice (R20). A breach of a PIE requirement (R6, R19). A released fund update (R21). A Fund Tax Statement and a yearly Inland Revenue file (R16). A last PIE day. |

How each thing is written (R22):

| Thing | How | Why |
| --- | --- | --- |
| The twenty Customers, their due diligence records and their accounts | Commands | A person can do each today |
| Their deposits, their applications and the units of the start day | Rows, by the Domain factories | No flow books on a past day, and a command gives an application a price to come (rich-demo-seed R20; S2) |
| The tax settings | A row, by the Domain factory | The command takes a day to come only (R7) |
| The IRD numbers, the tax profiles and the notices | Commands | A notice may name a past day, and a number is written at any time |
| The target mix | A command | A first row holds from the first day of the fund |
| Fund incomes, attributions, tax quarters and their lines, units cancelled or issued for tax, limit checks, measured breaches | The valuation runs of the seed | Each is a record that only a run stores |
| The release of a held quarter, the fund update settings, the file, the assessment, the recorded breach, the pricing error, the four requests | Commands, after the runs | A person can do each today |
| The payment of the tax, the release of a fund update, the applying of the pricing error | Not written | R15, R21, R20 |

What is left for a person (R23):

| Who | What | Where it leads |
| --- | --- | --- |
| A TenantAdmin | Release the Fund Update, once the worker has made it | Advisers and Customers read it ([fund-update.md](fund-update.md) R42) |
| A TenantAdmin | Record the payment of the tax of the applied quarter, once the fund's bank account has an unmatched line of that amount | The debt leaves the fund valuation ([fund-tax.md](fund-tax.md) R29) |
| A TenantAdmin | Assess the two measured breaches that are not assessed; end or withdraw the recorded breach | The counts of [fund-limits.md](fund-limits.md) R34 fall |
| An Adviser or a TenantAdmin | Record a notice for a Customer who has none; store the IRD number of a Customer who is overdue | The next quarter that is worked out reads it |
| A TenantAdmin | Ask for the Fund Tax Statement of every Customer, on a database where the tax year is final | One statement for each unit holder ([fund-tax-statements.md](fund-tax-statements.md) R18) |
| A TenantAdmin | Write a target mix for a day to come; state a last PIE day for a day to come, which ends the tax of the fund | As the rules of the two features say |
| Nobody | The pricing error | The next daily run applies it |

### 4.8 Other databases, and determinism

| ID | Rule |
| --- | --- |
| R25 | **A database that the rich seed has run on gets nothing.** A top-up run writes none of this file (rich-demo-seed R4). That holds for a database that was seeded before the fund existed, which has no fund (S2, point 16), and for one that has the fund of R43 with no tax. Why the second gets nothing: its fund has lived under the daily runs. Tax settings from its start day would make every past day a day of income after the fact, which [fund-income.md](fund-income.md) R6 forbids; its checks of past days are stored with no line and never change ([fund-limits.md](fund-limits.md) R8); and its register has five accounts whose past cannot gain twenty more. On such a database a person states by hand what a firm would: tax settings for a day to come, a first target mix, the texts. The showcase gets the fund of this file when its database is seeded again from empty. |
| R26 | **No other seed changes.** `TestSeed`, `webapi --seed-demo` and the Development smoke seed get no fund and nothing of this file, as each of the six Feature Specs says in its §9.1 and as point 15 of S2 decided for the fund. `simulator --seed-rich` does not change. |
| R27 | **Determinism and dates.** Every choice comes from the generator of rich-demo-seed R6. Every day the seed chooses is placed relative to `D` or to `S`, which is the first weekday on or after `D − 120`: the set-up day `S − 7`, the notices `S − 10` and `D − 5`, the key people `S − 400` and `S − 900`, `foundOn` and `correctedOn` `D`. The quarter ends, and so the number of runs, the quarters, the tax years and the days of the recorded breach, follow from the calendar (§1.2). Two full runs on one day with one seed number, on databases in the same state, write the same rows, apart from generated ids and the instants the server stamps. On a host with live price series the amounts follow the real prices (rich-seed-outside-development §9). |
| R28 | **Invented, and said to be.** Every text the seed writes starts with `Sample data:` or `Example`, as the texts of rich-demo-seed R34 to R38 do. The IRD numbers are Inland Revenue's published examples (R8, R9). The Customers of R4 are invented people. |

---

## 5. Domain

No new types. The seed uses the commands, the factories and the runs that exist.

---

## 6. Database

| Table | Change | Index / FK |
| --- | --- | --- |
| — | none | — |

Script: **none**.

---

## 7. Application use cases

None new. The steps are Infrastructure code beside `RichSeedManagedFund`, called from the platform side of the rich seed. They send existing commands through the application pipeline with the current user set to the person each rule names (rich-demo-seed R24).

---

## 8. API

None. No route and no policy. Running the seed is as [rich-demo-seed.md](rich-demo-seed.md) §8.1 and [rich-seed-outside-development.md](rich-seed-outside-development.md) §8.1 say.

---

## 9. UI

None in this slice. What the data is for, by the page that reads it. The pages are the eight specs beside this file, and each is proved with fixtures: no page test reads the seed.

| Page | Spec | Data |
| --- | --- | --- |
| Adviser Portal, the pricing errors and the price check under the tab Unit prices | [adviser-portal-fund-pricing-errors.md](../adviser-portal/adviser-portal-fund-pricing-errors.md) | One pricing error with its day, its size beside the threshold, its steps by two people and its follow-up; `Approved`, then `Applied` after the next daily run; no deal and no line (R20) |
| Adviser Portal, Fund tax: Overview and Income | [adviser-portal-fund-income.md](../adviser-portal/adviser-portal-fund-income.md) | Tax settings in effect, the income of every day with its lines, `incomeThrough` on the last final day (R7, R13) |
| Adviser Portal, Fund tax: Attribution, Quarters and Unit holders; the tax details of a Customer | [adviser-portal-fund-tax.md](../adviser-portal/adviser-portal-fund-tax.md) | An attribution for every day; one or two quarters, at least one applied, with a payment that is due; twenty-five unit holders with each rate and basis but 0%, and two who are overdue (R9, R10, R13, R15) |
| Adviser Portal, Fund tax: Tax years, and the IRD numbers | [adviser-portal-fund-tax-statements.md](../adviser-portal/adviser-portal-fund-tax-statements.md) | One or two tax years, final by the run day; the return figures of the applied quarter; one file made; the IRD number of the fund, and of sixteen Customers in the masked form (R8 to R10, R16, R18) |
| Adviser Portal, Fund updates | [adviser-portal-fund-update.md](../adviser-portal/adviser-portal-fund-update.md) | The quarter ends with their figures, the return after tax, the texts, the target mix with its ranges, one execution of the Fund Update, nothing released (R11, R17, R21) |
| Adviser Portal, Fund limits | [adviser-portal-fund-limits.md](../adviser-portal/adviser-portal-fund-limits.md) | A check for every day with five lines; three measured breaches, ended, one assessed; one recorded breach, material and open; the quarter ends of a PIE, each `Met` (R6, R13, R19) |
| Customer Portal | [customer-portal-fund-tax.md](../customer-portal/customer-portal-fund-tax.md) | Signed in as `rich-customer-02@localhost`: the notice, the masked IRD number, the tax lines of the applied quarter. No compensation, no notice of a pricing error and no released fund update (R10, R24) |
| Back Office | [back-office-fund-tax.md](../backoffice/back-office-fund-tax.md) | The valuation runs of the seed with their counts of fund incomes, attributions, quarters, tax lines and checks (R12, R13) |
| Adviser Portal, Reports | The specs above | One execution each of the Fund Update, the Limit Breach Report, the Fund Tax Return Report and the Pricing Error Report (R21) |
| Adviser Portal, Customers | — | Twenty Customers more with an approved record (R4) |

### 9.1 Seeds and hosting

- The rich seed: this file. `TestSeed`, `webapi --seed-demo`, the Development smoke seed and the simulator side do not change (R26).
- No script, no setting of a host, no AppHost resource, no secret, no job and no queue.
- On the VPS the operator runs the two commands as [rich-seed-outside-development.md](rich-seed-outside-development.md) §8.1 says, on an empty database (R25).

### 9.2 Known limits

- **The amounts of the tax are small.** A fund of about 800,000 NZD that holds 40% in shares under the fair dividend rate method earns about 1% of its value a year that is taxed, after its fee. A whole quarter gives a unit holder a tax of between a few dollars and about twenty. An estimate, as in §1.1.
- **Units cancelled for tax are booked on the day of the seed.** A run books a Transaction at the platform time ([fund-tax.md](fund-tax.md) R23). The register line has the applied day, and the fund valuation counts the debt from the day after it. But the stored valuations of a unit holder's account from the applied day to the last final day count the units as they were before the tax, because an account is valued from the Transactions booked by the end of each day. With a daily run the same gap is two days. The amounts are a few units of 30,000.
- **The debt of each quarter stays.** Nobody records a payment on the showcase unless a person does (R15), so each quarter that the worker applies adds a debt to the fund valuation and to the reserved cash.
- **The recorded breach stays open**, and its days grow, until a person ends it (R19).
- **Several Customers have the same IRD number** (R9). It is masked on every read and is in full only in a Fund Tax Statement and in the certificates file.
- **How much longer a full run takes is not measured.** The twenty Customers add twenty approved records at every scale: at scale 1 the seed approves about fifteen today, and at the scale of the tests about six.
- **The bank reconciliations of the fund differ by more.** The money between the two pools has no bank line, as today (S2, step 8), and it is five times as much.

---

## 10. Tests

| Where | What |
| --- | --- |
| `tests/Application.UnitTests/RichSeeding/RichSeedFundTaxPlanTests.cs` | R12: the quarter ends of a run day, one case for each row of §1.2 and one for a start day that a weekend moves. R9: the plan of the twenty, and that each example number passes `IrdNumber.IsValid`. R11: the target mix passes the shape of fund-limits R5 and adds up to 100. R7: the day of the settings is accepted with the clock of the set-up day and refused with the clock of the run day. R6: the largest investor of the plan holds less than 20% at the scale of the tests and at scale 1 |
| `tests/Application.FunctionalTests/RichSeed/RichSeedChecksTests.cs` | R2: check 6 on a database whose `AAPL` is `AttributingNoFdr`: code 1, the log names it, no row written |
| `tests/Application.FunctionalTests/RichSeed/RichSeedFundTaxChecks.cs`, called by `RichSeedWholeRunTests` | R4 to R21 and R23 on the one run at the small scale, each as a statement that holds on every run day: twenty-five accounts hold units; the settings are `InEffect` from the start day; `incomeThrough` and `attributedThrough` are the valued-through day and `limitsCheckedThrough` the dealt-through day; a quarter is `Applied`, and every applied quarter with a day after `S` has a tax line for each of the twenty-five accounts, each with the rate and the basis of R9 and R10; no quarter is `Held` and no price is held; every check has its two investor lines `Inside`; three measured breaches with a first day in the first three days after `S`, each ended with `BackInside`; the assessment, the recorded breach, the settings of the fund update, the file made, the pricing error `Approved` and the four executions. Then the four proofs of R22 |
| `tests/Application.FunctionalTests/RichSeed/RichSeedManagedFundChecks.cs` | The checks of R43 that change: twenty-five accounts with units, one settlement that names them all |
| `tests/Application.FunctionalTests/RichSeed/RichSeedRunTests.cs` | R25: with the marker and a fund that has no tax settings, a run writes no tax settings, no target mix, no Customer and no notice |
| `tests/Application.FunctionalTests/ShowcaseSeed/ShowcaseSeedWholeRunTests.cs` | The same checks of `RichSeedFundTaxChecks` on the production-shaped database (rich-seed-outside-development §10.1) |
| `tests/Simulator.Tests` | Nothing changes |

The whole run in Development stays in the partition `RichSeed`. The fixture `ShowcaseSeed/` is no feature's partition: it runs only when Application.FunctionalTests runs in full, which is on CI, and it is run by name only in the commit that changes the fixture itself (`CLAUDE.md`; rich-seed-outside-development §10.1). A whole-run test reads the clock, so no check of it names a date or an amount: the calendar cases are unit tests of the plan.

---

## 11. Locked in this spec

No new ADR.

| Item | Lock |
| --- | --- |
| Caller | The full run of `webapi --seed-rich`. No argument, key or resource of its own |
| Method | Rows for the tax settings and for the past of twenty accounts more. Commands for everything a person does. The valuation runs of the seed for every record that a run stores |
| The Customers of the fund | Twenty more at every scale, each with an approved record and one Custodial account in NZD |
| The runs | One valuation run through each quarter end of the fund's past, then one through the last final day |
| States left | No held price and no held quarter. A debt to Inland Revenue that is not paid. A pricing error that is `Approved`. A Fund Update that is asked for and not released |
| A database that the seed has run on | Nothing |
| Other seeds, the simulator side | Nothing |
| Scripts, routes, permissions | None |

### Points confirmed

All sixteen were confirmed as recommended on 2027-01-02, with the acceptance. Each point states the recommendation, which the rules above are written by, the reason and the alternative.

1. **Twenty Customers more, at every scale** (R4 to R6). Recommended: roadmap P12 and fund-limits R36 name a register that meets the investor requirements, and the scale does not make it. An investor is a Customer, not an account; the plan has eleven Customers who could hold units at scale 1 and three at the scale of the tests. The cost is twenty approved due diligence records, twenty Custodial accounts and a longer run at every scale, the test runs among it (§9.2). Alternative A: keep the five accounts. Both investor lines then read `Outside` from the start day, the fund has two open breaches of the group `PieRequirement`, and its quarter ends read `Disregarded` while they start within six months and a day of the start day, then `FirstQuarter`, then `NotRemedied`, on a public showcase that the daily runs carry on. Alternative B: twenty at scale 1 and fewer below it, which gives the tests another fund than the showcase.
2. **The tax settings are a row, in effect from the start day** (R7). Recommended: the command takes a day to come only, and with it the seed would show pending settings and no income, attribution, quarter or investor line. The row is built by the Domain factory with the clock of the set-up day, as the fee rate of R43 is. Alternative: through the command, from `D + 1`; the pages of MF8 to MF10 then have nothing on the day of the seed, and their first quarter after the next quarter end.
3. **One valuation run for each quarter end** (R12). Recommended: it is the only way to an applied quarter inside the seed that writes no tax line as a row, and it applies the quarter on the day a daily run would have. It adds one or two valuation runs to the list of the Back Office. Alternative: the one run of today; the first quarter is `Ready` at the end of the seed, the worker applies it a day or two later, and a second quarter follows after that. No test of the whole run could then read an applied quarter.
4. **The start day of the fund stays the first weekday on or after `D − 120`, so a tax year is final on about a third of the run days** (R16, §1.2). Recommended: the start day is rich-demo-seed R43, which is accepted, and this file does not change it to look fuller. A page of a final tax year, a Fund Tax Statement and the two yearly files are proved with fixtures. Alternative: change R43 so that the fund starts on the first weekday on or after `D − 365`. A 31 March is then always in its past, it has four quarters, and its fund update has a return of a year less a few days. It makes the run longer, and it changes the numbers of every check of R43.
5. **The debt to Inland Revenue is left not paid** (R15). Recommended: a payment is recorded against a line of the bank, and the seed writes no bank line for a fund. An unpaid debt is also what a firm has for a month after each quarter. Alternative: the platform side writes a statement line of the amount as a row and records the payment through the command; the bank reconciliation of the fund's account then has a line that the simulated bank never had.
6. **Only Inland Revenue's four example numbers are stored, and several Customers share one** (R8, R9). Recommended: a number the seed invents and that passes the check digit could be a real person's, and the repository and the showcase are public. Alternative: numbers from the generator that pass the check, one per Customer.
7. **No fund update is released** (R21). Recommended: a release needs a finished execution, and the seed does not wait for the worker. The release is one action of a TenantAdmin and is a real thing to do on the showcase. It departs from fund-update R48, which names "a released update on the seeded fund". Alternative A: a top-up run releases the execution once, when it has succeeded and the fund has no release; the top-up run then writes one thing more than prices and due diligence. Alternative B: the seed runs the report generator itself, which no person can do.
8. **One pricing error, on a day with no deal, left `Approved`** (R20). Recommended: it shows the record, its size, its two people and its follow-up; the next daily run applies it and it is settled at once, since nobody is owed and the firm pays nothing. The only deals of the seeded past that are not at the launch price are the tax lines of an applied quarter, and an error on that day gives compensations of cents, or, after a first quarter that is a loss, a payment of the firm that nobody makes. Alternative A: the error on the applied day of a quarter, with those deals. Alternative B: left `Proposed`, for the second TenantAdmin to approve on the showcase. Alternative C: a second, later application in the past of the fund, written as a waiting instruction of a past pricing day that the run of R12 deals; it is a new way to write the past and needs the rules of [fund-dealing.md](fund-dealing.md) checked first (§11, "Still open").
9. **Three ranges that the first days of the fund are outside** (R11, R19). Recommended: a fund that has ranges from its first day is outside them while it invests its first money, and the checks then give measured breaches that are opened and ended by the platform, with nothing invented. The ranges are wide enough that the plan stays inside them afterwards. Alternative: a `min` of 0 on the two rows of shares, which leaves one breach, of cash, and ranges that no fund would state.
10. **One recorded breach, assessed as material and left open** (R19). Recommended: it shows the one kind of breach that a person writes, the one outcome that the Limit Breach Report prints in full, and an open row with a count. Alternative: ended by the person on `E1 + 10`, which leaves no open breach on the showcase.
11. **A database that has the fund with no tax gets nothing** (R25). Recommended: its past cannot be given a tax without going against fund-income R6, and a second shape of the seeded fund would need its own rules and tests. Alternative: on a top-up run, once, the demo TenantAdmin states through the commands what a person could state that day: tax settings from `D + 1`, a first target mix with the ranges of R11 and the fund update settings. Its first quarter is then worked out after the next quarter end, with five unit holders and both investor lines `Outside`.
12. **What the seed does not show is left to fixtures** (R24). Recommended: a credit, an exiting unit holder, a unit holder at 0% and a held quarter each need a part of the past that the seed cannot write through a command, and a row written to look complete would be a record that no rule made. Alternative: candidates of their own (§11, "Still open").
13. **A check before the first write for the six Instruments** (R2). Recommended: on the VPS a person may have classified a demo catalog Instrument again, and a run that fails after its first write is undone by a backup only. Alternative: no check; the seed fails in R14.
14. **Four reports asked for** (R21). Recommended: the Fund Update is needed for the release, and one execution of each of the other three proves that each report accepts the seeded fund. Alternative: the Fund Update only.
15. **`rich-customer-02@localhost` is the Customer to look as** (R10). Recommended: it holds units at every scale. `rich-customer-01@localhost`, which rich-demo-seed §9 names for the Customer Portal, is the Customer that the seed restricts, and holds none. Alternative: give `rich-customer-01@localhost` an account with units, which puts units on a Customer who is on a sanctions list in the seed.
16. **A held quarter is released by the seed** (R14). Recommended: it mirrors the held price of S2, and a held quarter stops every later quarter. None is expected. Alternative: the seed fails with code 1.

### Found while writing

- **One valuation run applies no quarter that it works out.** A run values, prices and deals every day of a fund before it works out the income, the attribution and one quarter. A quarter is applied in a dealing step. So a fund that gets a past in one run ends with its first quarter `Ready`. Read from `RunValuations` and `StoreFundValuations`, and it is what fund-tax R36 says of the first run after a deploy. R12 follows from it.
- **Units cancelled for tax leave a Customer's account on the day the run books them** (§9.2). In the seed that is up to four months after the applied day.
- **A stored IRD number refuses a later save of the tax profile with `irdNumberHeld` `false`** ([fund-tax-statements.md](fund-tax-statements.md) R5). One later step of the seed saves a tax profile: the review step of rich-demo-seed R34 moves one Customer of a Custodial account to `Overseas`. It keeps `irdNumberHeld` as it was (read from the code), so it would not be refused. All the same R10 stores a number for `rich-customer-02@localhost` only, whose change in preparation keeps it out of that step at every scale, and the twenty of R4 are in no later step.
- **The fund's holdings never wait for a new tax year.** Its six Instruments are `NotForeign` or `Attributing`, which stand for every later tax year. A fund that held one of the three `ExemptAsxListed` shares of the demo catalog would wait on each 1 April ([instrument-tax-attributes.md](instrument-tax-attributes.md) R10).
- **The quarter ends of the seeded fund are all inside its first six months and a day**, so a failed requirement on one would read `Disregarded` ([fund-limits.md](fund-limits.md) R21). With R6 none fails.
- **`rich-customer-01@localhost` holds no unit** (point 15). rich-demo-seed §9 names it for the Customer Portal and, in the row of the fund, "the page of an account with units". The two do not contradict each other in words, and a reader who signs in as that Customer finds no units.
- **The figures of §1.1 and §9.2 are estimates from the rules.** No amount of this file is a test figure: a whole-run test reads the clock and names none (§10).

### Still open

- A dividend, with its credits, on a holding of the seeded fund. It needs a corporate action in the past of a fund account.
- A unit holder who leaves, with an exit notice, and a deal at a price that is not the launch price, for a pricing error with compensation (point 8, alternative C).
- A company or a trust that holds units and notifies 0%.
- A released fund update on the day of the seed (point 7).
- A fund with a year of past (point 4).
- The fund on a database that was seeded before (point 11; S2, point 16).
- Logins for visitors ([future-plans.md](../future-plans.md) §6). Until then the things of R23 are for the owner to do.

---

## 12. Changes to other docs

Made when this spec was accepted (2027-01-02). The rows marked "With the code" are made when it lands.

| Doc | Change |
| --- | --- |
| [rich-demo-seed.md](rich-demo-seed.md) | A new rule R44, which names this file as the owner of the detail. R43: twenty-six accounts, twenty-five with units. R30: one valuation run for each quarter end of the fund. R4: the top-up run writes none of R44. R10 and §9: twenty Customers more; the row of the fund, and the reports asked for. History row |
| [rich-seed-outside-development.md](rich-seed-outside-development.md) | R3: check 6. §9: how much longer a run takes is not measured. §10.1: the checks of this file. History row |
| [adviser-portal-managed-funds.md](../adviser-portal/adviser-portal-managed-funds.md) | S2: a pointer here for the twenty accounts, the tax settings and the runs. Point 18 and "Still open": twenty unit holders are decided here. History row |
| [fund-pricing-errors.md](fund-pricing-errors.md), [fund-income.md](fund-income.md), [fund-tax.md](fund-tax.md), [fund-tax-statements.md](fund-tax-statements.md), [fund-update.md](fund-update.md), [fund-limits.md](fund-limits.md) | §9.1 of each: the seed is this file. The rule "What later items rely on, and add" of each: answered here, and where the seed gives less than it named (fund-tax-statements R51, a tax year that is final; fund-update R48, a released update). History rows |
| The eight page specs of §9 | No rule: each names this file already. The two that gave its status, [customer-portal-fund-tax.md](../customer-portal/customer-portal-fund-tax.md) and [back-office-fund-tax.md](../backoffice/back-office-fund-tax.md), follow it |
| [managed-fund-roadmap.md](../roadmaps/managed-fund-roadmap.md) | P12: the larger register, as R4 to R6 decide it. §9.1: this file and its status |
| [deployment.md](../deployment.md) | With the code. §12: the fund of the showcase needs a seed of an empty database |
| [features/README.md](README.md), [docs/README.md](../README.md), [function-plan.md](../function-plan.md) | The index row; "Current work" names this file as open while it is accepted and not landed |
| [index.md](../index.md) | Generated |
| [glossary.md](../glossary.md) | None: no new term |

---

## 13. Suggested commits

Each is one behaviour: a red commit, then a green commit. The tree compiles after each.

1. The plan: the quarter ends of a run day, the tax details of the twenty, the target mix and the example numbers (R6, R9, R11, R12; unit tests)
2. Check 6 before the first write (R2)
3. The twenty Customers with their records, their accounts and their applications; the settlement that names twenty-five instructions; the checks of R43 that change (R4, R5)
4. The tax settings as a row, the IRD number of the fund, and the tax details of the unit holders (R7 to R10)
5. The target mix before the runs (R11)
6. A valuation run for each quarter end, with the held price and the held quarter settled after each: the incomes, the attributions, the checks, the breaches and an applied quarter (R12 to R15), and the four proofs of R22
7. After the runs: the fund update settings, the file, the assessment, the recorded breach, the pricing error and the four reports (R17 to R21)
8. A run on a seeded database writes none of it (R25)
9. The whole run on the production-shaped database, run by name for its red and its green; [deployment.md](../deployment.md); the draft pull request, and "Build and Test" green on CI

---

## 14. History

| Date | Change |
| --- | --- |
| 2026-12-29 | Written, for review. Sixteen points wait for confirmation |
| 2027-01-02 | Accepted. The sixteen points confirmed as recommended; "Changes to other docs" made. Three things made plain after a read of the code: when the twenty applications are entered (R5), the quarter that the second notice of Customer 09 holds for (R9), and the day each measured breach opens (R19). Not landed |
