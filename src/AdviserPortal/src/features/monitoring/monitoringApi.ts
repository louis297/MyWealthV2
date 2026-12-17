import { customerPath, type PersonRef } from "@/features/dueDiligence/dueDiligenceApi";
import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

/** account-monitoring §8.1: how an alert was closed. */
export type AlertClosing = { outcome: string; by: PersonRef; at: string; note: string };

/** account-monitoring §8.1: an alert item, of the list and of the read of one. `detail` is the fact by rule. */
export type MonitoringAlert = {
  id: string;
  customer: PersonRef;
  accountId: string | null;
  rule: string;
  status: string;
  raisedAt: string;
  raisedBy: PersonRef | null;
  note: string | null;
  subject: { kind: string; id: string } | null;
  band: string | null;
  detail: Record<string, unknown> | null;
  closed: AlertClosing | null;
  reviewReason: string | null;
  /** Left out for a caller who does not hold `suspicion-records.manage` (R28). */
  suspicionRecords?: string[];
};

/** account-monitoring §8.1: the decision of a suspicion record. */
export type SuspicionDecision = { by: PersonRef; at: string; reportedOn: string | null; reference: string | null; note: string | null };

/** account-monitoring §8.1: a suspicion record item. */
export type SuspicionRecord = {
  id: string;
  customer: PersonRef;
  formedOn: string;
  grounds: string;
  alerts: string[];
  openedBy: PersonRef;
  openedAt: string;
  status: string;
  decision: SuspicionDecision | null;
  rowVersion: string;
};

export type CurrencyAmount = { currency: string; amount: number };

/** account-monitoring R35, §8.1: the account activity of 365 days; `alerts` only for a holder. */
export type AccountActivity = {
  from: string;
  to: string;
  expectedDeposits: { amount: number; currency: string } | null;
  submission: number | null;
  deposits: { count: number; byCurrency: CurrencyAmount[]; folded: (CurrencyAmount & { complete: boolean }) | null };
  payouts: { count: number; byCurrency: CurrencyAmount[] };
  inKindTransfers: { in: number; out: number; changingOwner: number };
  payers: { name: string | null; account: string | null; deposits: number; lastOn: string }[];
  checkedThrough: string | null;
  alerts?: { open: number; closed: number };
};

export type AlertsArgs = { status?: string; rule?: string; customerId?: string; page?: number; pageSize?: number };

/** adviser-portal-account-monitoring "Calls": the list of the firm, the alerts of a Customer and the count. */
export function alertsQuery({ status, rule, customerId, page, pageSize }: AlertsArgs) {
  const parts = [
    status ? `status=${status}` : null,
    rule ? `rule=${rule}` : null,
    customerId ? `customerId=${customerId}` : null,
    page ? `page=${page}` : null,
    `pageSize=${pageSize ?? 20}`,
  ].filter((part) => part !== null);
  return `/monitoring-alerts?${parts.join("&")}`;
}

export type SuspicionRecordsArgs = { status?: string; customerId?: string; page?: number };

export type CloseAlertsBody = { alerts: string[]; outcome: string; note: string };
export type RaiseAlertBody = { customerId: string; accountId: string | null; note: string };
export type OpenSuspicionRecordBody = { customerId: string; formedOn: string; grounds: string; alerts: string[] };
export type DecideSuspicionRecordBody = {
  decision: string;
  reportedOn: string | null;
  reference: string | null;
  note: string | null;
  rowVersion: string;
};

/**
 * adviser-portal-account-monitoring AB2: the reads of a suspicion record are not kept after the page is left, and each
 * page reads again when it opens.
 */
const notKept = 0;

export const monitoringApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getMonitoringAlerts: builder.query<PagedList<MonitoringAlert>, AlertsArgs>({
      query: alertsQuery,
      providesTags: ["MonitoringAlerts"],
    }),
    getMonitoringAlert: builder.query<MonitoringAlert, string>({
      query: (id) => `/monitoring-alerts/${id}`,
      providesTags: ["MonitoringAlerts"],
    }),
    closeAlerts: builder.mutation<void, CloseAlertsBody>({
      query: (body) => ({ url: "/monitoring-alerts/close", method: "POST", body }),
      // A closing may raise a review reason (R22): the alerts, the count and the review are read again.
      invalidatesTags: ["MonitoringAlerts", "ReviewReasons", "Review", "DueDiligence", "AccountActivity"],
    }),
    raiseAlert: builder.mutation<{ id: string }, RaiseAlertBody>({
      query: (body) => ({ url: "/monitoring-alerts", method: "POST", body }),
      invalidatesTags: ["MonitoringAlerts", "AccountActivity"],
    }),
    getAccountActivity: builder.query<AccountActivity, string>({
      query: (customerId) => `${customerPath(customerId)}/account-activity`,
      providesTags: ["AccountActivity"],
    }),
    getSuspicionRecords: builder.query<PagedList<SuspicionRecord>, SuspicionRecordsArgs>({
      query: ({ status, customerId, page }) =>
        `/suspicion-records?${[status ? `status=${status}` : null, customerId ? `customerId=${customerId}` : null, `page=${page ?? 1}`, "pageSize=20"]
          .filter((part) => part !== null)
          .join("&")}`,
      providesTags: ["SuspicionRecords"],
      keepUnusedDataFor: notKept,
    }),
    getSuspicionRecord: builder.query<SuspicionRecord, string>({
      query: (id) => `/suspicion-records/${id}`,
      providesTags: ["SuspicionRecords"],
      keepUnusedDataFor: notKept,
    }),
    openSuspicionRecord: builder.mutation<{ id: string }, OpenSuspicionRecordBody>({
      query: (body) => ({ url: "/suspicion-records", method: "POST", body }),
      invalidatesTags: ["SuspicionRecords", "MonitoringAlerts"],
    }),
    decideSuspicionRecord: builder.mutation<void, { id: string; body: DecideSuspicionRecordBody }>({
      query: ({ id, body }) => ({ url: `/suspicion-records/${id}/decide`, method: "POST", body }),
      invalidatesTags: ["SuspicionRecords"],
    }),
  }),
});

export const {
  useGetMonitoringAlertsQuery,
  useGetMonitoringAlertQuery,
  useCloseAlertsMutation,
  useRaiseAlertMutation,
  useGetAccountActivityQuery,
  useGetSuspicionRecordsQuery,
  useGetSuspicionRecordQuery,
  useOpenSuspicionRecordMutation,
  useDecideSuspicionRecordMutation,
} = monitoringApi;
