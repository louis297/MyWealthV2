import { within } from "@testing-library/react";
import { expect } from "vitest";
import { managedFundRoutes } from "@/features/managedFunds/managedFundRoutes";
import type { CurrentUser } from "@/features/session/sessionSlice";
import { feeUser, type Handler, json, renderFees, stubBrowser } from "@/test/fees";

/** The fund that the tests of a row of a managed fund read (adviser-portal-managed-funds FU33 to FU41). */
export const fundId = "f0f0f0f0-0000-0000-0000-000000000001";
export const fundName = "Example Balanced Fund";

/** managed-funds R33: the two fields that name the fund on a bank, custodian or ledger record. */
export const ofFund = { managedFundId: fundId, managedFundName: fundName };

export const fundAccountId = "fafafafa-0000-0000-0000-000000000001";
export const otherFundAccountId = "fafafafa-0000-0000-0000-000000000002";

/** managed-funds R14: an account of the fund, as `GET /accounts/{id}` has it. It has no Customer. */
export function fundAccount(overrides: Record<string, unknown> = {}) {
  return {
    id: fundAccountId,
    tenantId: "22222222-2222-2222-2222-222222222222",
    customerId: null,
    customerName: null,
    ...ofFund,
    name: "Example Balanced Fund NZD",
    type: "Brokerage",
    custodyMode: "Custodial",
    currency: "NZD",
    depositReference: "FUNDREF01",
    cashBalance: 1000,
    reservedCash: 0,
    availableCash: 1000,
    unsettledCash: 0,
    withdrawableCash: 1000,
    accruedInterest: 0,
    unpaidAdvisoryFee: 0,
    status: "Open",
    isActive: true,
    closure: null,
    valuedThrough: "2026-12-24",
    rowVersion: "AAAA",
    ...overrides,
  };
}

/** managed-funds R8, fund-units R41: the unit of the fund. */
export const unit = {
  instrumentId: "d0d0d0d0-0000-0000-0000-000000000001",
  symbol: "EXBF",
  launchPrice: 1,
  pricedThrough: "2026-12-24",
  heldDate: null as string | null,
  lastPrice: { date: "2026-12-24", price: 1.0432 } as { date: string; price: number } | null,
  unitsOnIssue: 1250000.5,
  dealtThrough: "2026-12-24",
  waitingInstructions: 0,
  openPricingErrors: 0,
};

/** managed-funds R8: the fund read by itself. */
export function fund(overrides: Record<string, unknown> = {}) {
  return {
    id: fundId,
    tenantId: "22222222-2222-2222-2222-222222222222",
    name: fundName,
    baseCurrency: "NZD",
    startDate: "2026-09-01",
    supervisorName: "Example Supervisors Limited",
    custodianName: "Example Custody Nominees Limited",
    status: "Open",
    isActive: true,
    valuedThrough: "2026-12-24",
    unit,
    managementFee: { ratePercent: 1, effectiveFrom: "2026-09-01" },
    openFundChargePayments: 0,
    multiRatePieFrom: null as string | null,
    incomeThrough: null as string | null,
    attributedThrough: null as string | null,
    openFundTaxQuarters: 0,
    multiRatePieTo: null as string | null,
    targetInvestmentMix: null as unknown[] | null,
    latestFundUpdate: null as string | null,
    limitsCheckedThrough: null as string | null,
    openLimitBreaches: 0,
    unassessedLimitBreaches: 0,
    pieRequirements: null as { quarterEnd: string; state: string } | null,
    accounts: [
      { id: fundAccountId, currency: "NZD", name: "Example Balanced Fund NZD", status: "Open" },
      { id: otherFundAccountId, currency: "USD", name: "Example Balanced Fund USD", status: "Open" },
    ],
    bankAccounts: [
      { id: "b0b0b0b0-0000-0000-0000-000000000001", currency: "NZD", bankName: "Simulator Bank", accountName: fundName, accountNumber: "SIM-FUND-NZD", isActive: true },
      { id: "b0b0b0b0-0000-0000-0000-000000000002", currency: "USD", bankName: "Simulator Bank", accountName: fundName, accountNumber: "SIM-FUND-USD", isActive: true },
    ],
    safekeepingAccounts: [
      { id: "50505050-0000-0000-0000-000000000001", currency: "NZD", custodianName: "Simulator Custody", accountName: fundName, accountNumber: "SIM-FUND-CUSTODY-NZD", isActive: true },
    ],
    rowVersion: "AAAF",
    ...overrides,
  };
}

export const page = (items: unknown[], totalCount = items.length) => json({ items, page: 1, pageSize: 20, totalCount });

export const pathOf = (request: Request) => new URL(request.url).pathname.replace(/^\/api/, "");

export const forbidden = { path: "/forbidden", element: <p>Forbidden page</p> };

/** The base of the calls and of the routes of the fund. */
export const F = `/managed-funds/${fundId}`;

type Answers = Record<string, unknown | ((request: Request) => Response | Promise<Response>)>;

/**
 * The reads of the fund; `answers` adds to them or replaces them, by "METHOD /path" or by "/path" for a GET. A value is sent as
 * JSON; a function gives the answer itself.
 */
export function fundReads(answers: Answers = {}): Handler {
  const world: Answers = {
    [F]: fund(),
    [`${F}/valuations`]: page([]),
    [`${F}/unit-prices`]: page([]),
    ...answers,
  };
  return (request) => {
    const key = `${request.method} ${pathOf(request)}`;
    const answer = world[key] ?? (request.method === "GET" ? world[pathOf(request)] : undefined);
    if (typeof answer === "function") {
      return (answer as (request: Request) => Response | Promise<Response>)(request);
    }
    return answer instanceof Response ? answer.clone() : answer === undefined ? undefined : json(answer);
  };
}

/** Renders the pages of a fund at `path` (`F` and what follows it), with the reads of the fund answered. */
export function renderFund(path: string, answers: Answers = {}, me: CurrentUser = feeUser()) {
  stubBrowser(path);
  return renderFees(me, [managedFundRoutes, forbidden], path, fundReads(answers));
}

export const noContent = () => new Response(null, { status: 204 });

/** The query of each call to `path`, in the order they were sent. */
export const queriesTo = (requests: Request[], path: string) =>
  requests.filter((request) => pathOf(request) === path).map((request) => Object.fromEntries(new URL(request.url).searchParams));

/** The body of the only call of `method` to `path`. */
export async function sentTo(requests: Request[], method: string, path: string) {
  const calls = requests.filter((request) => request.method === method && pathOf(request) === path);
  expect(calls).toHaveLength(1);
  return JSON.parse(await calls[0].clone().text());
}

/** The texts of the cells of each row of a table, the header first. */
export const tableRows = (table: HTMLElement) =>
  within(table).getAllByRole("row").map((row) => [...row.querySelectorAll("th,td")].map((cell) => cell.textContent));

export const requestsOf = (requests: Request[], method: string, path: string) =>
  requests.filter((request) => request.method === method && pathOf(request) === path);

/** fund-valuation R25: a stored day of the fund as the list has it. */
export const valuation = (overrides: Record<string, unknown> = {}) => ({
  date: "2026-12-24", baseCurrency: "NZD", assets: 1310250.52, liabilities: 6250, netAssetValue: 1304000.52, complete: true, incompleteLines: 0,
  ...overrides,
});

/** fund-units R42: a unit price record as the list has it. */
export const unitPrice = (overrides: Record<string, unknown> = {}) => ({
  date: "2026-12-23", status: "Published", basis: "NetAssetValue", currency: "NZD", price: 1.0432, workedOutPrice: 1.0432, netAssetValue: 1304000.52,
  unitsOnIssue: 1250000.5, movePercent: 0.31, holdReasons: [] as string[], pricingError: null, ...overrides,
});

/** fund-units R43: the record of one day. Its price has 5 decimals, so that a page that ignores `priceDecimals` shows it. */
export const unitPriceRecord = (overrides: Record<string, unknown> = {}) => ({
  ...unitPrice(), managedFundId: fundId, priceDecimals: 5, valuationComplete: true, previous: { date: "2026-12-22", price: 1.04 }, priceMoveLimitPercent: 5,
  allowed: [] as string[], statedValue: null, publishedAt: "2026-12-25T13:03:01Z", decision: null, runId: "r", workedOutAt: "2026-12-25T13:03:00Z",
  rowVersion: "AAAP", ...overrides,
});

/** fund-units R46: the first row of pricing settings of the fund, with the starting values. */
export const settingsRow = (overrides: Record<string, unknown> = {}) => ({
  id: "s-0", effectiveFrom: null, pricingWeekdays: ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday"], priceDecimals: 4, unitDecimals: 4,
  priceMoveLimitPercent: 5, cutOffTime: "02:00", minimumApplicationAmount: 0, minimumHoldingUnits: 0, pricingErrorThresholdPercent: 0.3,
  minimumCompensationAmount: 0, state: "InEffect", rowVersion: "AAAS",
  ...overrides,
});

/** adviser-portal-fund-pricing-errors PE27: the list of the Open funds, one for each number of open pricing errors and one with no
 * unit. */
export function fundsWithOpenErrors(...open: number[]) {
  const items = [...open.map((openPricingErrors, index) => fund({ id: `errors-${index}`, unit: { ...unit, openPricingErrors } })), fund({ id: "no-unit", unit: null })];
  return { items, page: 1, pageSize: 100, totalCount: items.length };
}

/** adviser-portal-managed-funds FU2: the list of the Open funds, `held` of them with a held price, one priced and one with no unit. */
export function fundsWithHeldPrices(held: number) {
  const items = [
    ...Array.from({ length: held }, (_, index) => fund({ id: `held-${index}`, unit: { ...unit, heldDate: "2026-12-23" } })),
    fund(),
    fund({ id: "no-unit", unit: null }),
  ];
  return { items, page: 1, pageSize: 100, totalCount: items.length };
}

/** adviser-portal-fund-tax FT24: the list of the Open funds, one for each number of open fund tax quarters, the first with a held price. */
export function fundsWithOpenQuarters(...open: number[]) {
  const items = open.map((openFundTaxQuarters, index) =>
    fund({ id: `quarters-${index}`, openFundTaxQuarters, unit: index === 0 ? { ...unit, heldDate: "2026-12-23", openPricingErrors: 3 } : null }));
  return { items, page: 1, pageSize: 100, totalCount: items.length };
}

/** adviser-portal-fund-limits FL2: the list of the Open funds, one for each number of limit breaches that nobody assessed. Each fund has one
 * open breach more, which is assessed. */
export function fundsToAssess(...toAssess: number[]) {
  const items = toAssess.map((count, index) => fund({ id: `assess-${index}`, unassessedLimitBreaches: count, openLimitBreaches: count + 1 }));
  return { items, page: 1, pageSize: 100, totalCount: items.length };
}
