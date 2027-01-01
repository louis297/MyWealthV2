import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

export type ReportCatalogItem = {
  id: string;
  code: string;
  name: string;
  /** C7: `manual`, `scheduled`, `event`. */
  allowedTriggers: string[];
};

export type ReportExecution = {
  id: string;
  reportId: string;
  /** names-not-ids S3. */
  reportName: string;
  status: string;
  created: string;
  parameters?: Record<string, unknown>;
};

/** closed-tax-year R4: the close date on the tax year read; the portal reads nothing else of the answer (C60). */
export type CustomerTaxYearCloseDate = {
  closedThrough: string | null;
};

export const reportsApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getReports: builder.query<ReportCatalogItem[], void>({
      query: () => "/reports?scope=Customer",
      providesTags: ["Report"],
    }),
    requestReport: builder.mutation<{ id: string }, { reportId: string; parameters: Record<string, unknown> }>({
      query: (body) => ({
        url: "/reports/request",
        method: "POST",
        body,
      }),
      invalidatesTags: ["Report"],
    }),
    /** With no `triggerKind` the server leaves off every execution that an event made (trade-confirmation R26). */
    getExecutions: builder.query<PagedList<ReportExecution>, { page: number; reportId?: string; triggerKind?: "Event" }>({
      query: ({ page, reportId, triggerKind }) => {
        const params = new URLSearchParams();
        params.set("scope", "Customer");
        params.set("page", String(page));
        params.set("pageSize", "20");
        if (reportId) {
          params.set("reportId", reportId);
        }
        if (triggerKind) {
          params.set("triggerKind", triggerKind);
        }
        return `/reports/executions?${params.toString()}`;
      },
      providesTags: ["Report"],
    }),
    getExecution: builder.query<ReportExecution, string>({
      query: (id) => `/reports/executions/${id}`,
    }),
    // C60: the tax year read of the Customer themselves, for its close date. No tag: a report does not ask it again.
    getCustomerTaxYear: builder.query<CustomerTaxYearCloseDate, { customerId: string; taxYear: number }>({
      query: ({ customerId, taxYear }) => `/users/customers/${customerId}/tax-years/${taxYear}`,
    }),
  }),
});

export const {
  useGetReportsQuery,
  useRequestReportMutation,
  useGetExecutionsQuery,
  useGetExecutionQuery,
  useGetCustomerTaxYearQuery,
} = reportsApi;
