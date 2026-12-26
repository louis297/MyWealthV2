import { json } from "@/test/fees";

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
