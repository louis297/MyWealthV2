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
};

/** report-batches R32: a report that takes a batch, and whether it is on for the Customer. */
export type CustomerAutomaticReport = {
  reportId: string;
  reportName: string;
  enabled: boolean;
  chosen: boolean;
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
      { scope: ReportScope; page: number; reportId?: string; customerId?: string }
    >({
      query: ({ scope, page, reportId, customerId }) => {
        const params = new URLSearchParams();
        params.set("scope", scope);
        params.set("page", String(page));
        params.set("pageSize", "20");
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
    getReportSchedules: builder.query<ReportSchedule[], { scope: ReportScope; customerId?: string }>({
      // reports R18: the schedules of one Customer, on the customer page.
      query: ({ scope, customerId }) =>
        `/reports/schedules?scope=${encodeURIComponent(scope)}${customerId ? `&customerId=${encodeURIComponent(customerId)}` : ""}`,
      providesTags: ["Report"],
    }),
    createReportSchedule: builder.mutation<
      { id: string },
      { reportId: string; parameters: ReportParameters; cron: string; isActive: boolean }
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
  useGetCustomerAutomaticReportsQuery,
  useSetCustomerAutomaticReportMutation,
} = reportsApi;
