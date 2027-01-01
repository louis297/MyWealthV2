import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

export type ReportScope = "Customer" | "Book" | "Tenant";

export type ReportParameters = Record<string, unknown>;

export type ReportSchedule = {
  id: string;
  reportId: string;
  /** names-not-ids S3: the name of the report as stored at the read, granted or active or not. */
  reportName: string;
  parameters: ReportParameters;
  cron: string;
  isActive: boolean;
  rowVersion: string;
  /** report-batches R20: a schedule for every Customer. */
  everyCustomer?: boolean;
};

export type ReportExecution = {
  id: string;
  reportId: string;
  /** names-not-ids S3: the name of the report as stored at the read, granted or active or not. */
  reportName: string;
  status: string;
  triggerKind: string;
  created: string;
  parameters: ReportParameters;
  asOf?: string | null;
};

export type ReportCatalogItem = {
  id: string;
  code: string;
  name: string;
  function: string;
  scope: string;
  allowedTriggers: string[];
  /** report-batches R4: the report takes a batch and a schedule for every Customer. */
  everyCustomer?: boolean;
};

/** report-batches R11, R23: a batch, with its status and its counts read from its executions. */
export type ReportBatch = {
  id: string;
  reportId: string;
  reportName: string;
  parameters: ReportParameters;
  triggerKind: string;
  triggeredBy: { id: string; name: string } | null;
  scheduleId: string | null;
  created: string;
  startedAt: string | null;
  status: string;
  customers: number;
  queued: number;
  running: number;
  succeeded: number;
  failed: number;
};

/** report-batches R25: one Customer of a batch and the execution its item names. */
export type ReportBatchItem = {
  customerId: string;
  customerName: string;
  executionId: string;
  status: string;
  failureKind: string | null;
  failureReason: string | null;
};

/** report-batches R32: a report that takes a batch, and whether it is on for the Customer. */
export type CustomerAutomaticReport = {
  reportId: string;
  reportName: string;
  enabled: boolean;
  chosen: boolean;
};

/** trade-confirmation R25: the newest execution of one document of a fill, and its status. */
export type TradeDocument = {
  executionId: string;
  status: string;
};

/** trade-confirmation R25: the confirmation and the cancellation notice of a fill; each null when there is none. */
export type TradeDocuments = {
  confirmation: TradeDocument | null;
  cancellation: TradeDocument | null;
};

export const reportsApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getReports: builder.query<ReportCatalogItem[], { scope: ReportScope }>({
      query: ({ scope }) => `/reports?scope=${encodeURIComponent(scope)}`,
      providesTags: ["Report"],
    }),
    requestReport: builder.mutation<{ id: string }, { reportId: string; parameters: ReportParameters }>({
      query: (body) => ({
        url: "/reports/request",
        method: "POST",
        body,
      }),
      invalidatesTags: ["Report"],
    }),
    getReportExecutions: builder.query<
      PagedList<ReportExecution>,
      { scope: ReportScope; page: number; pageSize?: number; reportId?: string; customerId?: string }
    >({
      query: ({ scope, page, pageSize = 20, reportId, customerId }) => {
        const params = new URLSearchParams();
        params.set("scope", scope);
        params.set("page", String(page));
        params.set("pageSize", String(pageSize));
        if (reportId) {
          params.set("reportId", reportId);
        }
        // reports R18: the runs of one Customer, on the customer page.
        if (customerId) {
          params.set("customerId", customerId);
        }
        return `/reports/executions?${params.toString()}`;
      },
      providesTags: ["Report"],
    }),
    getReportSchedules: builder.query<ReportSchedule[], { scope: ReportScope; customerId?: string; everyCustomer?: boolean }>({
      // reports R18: the schedules of one Customer, on the customer page; report-batches R20: those for every Customer.
      query: ({ scope, customerId, everyCustomer }) =>
        `/reports/schedules?scope=${encodeURIComponent(scope)}${customerId ? `&customerId=${encodeURIComponent(customerId)}` : ""}${
          everyCustomer ? "&everyCustomer=true" : ""
        }`,
      providesTags: ["Report"],
    }),
    createReportSchedule: builder.mutation<
      { id: string },
      { reportId: string; everyCustomer?: boolean; parameters: ReportParameters; cron: string; isActive: boolean }
    >({
      query: (body) => ({
        url: "/reports/schedules",
        method: "POST",
        body,
      }),
      invalidatesTags: ["Report"],
    }),
    updateReportSchedule: builder.mutation<
      void,
      {
        id: string;
        reportId: string;
        parameters: ReportParameters;
        cron: string;
        isActive: boolean;
        rowVersion: string;
      }
    >({
      query: ({ id, ...body }) => ({
        url: `/reports/schedules/${id}`,
        method: "PUT",
        body,
      }),
      invalidatesTags: ["Report"],
    }),
    requestReportBatch: builder.mutation<{ id: string }, { reportId: string; parameters: ReportParameters }>({
      query: (body) => ({
        url: "/reports/batches",
        method: "POST",
        body,
      }),
      invalidatesTags: ["ReportBatch"],
    }),
    getReportBatches: builder.query<PagedList<ReportBatch>, { page: number; reportId?: string }>({
      query: ({ page, reportId }) => {
        const params = new URLSearchParams();
        params.set("page", String(page));
        params.set("pageSize", "20");
        if (reportId) {
          params.set("reportId", reportId);
        }
        return `/reports/batches?${params.toString()}`;
      },
      providesTags: ["ReportBatch"],
    }),
    getReportBatch: builder.query<ReportBatch, string>({
      query: (id) => `/reports/batches/${encodeURIComponent(id)}`,
      providesTags: ["ReportBatch"],
    }),
    getReportBatchItems: builder.query<PagedList<ReportBatchItem>, { id: string; page: number; status?: string }>({
      query: ({ id, page, status }) => {
        const params = new URLSearchParams();
        params.set("page", String(page));
        params.set("pageSize", "20");
        if (status) {
          params.set("status", status);
        }
        return `/reports/batches/${encodeURIComponent(id)}/items?${params.toString()}`;
      },
      providesTags: ["ReportBatch"],
    }),
    retryReportBatch: builder.mutation<void, string>({
      query: (id) => ({
        url: `/reports/batches/${encodeURIComponent(id)}/retry`,
        method: "POST",
      }),
      invalidatesTags: ["ReportBatch"],
    }),
    /** trade-confirmation R27: a failed document of a trade made again; the order and the Transaction are read again. */
    retryReportExecution: builder.mutation<{ id: string }, string>({
      query: (id) => ({
        url: `/reports/executions/${encodeURIComponent(id)}/retry`,
        method: "POST",
      }),
      // A document is on an order, on a Transaction, or on a compensation line of a pricing error of a fund.
      invalidatesTags: ["Order", "Transaction", "ManagedFund"],
    }),
    getCustomerAutomaticReports: builder.query<CustomerAutomaticReport[], string>({
      query: (customerId) => `/users/customers/${encodeURIComponent(customerId)}/automatic-reports`,
      providesTags: ["AutomaticReport"],
    }),
    setCustomerAutomaticReport: builder.mutation<void, { customerId: string; reportId: string; enabled: boolean }>({
      query: ({ customerId, reportId, enabled }) => ({
        url: `/users/customers/${encodeURIComponent(customerId)}/automatic-reports/${encodeURIComponent(reportId)}`,
        method: "PUT",
        body: { enabled },
      }),
      invalidatesTags: ["AutomaticReport"],
    }),
    disableReportSchedule: builder.mutation<void, string>({
      query: (id) => ({
        url: `/reports/schedules/${id}/disable`,
        method: "POST",
      }),
      invalidatesTags: ["Report"],
    }),
  }),
});

export const {
  useGetReportsQuery,
  useRequestReportMutation,
  useGetReportExecutionsQuery,
  useGetReportSchedulesQuery,
  useCreateReportScheduleMutation,
  useUpdateReportScheduleMutation,
  useDisableReportScheduleMutation,
  useRequestReportBatchMutation,
  useGetReportBatchesQuery,
  useGetReportBatchQuery,
  useGetReportBatchItemsQuery,
  useRetryReportBatchMutation,
  useRetryReportExecutionMutation,
  useGetCustomerAutomaticReportsQuery,
  useSetCustomerAutomaticReportMutation,
} = reportsApi;
