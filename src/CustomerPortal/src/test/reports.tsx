import type { ReportCatalogItem, ReportExecution } from "@/features/reports/reportsApi";
import { adviceWorld, me, renderAdvice } from "@/test/advice";
import { atRestAfter, pdf } from "@/test/units";

// The Reports page of a Customer whose firm has a managed fund, for the tests of customer-portal-fund-tax.

const report = (id: string, code: string, name: string, allowedTriggers = ["manual"]): ReportCatalogItem => ({ id, code, name, allowedTriggers });

export const fifReport = report("7d2f6b48-1a9c-4e35-a7d0-5c8e3b1f9a44", "customer-fif", "FIF Report");
export const fundTaxStatement = report("431c6a98-275f-4e9a-960e-dafd251fc316", "customer-fund-tax-statement", "Fund Tax Statement");
export const pricingErrorNotice = report("70938645-6afd-4381-b5cb-5844f6a2d5b5", "customer-pricing-error-notice", "Pricing Error Notice", ["event"]);
export const fundExitNotice = report("31083fa9-e73d-4366-bdb1-1bf4709e8575", "customer-fund-exit-notice", "Fund Exit Notice", ["event"]);
export const tradeConfirmation = report("6e1b4c83-7a2f-4d96-a5c8-0b3e9f7d1a88", "customer-trade-confirmation", "Trade Confirmation", ["event"]);

/** An execution of a report, as the server lists it. */
export const run = (of: ReportCatalogItem, overrides: Partial<ReportExecution> = {}) => ({
  id: `run-${of.code}`,
  reportId: of.id,
  reportName: of.name,
  status: "Succeeded",
  created: "2028-04-05T20:30:00Z",
  parameters: { customerId: me.id },
  ...overrides,
});

type ReportsWorld = {
  reports: ReportCatalogItem[];
  /** The executions that a person asked for, which History lists. */
  history: ReportExecution[];
  /** The executions made by an event, by the id of their report. */
  events: Record<string, ReportExecution[] | (() => Response)>;
  /** The answer of `POST /reports/request`. */
  request: () => Response;
  /** The execution that was asked for, when it is read. */
  asked: ReportExecution;
  closedThrough: string | null;
};

const paged = (items: unknown[]) => Response.json({ items, page: 1, pageSize: 20, totalCount: items.length });

/** The Reports page, whose reads give a world. */
export async function renderReports(world: Partial<ReportsWorld> = {}) {
  const { reports, history, events, request, asked, closedThrough }: ReportsWorld = {
    reports: [fifReport, fundTaxStatement, tradeConfirmation],
    history: [],
    events: {},
    request: () => Response.json({ id: "run-asked" }, { status: 202 }),
    asked: run(fundTaxStatement, { id: "run-asked" }),
    closedThrough: null,
    ...world,
  };
  const everyRun = [...history, ...Object.values(events).flatMap((answer) => (typeof answer === "function" ? [] : answer)), asked];
  const bodies: unknown[] = [];
  const { store } = renderAdvice("/reports", adviceWorld(), {
    "/reports": () => Response.json(reports),
    "/reports/request": (sent) => {
      void sent.json().then((body: unknown) => bodies.push(body));
      return request();
    },
    "/reports/executions": (sent) => {
      const query = new URL(sent.url).searchParams;
      // As the server: with no trigger kind, no execution made by an event (trade-confirmation R26).
      if (query.get("triggerKind") !== "Event") {
        return paged(history);
      }
      const answer = events[query.get("reportId") ?? ""] ?? [];
      return typeof answer === "function" ? answer() : paged(answer);
    },
    "/reports/executions/run-asked": () => Response.json(asked),
    ...Object.fromEntries(everyRun.map(({ id }) => [`/reports/executions/${id}/download`, pdf])),
    ...Object.fromEntries([2024, 2025, 2026, 2027, 2028].map((year) => [
      `/users/customers/${me.id}/tax-years/${year}`,
      () => Response.json({ customerId: me.id, taxYear: year, closedThrough }),
    ])),
  });
  await atRestAfter(store, "getReports");
  return { bodies, atRest: () => atRestAfter(store, "getReports") };
}
