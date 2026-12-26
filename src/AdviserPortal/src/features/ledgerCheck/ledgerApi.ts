import type { FundOfRecord } from "@/features/managedFunds/fundOfRecord";
import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

/** ledger-check R25: an Account as the check names it. */
export type LedgerAccountRef = FundOfRecord & { id: string; name: string; customerId: string | null; custodyMode: string; currency: string };

/** ledger-check R25: an Instrument as the check names it. */
export type LedgerInstrumentRef = { id: string; symbol: string; name: string; quoteCurrency: string };

/** A quantity and a cost; the cost of a walk is `null` after a fault. */
export type LedgerFigure = { quantity: number; cost: number | null };

export type LedgerWalkFault = { kind: string; sequence: number; transactionId: string; bookedAt: string };

export type LedgerWalkStep = {
  sequence: number;
  transactionId: string;
  bookedAt: string;
  type: string;
  releases: boolean;
  quantity: number;
  cost: number;
  expectedCost: number | null;
  differs: boolean;
  quantityAfter: number;
  costAfter: number | null;
};

export type LedgerCheckHolding = {
  account: LedgerAccountRef;
  instrument: LedgerInstrumentRef;
  status: "CostDiffers" | "Fault" | "Agrees" | string;
  legs: LedgerFigure;
  projection: LedgerFigure | null;
  projectionAgrees: boolean;
  walk: LedgerFigure;
  costDifference: number | null;
  differingLegs: number;
  leftOutLegs: number;
  fault: LedgerWalkFault | null;
  steps: LedgerWalkStep[];
};

export type LedgerCashStep = { transactionId: string; bookedAt: string; type: string; amount: number; balanceAfter: number };

export type LedgerCheckAccount = { account: LedgerAccountRef; balance: number; firstBelowZero: LedgerCashStep };

/** fund-units R19: an Account whose units on the register of a fund are not the units it holds. */
export type LedgerCheckUnitRegister = {
  managedFund: { id: string; name: string };
  instrument: { id: string; symbol: string };
  account: LedgerAccountRef;
  registerUnits: number;
  holdingQuantity: number;
  difference: number;
};

/** ledger-check §8.1: the item of `GET /tenants/{tenantId}/ledger-check`. */
export type LedgerCheck = {
  tenantId: string;
  accountId: string | null;
  ledgerReadAt: string;
  checked: { holdings: number; accounts: number; unitRegisters: number };
  agrees: boolean;
  holdings: LedgerCheckHolding[];
  accounts: LedgerCheckAccount[];
  unitRegisters: LedgerCheckUnitRegister[];
};

/** ledger-replay R37: an item of `GET /ledger-replays`. */
export type LedgerReplay = {
  id: string;
  tenantId: string;
  account: LedgerAccountRef;
  instrument: LedgerInstrumentRef;
  cause: "Repair" | "Entry" | "Reversal" | string;
  causeTransactionId: string | null;
  replayedAt: string;
  ranBy: { id: string; name: string } | null;
  quantity: number;
  costCurrency: string;
  costBefore: number;
  costAfter: number;
  projectionBefore: LedgerFigure | null;
  restatedLegs: number;
};

export type LedgerReplayLeg = {
  transactionId: string;
  bookedAt: string;
  type: string;
  quantity: number;
  costBefore: number;
  costAfter: number;
};

/** ledger-replay R38: one record with its restated legs. */
export type LedgerReplayItem = LedgerReplay & { legs: LedgerReplayLeg[] };

export type LedgerReplaysArgs = { page: number; accountId?: string; instrumentId?: string };

export const ledgerReplaysPageSize = 20;

/** The path of the records list. It never has `tenantId` (tenant-admin-ledger-reads R9). */
export function ledgerReplaysPath({ page, accountId, instrumentId }: LedgerReplaysArgs) {
  const query = new URLSearchParams();
  if (accountId) {
    query.set("accountId", accountId);
  }
  if (instrumentId) {
    query.set("instrumentId", instrumentId);
  }
  query.set("page", String(page));
  query.set("pageSize", String(ledgerReplaysPageSize));
  return `/ledger-replays?${query.toString()}`;
}

export const ledgerApi = api.injectEndpoints({
  endpoints: (builder) => ({
    // adviser-portal-ledger-check LC3: every open of the page is a new read; no answer is kept.
    getLedgerCheck: builder.query<LedgerCheck, { tenantId: string; accountId?: string }>({
      query: ({ tenantId, accountId }) =>
        accountId
          ? `/tenants/${tenantId}/ledger-check?accountId=${encodeURIComponent(accountId)}`
          : `/tenants/${tenantId}/ledger-check`,
      keepUnusedDataFor: 0,
    }),
    getLedgerReplays: builder.query<PagedList<LedgerReplay>, LedgerReplaysArgs>({
      query: (args) => ledgerReplaysPath(args),
    }),
    getLedgerReplay: builder.query<LedgerReplayItem, string>({
      query: (id) => `/ledger-replays/${id}`,
    }),
  }),
});

export const { useGetLedgerCheckQuery, useGetLedgerReplaysQuery, useGetLedgerReplayQuery } = ledgerApi;
