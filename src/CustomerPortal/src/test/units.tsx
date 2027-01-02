import { act, waitFor } from "@testing-library/react";
import { expect, vi } from "vitest";
import type {
  Account,
  Activity,
  DealingFund,
  DealingInstruction,
  FundTaxLine,
  FundTaxSummary,
  Holding,
  ReleasedFundUpdate,
} from "@/features/accounts/accountsApi";
import type { MyTaxProfile } from "@/features/profile/profileApi";
import { accountId, adviceWorld, me, renderAdvice } from "@/test/advice";

// The account of a Customer who holds units of a managed fund, with the figures of fund-dealing §1.1 and §8.1, for the tests
// of customer-portal-fund-units, and with those of fund-tax §8.1 and fund-tax-statements §1.1 and §8.1, for the tests of
// customer-portal-fund-tax.

export const fundId = "5d0c1b7e-3a52-4f0e-9c1d-7b2e4a6f8c10";
export const unitId = "3e9b5c70-1d24-4a86-b3f7-8c0d2e6a9b41";
export const shareId = "22222222-aaaa-4000-8000-000000000001";

/** An entry of `GET /dealing-funds`. An entry carries what the server sends, also what no page shows. */
export function dealingFund(overrides: Partial<DealingFund> = {}) {
  return {
    managedFundId: fundId,
    name: "North Balanced Fund",
    baseCurrency: "NZD",
    instrumentId: unitId,
    symbol: "NBF",
    lastPrice: { date: "2027-02-16", price: 1.085 },
    latestFundUpdate: null,
    heldDate: null,
    nextPricingDay: "2027-02-19",
    nextCutOffAt: "2027-02-19T02:00:00Z",
    cutOffTime: "02:00",
    minimumApplicationAmount: 1000,
    minimumHoldingUnits: 500,
    priceDecimals: 4,
    unitDecimals: 4,
    ...overrides,
  } satisfies DealingFund & Record<string, unknown>;
}

export const unitHolding: Holding = { id: "h-unit", instrumentId: unitId, symbol: "NBF", name: "North Balanced Fund", quantity: 27654.3211 };
export const shareHolding: Holding = { id: "h-share", instrumentId: shareId, symbol: "VTI", name: "Total market fund", quantity: 12 };

/** A second fund of the firm, whose units the Customer may hold too. */
export const southFundId = "9b7f2e14-6c3d-4a58-8e90-5d1c3b7a2f64";
export const southFund = (overrides: Partial<DealingFund> = {}) =>
  dealingFund({ managedFundId: southFundId, instrumentId: "i-south", name: "South Growth Fund", symbol: "SGF.X", ...overrides });
export const southHolding: Holding = { id: "h-south", instrumentId: "i-south", symbol: "SGF.X", name: "South Growth Fund", quantity: 1500 };

/** An item of `GET /dealing-instructions`: an application of 10,000.00 NZD that waits. */
export function instruction(overrides: Partial<DealingInstruction> = {}) {
  return {
    id: "d-1",
    kind: "Application",
    status: "Waiting",
    managedFundId: fundId,
    managedFundName: "North Balanced Fund",
    symbol: "NBF",
    accountId,
    accountName: "Savings",
    customerId: me.id,
    customerName: me.name,
    currency: "NZD",
    form: null,
    requestedAmount: 10000,
    requestedUnits: null,
    pricingDay: "2027-02-17",
    cutOffAt: "2027-02-17T02:00:00Z",
    units: null,
    price: null,
    amount: null,
    enteredAt: "2027-02-16T22:30:00Z",
    settled: false,
    rejectedReason: null,
    documents: { confirmation: null },
    ...overrides,
  } satisfies DealingInstruction & Record<string, unknown>;
}

/** A redemption of 12,345.6789 units that waits. */
export const redemption = (overrides: Partial<DealingInstruction> = {}) =>
  instruction({ id: "d-2", kind: "Redemption", form: "Units", requestedAmount: null, requestedUnits: 12345.6789, ...overrides });

/** What dealing adds to an application of 10,000.00 NZD (A1 of fund-dealing §1.1). */
export const dealt = {
  status: "Dealt",
  units: 9245.5621,
  price: 1.0816,
  amount: 10000,
  settled: true,
} satisfies Partial<DealingInstruction>;

/** The Transaction of an application that was dealt: 9,245.5621 units for 10,000.00 NZD. */
export function unitIssue(deal: Partial<NonNullable<Activity["unitDealing"]>> = {}, overrides: Partial<Activity> = {}): Activity {
  return {
    id: "t-issue",
    type: "UnitIssue",
    bookedAt: "2027-02-17T13:00:41Z",
    memo: null,
    cash: [{ accountId, amount: -10000, currency: "NZD", role: "Principal" }],
    security: [{ accountId, instrumentId: unitId, symbol: "NBF", quantity: 9245.5621 }],
    source: { kind: "DealingInstruction", id: "d-1" },
    unitDealing: {
      managedFundId: fundId,
      managedFundName: "North Balanced Fund",
      dealingInstructionId: "d-1",
      pricingDay: "2027-02-15",
      unitPrice: 1.0816,
      units: 9245.5621,
      documents: { confirmation: null },
      ...deal,
    },
    ...overrides,
  };
}

/** The Transaction of a redemption that was dealt: 12,345.6789 units for 13,395.06 NZD. */
export const unitCancellation = (deal: Partial<NonNullable<Activity["unitDealing"]>> = {}, overrides: Partial<Activity> = {}) =>
  unitIssue(
    { dealingInstructionId: "d-2", pricingDay: "2027-02-16", unitPrice: 1.085, units: 12345.6789, ...deal },
    {
      id: "t-cancellation",
      type: "UnitCancellation",
      bookedAt: "2027-02-18T13:00:09Z",
      cash: [{ accountId, amount: 13395.06, currency: "NZD", role: "Principal" }],
      security: [{ accountId, instrumentId: unitId, symbol: "NBF", quantity: -12345.6789 }],
      ...overrides,
    },
  );

type PricingErrorEntry = NonNullable<Activity["pricingErrorCompensation"]>;
type FundTaxEntry = NonNullable<Activity["fundTax"]>;

/** The Transaction of units issued for a pricing error (fund-pricing-errors §1.1): 88.7397 units and no cash. */
export const pricingErrorUnits = (compensation: Partial<PricingErrorEntry> = {}, overrides: Partial<Activity> = {}) =>
  unitIssue(
    { dealingInstructionId: null, pricingDay: "2027-06-21", unitPrice: 1.0482, units: 88.7397 },
    {
      id: "t-error-units",
      bookedAt: "2027-06-23T13:00:51Z",
      memo: "Pricing error compensation",
      cash: [],
      security: [{ accountId, instrumentId: unitId, symbol: "NBF", quantity: 88.7397 }],
      source: { kind: "PricingErrorCompensation", id: "l-1" },
      pricingErrorCompensation: { managedFundName: "North Balanced Fund", documents: { notice: null }, ...compensation },
      ...overrides,
    },
  );

/** The Transaction of money paid for a pricing error: 14.65 NZD. It moves no units, so it has no unit dealing detail. */
export const pricingErrorMoney = (compensation: Partial<PricingErrorEntry> = {}, overrides: Partial<Activity> = {}) =>
  pricingErrorUnits(compensation, {
    id: "t-error-money",
    type: "UnitCompensation",
    cash: [{ accountId, amount: 14.65, currency: "NZD", role: "Principal" }],
    security: [],
    unitDealing: null,
    ...overrides,
  });

/** The Transaction of units cancelled for the tax of a quarter: that of A in fund-tax §1.1. */
export const taxCancellation = (fundTax: Partial<FundTaxEntry> = {}, overrides: Partial<Activity> = {}) =>
  unitCancellation(
    { dealingInstructionId: null, pricingDay: "2028-01-03", unitPrice: 1.042, units: 165.4511 },
    {
      id: "t-tax",
      bookedAt: "2028-01-05T13:01:16Z",
      memo: "PIE tax",
      cash: [],
      security: [{ accountId, instrumentId: unitId, symbol: "NBF", quantity: -165.4511 }],
      source: { kind: "FundTax", id: "x-1" },
      fundTax: { managedFundName: "North Balanced Fund", from: "2027-12-29", to: "2027-12-31", outcome: "UnitsCancelled", ...fundTax },
      ...overrides,
    },
  );

/** The Transaction of units issued for a tax credit: that of C in fund-tax §1.1. */
export const taxIssue = (fundTax: Partial<FundTaxEntry> = {}, overrides: Partial<Activity> = {}) =>
  unitIssue(
    { dealingInstructionId: null, pricingDay: "2028-01-03", unitPrice: 1.042, units: 40.3071 },
    {
      id: "t-tax-credit",
      bookedAt: "2028-01-05T13:01:16Z",
      memo: "PIE tax credit",
      cash: [],
      security: [{ accountId, instrumentId: unitId, symbol: "NBF", quantity: 40.3071 }],
      source: { kind: "FundTax", id: "x-2" },
      fundTax: { managedFundName: "North Balanced Fund", from: "2027-12-29", to: "2027-12-31", outcome: "UnitsIssued", ...fundTax },
      ...overrides,
    },
  );

/** The documents of a compensation whose Pricing Error Notice has a status, and the read of its file. */
export const notice = (status: string) => ({ notice: { executionId: "e-notice", status } });
export const noticeFile = "GET /reports/executions/e-notice/download";

/** The documents of a deal whose Unit Confirmation has a status, and the read of its file. */
export const confirmation = (status: string) => ({ confirmation: { executionId: "e-unit", status } });
export const confirmationFile = "GET /reports/executions/e-unit/download";

/** The tax line of B for quarter 3 of tax year 2028 (fund-tax §1.1): taxed at 17.5 %, with more credits than tax. A line carries what
 * the server sends; the credits that no page shows have figures of their own here, so that a test can tell them apart. */
export function taxLine(overrides: Partial<FundTaxLine> = {}) {
  return {
    id: "x-q3",
    accountId,
    accountName: "Savings",
    customerId: me.id,
    customerName: me.name,
    managedFundId: fundId,
    managedFundName: "North Balanced Fund",
    symbol: "NBF",
    taxYear: 2028,
    quarter: 3,
    from: "2027-12-29",
    to: "2027-12-31",
    attributedAmount: 915,
    ratePercent: 17.5,
    rateBasis: "Notified",
    investorRateNoticeId: "n-1",
    tax: 160.13,
    foreignTaxCredits: 101.11,
    foreignTaxCreditsBroughtForward: 2.22,
    foreignTaxCreditsUsed: 100,
    foreignTaxCreditsCarriedForward: 3.33,
    foreignTaxCreditsForfeited: 4.44,
    imputationCredits: 70,
    imputationCreditsUsed: 70,
    netTax: -9.87,
    outcome: "UnitsIssued",
    appliedRatePercent: 17.5,
    price: 1.042,
    heldBefore: 200000,
    units: 9.4721,
    amount: -9.87,
    transactionId: "t-q3",
    appliedAt: "2028-01-05T13:01:16Z",
    documents: { exitNotice: null },
    ...overrides,
  } satisfies FundTaxLine & Record<string, unknown>;
}

/** The tax line of B for quarter 4 (fund-tax-statements §1.1): taxed at 28 %, the rate told in February. */
export const secondTaxLine = (overrides: Partial<FundTaxLine> = {}) =>
  taxLine({
    id: "x-q4",
    from: "2028-01-01",
    to: "2028-03-31",
    attributedAmount: 2000.38395627,
    ratePercent: 28,
    tax: 560.11,
    foreignTaxCreditsUsed: 250.05,
    imputationCreditsUsed: 150.03,
    netTax: 160.03,
    outcome: "UnitsCancelled",
    price: 1.05,
    units: 152.4096,
    amount: 160.03,
    ...overrides,
  });

/** The tax summary of B for tax year 2028 (fund-tax-statements §8.1), final, with its two lines. */
export function taxSummary(overrides: Partial<FundTaxSummary> = {}) {
  return {
    managedFundId: fundId,
    managedFundName: "North Balanced Fund",
    symbol: "NBF",
    accountId,
    accountName: "Savings",
    customerId: me.id,
    customerName: me.name,
    taxYear: 2028,
    certificateReference: "J8N3R5TWD-2028",
    through: "2028-03-31",
    final: true,
    attributedIncome: 2915.38,
    grossTax: 720.24,
    foreignTaxCreditsUsed: 350.05,
    imputationCreditsUsed: 220.03,
    creditsUsed: 570.08,
    netTax: 150.16,
    foreignTaxCreditsNotUsed: 0,
    zeroRatedIncome: 0,
    zeroRatedForeignTaxCredits: 0,
    zeroRatedImputationCredits: 0,
    exitPayment: 0,
    unitsCancelled: 152.4096,
    unitsIssued: 9.4721,
    rateAtYearEnd: 28,
    rateChanged: true,
    byRate: [
      { ratePercent: 17.5, attributedIncome: 915, grossTax: 160.13, creditsUsed: 170, netTax: -9.87 },
      { ratePercent: 28, attributedIncome: 2000.38, grossTax: 560.11, creditsUsed: 400.08, netTax: 160.03 },
    ],
    lowerRates: { attributedIncome: 915, netTax: -9.87, creditsAttributed: 173.33 },
    lines: [taxLine(), secondTaxLine()],
    ...overrides,
  } satisfies FundTaxSummary & Record<string, unknown>;
}

/** The answer of `GET /users/me/tax-profile`: that of C in fund-tax §8.1, with a stored IRD number. */
export function taxProfile(overrides: Partial<MyTaxProfile> = {}) {
  return {
    taxResidency: "NewZealand",
    irdNumberHeld: true,
    irdNumber: { masked: "****1981", storedBy: null, storedAt: "2027-12-20T02:10:00Z" } as MyTaxProfile["irdNumber"],
    rwtRatePercent: 17.5,
    rwtRates: [10.5, 17.5, 30, 33, 39],
    withholding: { kind: "Rwt", ratePercent: 17.5, basis: "Elected" },
    investorRate: { ratePercent: 10.5, notifiedOn: "2027-12-30" } as MyTaxProfile["investorRate"],
    investorRates: [10.5, 17.5, 28],
    fundTaxRate: { ratePercent: 10.5, basis: "Notified" },
    updatedBy: null,
    updatedAt: "2027-12-20T02:09:00Z",
    rowVersion: "AAAAAAAAB9E=",
    ...overrides,
  } satisfies MyTaxProfile & Record<string, unknown>;
}

type Answer<T> = T[] | (() => Response);

export type UnitWorld = {
  account: Partial<Account>;
  cash: Record<string, number>;
  holdings: Holding[];
  funds: Answer<DealingFund>;
  instructions: Answer<DealingInstruction>;
  /** The rows of the one page, or the answer of each page by its number. */
  activity: Activity[] | ((page: number) => Response);
  /** The answer of the read of the fund updates of each fund, by the id of the fund. */
  fundUpdates: Record<string, Answer<ReleasedFundUpdate>>;
  fundTax: Answer<FundTaxSummary>;
};

function list<T>(answer: Answer<T>) {
  return () => (typeof answer === "function" ? answer() : Response.json({ items: answer, page: 1, pageSize: 100, totalCount: answer.length }));
}

export const pdf = () => new Response("%PDF", { headers: { "Content-Type": "application/pdf" } });

/** Lets a page save a file in jsdom: gives the names of the files it saved, in order. */
export function savedFiles() {
  const names: string[] = [];
  Object.defineProperty(URL, "createObjectURL", { configurable: true, value: vi.fn((_blob: Blob) => "blob:document") });
  Object.defineProperty(URL, "revokeObjectURL", { configurable: true, value: vi.fn() });
  vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(function (this: HTMLAnchorElement) {
    names.push(this.download);
  });
  return names;
}

/** Every call the page sent, as "GET /path?query". */
export const sent = () =>
  vi.mocked(fetch).mock.calls.map(([input, init]) => {
    const request = input instanceof Request ? input : new Request(new URL(String(input), "http://localhost:3000"), init);
    const url = new URL(request.url);
    return `${request.method} ${url.pathname.replace(/^\/api/, "")}${url.search}`;
  });

/** Until the store has read `endpoint`, no read is under way, and the page has drawn the answers and asked for nothing more: then a
 * test can say what the page does not show. The store tells the page of an answer in the next frame. */
export async function atRestAfter(store: ReturnType<typeof renderAdvice>["store"], endpoint: string) {
  const reads = () => Object.values(store.getState().api.queries);
  let known = -1;
  while (known !== reads().length) {
    await waitFor(() => {
      expect(reads().some((read) => read?.endpointName === endpoint)).toBe(true);
      expect(reads().filter((read) => read?.status === "pending")).toEqual([]);
    });
    known = reads().length;
    await act(() => new Promise<void>((resolve) => requestAnimationFrame(() => resolve())));
  }
}

/** The Profile page of a Customer with a tax profile, whose firm has some funds. */
export async function renderTaxDetails(profile: Partial<MyTaxProfile> = {}, funds: Answer<DealingFund> = [dealingFund()]) {
  const { store } = renderAdvice("/profile", adviceWorld(), {
    "/users/me/tax-profile": () => Response.json(taxProfile(profile)),
    "/dealing-funds": list(funds),
  });
  await atRestAfter(store, "getMyTaxProfile");
}

/** The page of the account, whose reads give a world. */
export function renderUnits(world: Partial<UnitWorld> = {}) {
  const { account, cash, holdings, funds, instructions, activity, fundUpdates, fundTax }: UnitWorld = {
    account: {},
    cash: {},
    holdings: [unitHolding],
    funds: [dealingFund()],
    instructions: [],
    activity: [],
    fundUpdates: {},
    fundTax: [],
    ...world,
  };
  const { store, router } = renderAdvice(
    `/accounts/${accountId}`,
    adviceWorld({ account: { ...adviceWorld().account, ...account } }),
    {
      [`/accounts/${accountId}/cash-balance`]: () => Response.json({ accountId, currency: "NZD", cashBalance: 100, ...cash }),
      [`/accounts/${accountId}/holdings`]: list(holdings),
      [`/accounts/${accountId}/fund-tax-summaries`]: list(fundTax),
      "/dealing-funds": list(funds),
      "/dealing-instructions": list(instructions),
      "/transactions": typeof activity === "function"
        ? (request) => activity(Number(new URL(request.url).searchParams.get("page")))
        : list(activity),
      ...Object.fromEntries(Object.entries(fundUpdates).map(([id, answer]) => [`/dealing-funds/${id}/fund-updates`, list(answer)])),
      [`/dealing-funds/${fundId}/fund-updates/2027-12-31/download`]: pdf,
      [`/dealing-funds/${southFundId}/fund-updates/2027-12-31/download`]: pdf,
      "/reports/executions/e-unit/download": pdf,
      "/reports/executions/e-notice/download": pdf,
      "/reports/executions/e-exit/download": pdf,
    },
  );

  return { sent, router, atRest: () => atRestAfter(store, "getHoldings") };
}
