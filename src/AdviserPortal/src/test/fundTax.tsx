import { fundTaxListRoute } from "@/features/fundTax/fundTaxRoutes";
import { managedFundRoutes } from "@/features/managedFunds/managedFundRoutes";
import type { CurrentUser } from "@/features/session/sessionSlice";
import { feeUser, renderFees, stubBrowser } from "@/test/fees";
import { F, forbidden, fund, fundAccountId, fundId, fundName, fundReads, ofFund, otherFundAccountId, page } from "@/test/managedFunds";
import { unitIssue } from "@/test/unitDealing";

// adviser-portal-fund-income "Tests": the reads of the tax of a fund, on the days of the worked example (fund-income §1.1).

/** A fund whose income is worked out through the day it is valued through. */
export const taxedFund = (overrides: Record<string, unknown> = {}) =>
  fund({ startDate: "2027-07-01", multiRatePieFrom: "2027-10-01", incomeThrough: "2027-10-07", valuedThrough: "2027-10-07", ...overrides });

/** The base of the routes of the tax of the fund, and its calls. */
export const T = `${F}/tax`;
export const settingsCall = `${F}/tax-settings`;
export const incomeCall = `${F}/income`;

/** fund-income R28: the tax settings of the fund, in effect, with an income that waits for nothing. */
export const taxSettings = (overrides: Record<string, unknown> = {}) => ({
  id: "5f0c1d7e-0000-4000-8000-000000000001", multiRatePieFrom: "2027-10-01", state: "InEffect", attributionPeriod: "Day", calculationOption: "Quarterly",
  incomeThrough: "2027-10-07", attributedThrough: null, waitingFor: null, uncountedDividends: [], statedBy: { id: "u-1", name: "Alex Admin" },
  statedAt: "2027-09-20T03:14:00Z", multiRatePieTo: null, lastDayStatedBy: null, lastDayStatedAt: null, ended: false, irdNumber: null,
  rowVersion: "AAAT", ...overrides,
});

/** fund-income R21: a day that waits for two Instruments. */
export const waiting = {
  date: "2027-10-08",
  instruments: [
    { instrumentId: "i-1", symbol: "NEWCO.SIM", name: "Newco Inc" },
    { instrumentId: "i-2", symbol: "OTHER.SIM", name: "Other Limited" },
  ],
};

/** fund-income R28: two dividends that no day of income counted, one with a credit and one with foreign tax. */
export const uncounted = [
  {
    corporateActionId: "ca-1", instrumentId: "i-3", symbol: "ACME.SIM", name: "Acme Corporation", accountId: "a-2", accountName: "North Balanced Fund USD",
    exDay: "2027-10-04", currency: "USD", grossAmount: 1440, imputationCredit: 0, foreignTax: 216,
  },
  {
    corporateActionId: "ca-2", instrumentId: "i-4", symbol: "KORU", name: "Koru Limited", accountId: "a-1", accountName: "North Balanced Fund NZD",
    exDay: "2027-10-05", currency: "NZD", grossAmount: 3000, imputationCredit: 1050, foreignTax: 0,
  },
];

/** fund-income R29: the income of 2027-10-01 of the worked example, as the list has it. */
export const incomeSummary = (overrides: Record<string, unknown> = {}) => ({
  date: "2027-10-01", taxYear: 2028, assessableIncome: 4215.63196721, deductions: 50.09786301, taxableAmount: 4165.5341042, notIncomeAmount: 0,
  imputationCredits: 1050, foreignTaxCredits: 0, complete: true, incompleteLines: 0, ...overrides,
});

/** The income of 2027-10-06, which has a loss, a dividend that is not income and a foreign tax credit. */
export const lossSummary = (overrides: Record<string, unknown> = {}) =>
  incomeSummary({
    date: "2027-10-06", assessableIncome: 33.97868852, deductions: 50.0630137, taxableAmount: -16.08432518, notIncomeAmount: 2361.6, imputationCredits: 0,
    foreignTaxCredits: 354.24, ...overrides,
  });

const inUsd = { accountId: otherFundAccountId, accountName: "Example Balanced Fund USD", currency: "USD" };
const inNzd = { accountId: fundAccountId, accountName: "Example Balanced Fund NZD", currency: "NZD" };
const fx = (rate: number, date: string) => ({ rate, date, source: "Frankfurter" });
const acme = { instrumentId: "i-acme", symbol: "ACME.SIM", name: "Acme Corporation", treatment: "Attributing" };
const globex = { instrumentId: "i-globex", symbol: "GLOBEX.SIM", name: "Globex Corporation", treatment: "Attributing" };

/** fund-income R30: a line of each kind, with the fields that the server gives it. `reason`, the account, `sourceAmount`, `fx` and
 * `amount` are on every line. */
export const holdingLine = (overrides: Record<string, unknown> = {}) => ({
  kind: "Holding", status: "Income", reason: null, ...inUsd, ...acme, quantity: 2000, valuationDate: "2027-09-30", sourceAmount: 150000,
  fx: fx(1.65, "2027-09-30"), openingValue: 247500, fairDividendRate: 0.05, amount: 33.81147541, ...overrides,
});
export const dividendLine = (overrides: Record<string, unknown> = {}) => ({
  kind: "Dividend", status: "Income", reason: null, ...inNzd, instrumentId: "i-koru", symbol: "KORU", name: "Koru Limited", treatment: "NotForeign",
  corporateActionId: "ca-1", exDay: "2027-10-01", sourceAmount: 4050, fx: null, grossAmount: 3000, imputationCredit: 1050, foreignTax: 0, amount: 4050,
  ...overrides,
});
export const interestLine = (overrides: Record<string, unknown> = {}) => ({
  kind: "Interest", status: "Income", reason: null, ...inNzd, transactionId: "t-1", bookedAt: "2027-10-01T02:10:00Z", sourceAmount: 120.55, fx: null,
  amount: 120.55, ...overrides,
});
export const disposalLine = (overrides: Record<string, unknown> = {}) => ({
  kind: "Disposal", status: "NotIncome", reason: "FairDividendRateMethod", ...inUsd, ...globex, transactionId: "t-2", bookedAt: "2027-10-04T15:00:00Z",
  sourceAmount: 50900, fx: fx(1.648, "2027-10-04"), amount: 83883.2, ...overrides,
});
const ofTheFund = { reason: null, accountId: null, accountName: null, currency: "NZD", fx: null };
export const managementFeeLine = (overrides: Record<string, unknown> = {}) => ({
  kind: "ManagementFee", status: "Deduction", ...ofTheFund, sourceAmount: 30.09786301, amount: 30.09786301, ...overrides,
});
export const expenseLine = (overrides: Record<string, unknown> = {}) => ({
  kind: "Expense", status: "Deduction", ...ofTheFund, fundExpenseId: "e-1", fundExpenseName: "Supervisor fee, year to February 2028", sourceAmount: 20,
  amount: 20, ...overrides,
});

const ofTheDay = { managedFundId: "f", daysInTaxYear: 366, currency: "NZD", runId: "r-1" };

/** fund-income §8.1: the income of 2027-10-01, the first day. */
export const firstDay = (overrides: Record<string, unknown> = {}) => ({
  ...incomeSummary(), ...ofTheDay, netAmount: 4165.5341042, workedOutAt: "2027-10-03T13:00:41Z",
  lines: [
    holdingLine(),
    holdingLine({ ...globex, quantity: 1000, sourceAmount: 50000, openingValue: 82500, amount: 11.2704918 }),
    dividendLine(), interestLine(), managementFeeLine(), expenseLine(),
  ],
  ...overrides,
});

/** fund-income §8.1: the income of 2027-10-06, with a tax loss and a dividend that is not income. */
export const lossDay = (overrides: Record<string, unknown> = {}) => ({
  ...lossSummary(), ...ofTheDay, netAmount: -16.08432518, workedOutAt: "2027-10-08T13:00:40Z",
  lines: [
    holdingLine({ valuationDate: "2027-10-05", sourceAmount: 151200, fx: fx(1.645, "2027-10-05"), openingValue: 248724, amount: 33.97868852 }),
    dividendLine({
      status: "NotIncome", reason: "FairDividendRateMethod", ...inUsd, ...acme, corporateActionId: "ca-2", exDay: "2027-10-06", sourceAmount: 1440,
      fx: fx(1.64, "2027-10-06"), grossAmount: 1440, imputationCredit: 0, foreignTax: 354.24, amount: 2361.6,
    }),
    managementFeeLine({ sourceAmount: 30.0630137, amount: 30.0630137 }), expenseLine(),
  ],
  ...overrides,
});

/** A day that is not complete: a line for each reason of the two last tables. The server leaves out a field with no figure. */
export const incompleteDay = (overrides: Record<string, unknown> = {}) =>
  firstDay({
    complete: false, incompleteLines: 3,
    lines: [
      holdingLine({ status: "NotWorkedOut", reason: "Treatment", treatment: "AttributingNoFdr", fairDividendRate: undefined, amount: null }),
      holdingLine({
        ...globex, status: "NotWorkedOut", reason: "NotValued", treatment: "ExemptOther", sourceAmount: null, fx: null, openingValue: undefined,
        fairDividendRate: undefined, amount: null,
      }),
      dividendLine({
        status: "NotWorkedOut", reason: "NoRate", ...inUsd, ...globex, corporateActionId: "ca-3", sourceAmount: 100, grossAmount: 100,
        imputationCredit: undefined, foreignTax: undefined, amount: null,
      }),
      disposalLine(),
      disposalLine({
        ...inNzd, instrumentId: "i-koru", symbol: "KORU", name: "Koru Limited", treatment: "ExemptAsxListed", reason: "ExcludedShareProceeds",
        transactionId: "t-3", sourceAmount: 900, fx: null, amount: 900,
      }),
    ],
    ...overrides,
  });

/** Renders `/fund-tax` or a page of the tax of a fund, with the reads of the fund answered; `answers` as for `fundReads`. */
export function renderTax(path: string, answers: Parameters<typeof fundReads>[0] = {}, me: CurrentUser = feeUser()) {
  stubBrowser(path);
  return renderFees(me, [fundTaxListRoute, managedFundRoutes, forbidden], path, fundReads({
    [F]: taxedFund(), [settingsCall]: taxSettings(), [incomeCall]: page([]), ...answers,
  }));
}

// adviser-portal-fund-tax "Tests": the tax of each unit holder, on the worked example of fund-tax §1.1 and §8.1.

/** The calls of fund-tax R38 to R40. */
export const attributionsCall = `${F}/attributions`;
export const quartersCall = `${F}/tax-quarters`;
export const holdersCall = `${F}/unit-holder-tax-details`;

/** The fund of the worked example: a multi-rate PIE for the last three days of 2027, each of them attributed. */
export const attributedFund = (overrides: Record<string, unknown> = {}) =>
  taxedFund({
    multiRatePieFrom: "2027-12-29", incomeThrough: "2027-12-31", valuedThrough: "2027-12-31", attributedThrough: "2027-12-31", ...overrides,
  });

/** What every page of the tax of that fund reads first. */
export const attributedReads = {
  [F]: attributedFund(),
  [settingsCall]: taxSettings({ multiRatePieFrom: "2027-12-29", incomeThrough: "2027-12-31", attributedThrough: "2027-12-31" }),
};

/** fund-tax R39: the attribution of 2027-12-31 as the list has it. */
export const attributionSummary = (overrides: Record<string, unknown> = {}) => ({
  date: "2027-12-31", taxYear: 2028, unitsOnIssue: 800000, taxableAmount: 300, attributedAmount: 300, unattributedAmount: 0, imputationCredits: 0,
  foreignTaxCredits: 400, lineCount: 4, complete: true, ...overrides,
});

/** fund-tax §8.1: the attribution of that day. */
export const attribution = (overrides: Record<string, unknown> = {}) => ({
  ...attributionSummary(), managedFundId: "f", fundIncomeDate: "2027-12-31", runId: "r-1", attributedAt: "2028-01-02T13:00:52Z", ...overrides,
});

/** The accounts of two unit holders, C and E of the example. */
export const holderC = { accountId: "c0c0c0c0-0000-4000-8000-000000000001", accountName: "C NZD", customerId: "c1c1c1c1-0000-4000-8000-000000000001", customerName: "Customer C" };
export const holderE = { accountId: "e0e0e0e0-0000-4000-8000-000000000001", accountName: "E NZD", customerId: "e1e1e1e1-0000-4000-8000-000000000001", customerName: "Customer E" };

/** fund-tax R39: the part of C in the attribution of a day. */
export const attributionLine = (overrides: Record<string, unknown> = {}) => ({
  ...holderC, units: 120000, amount: 45, imputationCredit: 0, foreignTaxCredit: 60, ...overrides,
});

/** fund-tax §8.1: the quarter of the example, applied and paid, as the list has it. */
export const quarterId = "3e1b7c52-9a40-4d18-b6f3-0c5d2e8a7f41";
export const quarterSummary = (overrides: Record<string, unknown> = {}) => ({
  id: quarterId, taxYear: 2028, quarter: 3, from: "2027-12-29", to: "2027-12-31", status: "Applied", complete: true, lineCount: 5, attributedAmount: 4500,
  taxPayable: 120.53 as number | null, appliedDay: "2028-01-03" as string | null, paymentStatus: "Recorded", outstanding: 0 as number | null,
  paymentDueOn: "2028-01-31", adjustmentDueOn: "2028-02-29", rowVersion: "AAAQ", ...overrides,
});

/** What the list has of a quarter that is not applied. */
export const notApplied = { taxPayable: null, appliedDay: null, paymentStatus: "None", outstanding: null };

/** A quarter of the list whose payment waits. */
export const dueSummary = (overrides: Record<string, unknown> = {}) => quarterSummary({ paymentStatus: "Due", outstanding: 120.53, ...overrides });

export const quarterCall = `${quartersCall}/${quarterId}`;

/** fund-tax §8.1: the payment of that quarter, which one line of its amount settled. */
export const paymentRecord = (overrides: Record<string, unknown> = {}) => ({
  id: "p-1", amount: 120.53, statementLineId: "s-1", transactionId: "t-1", lineAmount: 120.53, difference: 0, differenceReason: null, quarterCount: 1,
  recordedBy: { id: "u-1", name: "Alex Admin" }, recordedAt: "2028-01-21T02:40:00Z", ...overrides,
});

/** fund-tax §8.1: that quarter as its page reads it. */
export const quarter = (overrides: Record<string, unknown> = {}) => ({
  ...quarterSummary(), managedFundId: "f", incompleteDays: [] as string[], release: null, currency: "NZD",
  totals: {
    zeroRated: 1, exited: 1, unitsCancelledLines: 1, unitsIssuedLines: 2, nothingToAdjust: 0, unitsCancelled: 165.4511, unitsIssued: 49.7792,
    tax: 965.38, foreignTaxCreditsUsed: 357.65, imputationCreditsUsed: 322,
  },
  price: 1.042, appliedAt: "2028-01-05T13:01:17Z",
  payment: {
    status: "Recorded", amount: 120.53, direction: "ToInlandRevenue", outstanding: 0, recordedAt: "2028-01-21T02:40:00Z", records: [paymentRecord()],
  },
  workedOutAt: "2028-01-02T13:00:53Z", allowed: [] as string[], ...overrides,
});

const noPayment = { status: "None", amount: null, direction: null, outstanding: null, recordedAt: null, records: [] };

/** The quarter before it is applied, when nothing waits for it. */
export const readyQuarter = (overrides: Record<string, unknown> = {}) =>
  quarter({
    ...notApplied, status: "Ready", price: null, appliedAt: null, payment: noPayment,
    totals: {
      zeroRated: null, exited: null, unitsCancelledLines: null, unitsIssuedLines: null, nothingToAdjust: null, unitsCancelled: null, unitsIssued: null,
      tax: 965.38, foreignTaxCreditsUsed: 357.65, imputationCreditsUsed: 322,
    },
    ...overrides,
  });

/** The quarter while two days of it are not complete. */
export const heldQuarter = (overrides: Record<string, unknown> = {}) =>
  readyQuarter({ status: "Held", complete: false, incompleteDays: ["2027-12-29", "2027-12-30"], allowed: ["Release"], ...overrides });

/** fund-tax R18: who had a held quarter applied as it was worked out. */
export const release = {
  reason: "The tax adviser has the income of the holding. Released as worked out.", by: { id: "u-2", name: "Robin Admin" }, at: "2028-01-03T01:15:00Z",
};

/** The quarter applied, with its payment not recorded: to Inland Revenue, or from it. */
export const dueQuarter = (overrides: Record<string, unknown> = {}) =>
  quarter({ paymentStatus: "Due", payment: { ...noPayment, status: "Due", amount: 120.53, direction: "ToInlandRevenue", outstanding: 120.53 }, allowed: ["RecordPayment"], ...overrides });
export const refundQuarter = (overrides: Record<string, unknown> = {}) =>
  dueQuarter({ taxPayable: -42, payment: { ...noPayment, status: "Due", amount: 42, direction: "FromInlandRevenue", outstanding: 42 }, ...overrides });
/** The quarter after a first payment of 100.00, with the rest to come. */
export const partQuarter = (overrides: Record<string, unknown> = {}) =>
  dueQuarter({
    payment: {
      ...noPayment, status: "Due", amount: 120.53, direction: "ToInlandRevenue", outstanding: 20.53, records: [paymentRecord({ amount: 100, lineAmount: 100 })],
    },
    ...overrides,
  });
export const nothingToPay = (overrides: Record<string, unknown> = {}) => quarter({ taxPayable: 0, paymentStatus: "None", payment: noPayment, ...overrides });

/** fund-tax §8.1: the tax line of C, who got units for the imputation credits. */
export const taxLine = (overrides: Record<string, unknown> = {}) => ({
  id: "l-c", ...holderC, attributedAmount: 549, ratePercent: 10.5, rateBasis: "Notified", investorRateNoticeId: "n-1", tax: 57.65, foreignTaxCredits: 60,
  foreignTaxCreditsBroughtForward: 0, foreignTaxCreditsUsed: 57.65, foreignTaxCreditsCarriedForward: 2.35, foreignTaxCreditsForfeited: 0,
  imputationCredits: 42, imputationCreditsUsed: 42, netTax: -42, outcome: "UnitsIssued", appliedRatePercent: 10.5, price: 1.042, heldBefore: 120000,
  units: 40.3071, amount: -42, transactionId: "t-c", appliedAt: "2028-01-05T13:01:16Z", documents: { exitNotice: null }, ...overrides,
});

/** The line of E, who held no unit when the quarter was applied. */
export const exitedLine = (overrides: Record<string, unknown> = {}) =>
  taxLine({
    id: "l-e", ...holderE, attributedAmount: 840, ratePercent: 28, rateBasis: "NotNotified", investorRateNoticeId: null, tax: 235.2, foreignTaxCredits: 0,
    foreignTaxCreditsUsed: 0, foreignTaxCreditsCarriedForward: 0, imputationCredits: 70, imputationCreditsUsed: 70, netTax: 165.2, outcome: "Exited",
    appliedRatePercent: 0, heldBefore: 0, units: 0, amount: 0, transactionId: null, ...overrides,
  });

/** A line of each of the other outcomes, and one of a unit holder whose last units went for the tax. */
export const cancelledLine = (overrides: Record<string, unknown> = {}) =>
  taxLine({
    id: "l-b", attributedAmount: 615.75, ratePercent: 28, rateBasis: "NoIrdNumber", tax: 172.41, foreignTaxCredits: 0, foreignTaxCreditsUsed: 0,
    foreignTaxCreditsCarriedForward: 0, imputationCredits: 0, imputationCreditsUsed: 0, netTax: 172.41, outcome: "UnitsCancelled", appliedRatePercent: 28,
    units: 165.4511, amount: 172.4, transactionId: "t-b", ...overrides,
  });
export const zeroRatedLine = (overrides: Record<string, unknown> = {}) =>
  taxLine({
    id: "l-a", ratePercent: 0, tax: 0, foreignTaxCreditsUsed: 0, foreignTaxCreditsCarriedForward: 0, foreignTaxCreditsForfeited: 0, imputationCreditsUsed: 0,
    netTax: 0, outcome: "ZeroRated", appliedRatePercent: 0, units: 0, amount: 0, transactionId: null, ...overrides,
  });
export const nothingLine = (overrides: Record<string, unknown> = {}) =>
  taxLine({ id: "l-n", rateBasis: "NonResident", ratePercent: 28, netTax: 0, outcome: "NothingToAdjust", appliedRatePercent: 28, units: 0, amount: 0, transactionId: null, ...overrides });
export const lastUnitsLine = (overrides: Record<string, unknown> = {}) =>
  exitedLine({ id: "l-x", heldBefore: 20.5, units: 20.5, amount: 21.36, transactionId: "t-x", ...overrides });

/** What a line has before its quarter is applied. */
export const lineNotApplied = { outcome: null, appliedRatePercent: null, price: null, heldBefore: null, units: null, amount: null, transactionId: null, appliedAt: null };

/** The bank accounts of the fund: two in NZD, one of them not active any more, and one in USD. */
export const activeBankAccount = { id: "b0b0b0b0-0000-0000-0000-000000000001", currency: "NZD", bankName: "Simulator Bank", accountName: "Fund", accountNumber: "SIM-FUND-NZD", isActive: true };
export const closedBankAccount = { ...activeBankAccount, id: "b0b0b0b0-0000-0000-0000-000000000003", accountNumber: "SIM-FUND-OLD", isActive: false };
export const fundBankAccounts = [activeBankAccount, closedBankAccount, { ...activeBankAccount, id: "b0b0b0b0-0000-0000-0000-000000000002", currency: "USD", accountNumber: "SIM-FUND-USD" }];

/** deposit-matching §8.1: a debit line of the fund's bank account that nobody recognised, of the amount of the quarter. */
export const bankLine = (overrides: Record<string, unknown> = {}) => ({
  id: "s-1", clientMoneyAccountId: null, fundBankAccountId: activeBankAccount.id, managedFundId: "f", managedFundName: "Example Balanced Fund", currency: "NZD",
  direction: "Debit", kind: "Transfer", amount: 120.53, valueDate: "2028-01-20", payerName: "Inland Revenue", payerAccount: "SIM-IRD", reference: "PIE Q3",
  receivedAt: "2028-01-21T00:10:00Z", status: "Unmatched", unmatchedReason: "UnknownPayment", match: null, lastAction: null, relatedLineId: null,
  fundTaxQuarterIds: [], rowVersion: "AAAL", ...overrides,
});

/** fund-tax R38, with the three fields of fund-tax-statements R45: a unit holder who notified a rate and whose IRD number is held. */
export const unitHolder = (overrides: Record<string, unknown> = {}) => ({
  ...holderC, kindOfHolder: "Individual", units: 120000, taxResidency: "NewZealand", irdNumberHeld: true, becameUnitHolderOn: "2027-12-28",
  irdNumberDueBy: "2028-02-08", irdNumberOverdue: false, investorRate: { ratePercent: 10.5, notifiedOn: "2027-12-30" },
  fundTaxRate: { ratePercent: 10.5, basis: "Notified" }, rateNotifiedInTaxYear: true, rateLastNotifiedOn: "2027-12-30", irdNumberStored: true, ...overrides,
});

/** interest-run R8 with fund-tax R37: the tax profile of C, who notified a rate. */
export const investorProfile = (overrides: Record<string, unknown> = {}) => ({
  taxResidency: "NewZealand", irdNumberHeld: true, irdNumber: null, rwtRatePercent: 17.5, rwtRates: [10.5, 17.5, 30, 33, 39],
  withholding: { kind: "Rwt", ratePercent: 17.5, basis: "Elected" }, investorRate: { ratePercent: 10.5, notifiedOn: "2027-12-30" }, investorRates: [10.5, 17.5, 28],
  fundTaxRate: { ratePercent: 10.5, basis: "Notified" }, updatedBy: null, updatedAt: null, rowVersion: "AAAX", ...overrides,
});

/** fund-tax R37: an investor rate notice of C. */
export const rateNotice = (overrides: Record<string, unknown> = {}) => ({
  id: "n-1", ratePercent: 10.5, notifiedOn: "2027-12-30", recordedBy: { id: "u-3", name: "Sam Reed" }, recordedAt: "2027-12-30T02:15:00Z", ...overrides,
});

/** fund-tax R41: a tax line as the Account reads it, with its fund and its quarter. */
export const accountTaxLine = (overrides: Record<string, unknown> = {}) => ({
  ...taxLine(), managedFundId: fundId, managedFundName: fundName, symbol: "EXBF", taxYear: 2028, quarter: 3, from: "2027-12-29", to: "2027-12-31", ...overrides,
});

/** fund-tax R42: the units that were cancelled for the tax of a quarter, as a Transaction of the account of the unit holder. */
export const taxCancellation = (overrides: Record<string, unknown> = {}) => {
  const issue = unitIssue();
  const [{ amount: _amount, currency: _currency, fee: _fee, role: _role, ...holder }] = issue.cash;
  return {
    ...issue, type: "UnitCancellation", source: { kind: "FundTax", id: "l-1" }, cash: [],
    security: [{ ...holder, instrumentId: "ins-1", symbol: "EXBF", instrumentName: fundName, quantity: -125.5, cost: -130.2, costCurrency: "NZD" }],
    unitDealing: { ...issue.unitDealing, dealingInstructionId: null, units: 125.5, documents: { confirmation: null } },
    fundTax: {
      managedFundId: fundId, managedFundName: fundName, fundTaxQuarterId: quarterId, fundTaxLineId: "l-1", taxYear: 2028, from: "2027-12-29", to: "2027-12-31",
      outcome: "UnitsCancelled",
    },
    ...overrides,
  };
};

/** The same of a credit: units that were issued. */
export const taxIssue = (overrides: Record<string, unknown> = {}) => {
  const cancellation = taxCancellation();
  return { ...cancellation, type: "UnitIssue", fundTax: { ...cancellation.fundTax, outcome: "UnitsIssued" }, ...overrides };
};

/** fund-tax R29, R42: the payment of a quarter on the account of the fund, booked on the value date of the bank. */
export const taxPaymentTransaction = (overrides: Record<string, unknown> = {}) => {
  const [leg] = unitIssue().cash;
  return unitIssue({
    type: "TransferOut", source: { kind: "FundTaxPayment", id: "p-1" }, unitDealing: null,
    cash: [{ ...leg, accountId: fundAccountId, customerId: null, customerName: null, ...ofFund, amount: -120.53 }],
    payment: { valueDate: "2028-01-20", reference: "IRD 2028Q3", payeeName: "Inland Revenue", payeeAccount: "****0001" },
    fundTaxPayment: {
      managedFundId: fundId, difference: 0, differenceReason: null, quarters: [{ fundTaxQuarterId: quarterId, taxYear: 2028, quarter: 3, amount: 120.53 }],
    },
    ...overrides,
  });
};

// adviser-portal-fund-tax-statements "Tests": the tax year of a fund and its figures for Inland Revenue, on the worked example of
// fund-tax-statements §1.1 and §8.1.

/** The calls of fund-tax-statements R39 and R47. */
export const taxYearsCall = `${F}/tax-years`;
export const filesCall = `${F}/inland-revenue-files`;

/** fund-tax-statements R47: tax year 2028 as the list has it, once quarter 4 is applied. */
export const taxYearSummary = (overrides: Record<string, unknown> = {}) => ({
  taxYear: 2028, from: "2027-12-29", to: "2028-03-31", through: "2028-03-31" as string | null, final: true, complete: true, certificateCount: 5,
  totalIncome: 12500, taxPaid: 510.43, holdersWithoutIrdNumber: 2, ...overrides,
});

/** fund-tax-statements R39: the record that the certificates of the year were made. */
export const sha256 = "9f2c41d07ab35e6688f1c02d9a7be4530c6df1187e25a9b43fd06c81e7b29a5d";
export const madeFile = (overrides: Record<string, unknown> = {}) => ({
  id: "ir-1", kind: "InvestorCertificates", taxYear: 2028, quarter: null as number | null, periodEnd: "2028-03-31", lines: 5, investorNumbersMissing: 2, sha256,
  madeBy: { id: "u-1", name: "Alex Admin" }, madeAt: "2028-05-10T01:15:00Z", ...overrides,
});
export const madeReturn = (overrides: Record<string, unknown> = {}) =>
  madeFile({ id: "ir-0", kind: "PeriodicReturn", quarter: 3, periodEnd: "2027-12-31", lines: 1, investorNumbersMissing: 0, madeAt: "2028-01-20T03:00:00Z", ...overrides });

export const taxYearCall = `${taxYearsCall}/2028`;
export const taxYearHoldersCall = `${taxYearCall}/unit-holders`;

/** fund-tax-statements §8.1: tax year 2028 of the fund, final. */
export const fundTaxYear = (overrides: Record<string, unknown> = {}) => ({
  ...taxYearSummary(), managedFundId: fundId, fundIrdNumber: "049091850" as string | null, periodEnd: "2028-03-31", currency: "NZD",
  informationDueOn: "2028-05-15", statementsDueOn: "2028-05-31",
  quarters: [
    { id: quarterId, quarter: 3, from: "2027-12-29", to: "2027-12-31", status: "Applied" },
    { id: "q-4", quarter: 4, from: "2028-01-01", to: "2028-03-31", status: "Applied" },
  ],
  totalTaxCreditsUsed: 2025.62, lowerRates: { attributedIncome: 915, netTax: -9.87, creditsAttributed: 170 }, zeroRatedIncome: 2006.12,
  zeroRatedForeignTaxCredits: 140.01, zeroRatedImputationCredits: 158.01, exitedInvestorsTaxPayment: 0, ...overrides,
});

/** The same year while only quarter 3 is applied. */
export const openTaxYear = (overrides: Record<string, unknown> = {}) =>
  fundTaxYear({
    through: "2027-12-31", final: false,
    quarters: [
      { id: quarterId, quarter: 3, from: "2027-12-29", to: "2027-12-31", status: "Applied" },
      { id: "q-4", quarter: 4, from: "2028-01-01", to: "2028-03-31", status: "Held" },
    ],
    ...overrides,
  });

/** fund-tax-statements §8.1: the tax summary of B, who was taxed at two rates. */
export const taxSummary = (overrides: Record<string, unknown> = {}) => ({
  managedFundId: fundId, managedFundName: fundName, symbol: "EXBF", accountId: "b0b0b0b0-0000-4000-8000-000000000001", accountName: "B NZD",
  customerId: "b1b1b1b1-0000-4000-8000-000000000001", customerName: "Customer B", taxYear: 2028, certificateReference: "J8N3R5TWD-2028", through: "2028-03-31",
  final: true, attributedIncome: 2915.38, grossTax: 720.24, foreignTaxCreditsUsed: 350.05, imputationCreditsUsed: 220.03, creditsUsed: 570.08, netTax: 150.16,
  foreignTaxCreditsNotUsed: 0, zeroRatedIncome: 0, zeroRatedForeignTaxCredits: 0, zeroRatedImputationCredits: 0, exitPayment: 0, unitsCancelled: 152.4096,
  unitsIssued: 9.4721, rateAtYearEnd: 28, rateChanged: true,
  byRate: [
    { ratePercent: 17.5, attributedIncome: 915, grossTax: 160.13, creditsUsed: 170, netTax: -9.87 },
    { ratePercent: 28, attributedIncome: 2000.38, grossTax: 560.11, creditsUsed: 400.08, netTax: 160.03 },
  ],
  lowerRates: { attributedIncome: 915, netTax: -9.87, creditsAttributed: 170 } as { attributedIncome: number; netTax: number; creditsAttributed: number } | null,
  ...overrides,
});

/** The tax summary of D, a company that notified 0% and has no IRD number stored. */
export const untaxedSummary = (overrides: Record<string, unknown> = {}) =>
  taxSummary({
    accountId: "d0d0d0d0-0000-4000-8000-000000000002", accountName: "D NZD", customerId: "d1d1d1d1-0000-4000-8000-000000000001", customerName: "Customer D",
    certificateReference: "M2Q9XTB4K-2028", attributedIncome: 1166.12, grossTax: 0, foreignTaxCreditsUsed: 0, imputationCreditsUsed: 0, creditsUsed: 0, netTax: 0,
    zeroRatedIncome: 1166.12, zeroRatedForeignTaxCredits: 140.01, zeroRatedImputationCredits: 88.01, unitsCancelled: 0, unitsIssued: 0, rateAtYearEnd: 0,
    rateChanged: false, byRate: [], lowerRates: null, ...overrides,
  });

/** fund-tax-statements R12: the holders of the two, as a certificate names them. */
export const holderOfB = {
  name: "Bo Example", irdNumber: "****8576" as string | null, dateOfBirth: "1987-07-22" as string | null, address: ["12 Sample Road", "Tauranga 3110"],
  country: "NZ" as string | null, email: "bo@example.test", missing: [] as string[],
};
export const holderOfD = {
  name: "Delta Example Limited", irdNumber: null, dateOfBirth: null, address: ["4 Sample Quay", "Wellington 6011"], country: "NZ",
  email: "accounts@delta.example.test", missing: ["IrdNumber"],
};
/** A record with a fault: nothing but the name and the email address. */
export const holderOfNothing = { ...holderOfD, name: "Customer D", address: [] as string[], country: null, missing: ["IrdNumber", "Address", "DateOfBirth"] };
export const yearHolder = (overrides: Record<string, unknown> = {}) => ({ ...taxSummary(), holder: holderOfB, ...overrides });
export const untaxedHolder = (overrides: Record<string, unknown> = {}) => ({ ...untaxedSummary(), holder: holderOfD, ...overrides });

export const returnCall = `${quarterCall}/return`;

/** fund-tax-statements §8.1: the return figures of quarter 3. */
export const returnFigures = (overrides: Record<string, unknown> = {}) => ({
  fundTaxQuarterId: quarterId, managedFundId: fundId, fundIrdNumber: "049091850" as string | null, taxYear: 2028, quarter: 3, from: "2027-12-29",
  periodEnd: "2027-12-31", currency: "NZD", complete: true, incompleteDays: [] as string[], totalInvestmentAssetValue: 833741.18, grossIncome: 5410.03,
  deductibleExpenses: 910.03, netIncome: 4500, combinedIncome: 4500, taxableIncome: 4500, taxableLoss: 0, incomeNotAttributed: 0, unattributedAmount: 0,
  incomeOfExitedInvestors: 840, totalIncomeToAttribute: 4500, totalLossToAttribute: 0,
  attributed: { zero: { income: 1206, loss: 0 }, low: { income: 549, loss: 0 }, mid: { income: 915, loss: 0 }, top: { income: 1830, loss: 0 } },
  taxLiability: 120.53, exitedInvestorsTaxPayment: 0, netTaxLiability: 120.53, foreignTaxCredit: 357.65, imputationCredit: 252, taxPayable: 120.53,
  returnDueOn: "2028-01-31", ...overrides,
});

/** fund-tax-statements R25: the exit notice of a line, by its status. */
export const withNotice = (status: string) => ({ documents: { exitNotice: { executionId: `x-${status}`, status } } });

/** fund-tax-statements R49: the tax summary of an Account, with the tax lines it sums, oldest first. */
export const accountTaxSummary = (overrides: Record<string, unknown> = {}) => ({
  ...taxSummary(), lines: [accountTaxLine(), accountTaxLine({ id: "l-4", quarter: 4, from: "2028-01-01", to: "2028-03-31" })], ...overrides,
});
