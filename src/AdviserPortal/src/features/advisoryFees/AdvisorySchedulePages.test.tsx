import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { AdvisoryScheduleDetailPage } from "@/features/advisoryFees/AdvisoryScheduleDetailPage";
import type { AdvisoryFeeSchedule } from "@/features/advisoryFees/advisoryFeesApi";
import { CreateAdvisorySchedulePage } from "@/features/advisoryFees/CreateAdvisorySchedulePage";
import { EditAdvisorySchedulePage } from "@/features/advisoryFees/EditAdvisorySchedulePage";
import { advisorySchedule } from "@/test/advisoryFees";
import { chooseOption } from "@/test/chooseOption";
import { adviser, feeUser, json, problem, renderFees, requestsTo, stubBrowser, type Handler } from "@/test/fees";
import { numericColumns, numericOnly } from "@/test/numeric";
import { fieldRows, formActions, notStandard } from "@/test/fieldWidths";

const id = "a0000000-0000-0000-0000-000000000001";
const createdId = "a0000000-0000-0000-0000-0000000000ff";
const inEffectMessage =
  "This schedule has reached its first day, so it can't be changed. Add a new schedule with a later date instead.";
const staleMessage = "Someone else changed this schedule. Reload to see the latest version.";

const routes = [
  { path: "/fees/advisory", element: <p>advisory schedule list</p> },
  { path: "/fees/advisory/new", element: <CreateAdvisorySchedulePage /> },
  { path: "/fees/advisory/:id", element: <AdvisoryScheduleDetailPage /> },
  { path: "/fees/advisory/:id/edit", element: <EditAdvisorySchedulePage /> },
];

/** Serves `rows` in turn on each GET of the item (the last one repeats), a preview, and `extra` first. */
function serve(rows: AdvisoryFeeSchedule[], extra: Handler = () => undefined): Handler {
  let served = 0;
  return async (request) => {
    const answer = await extra(request);
    if (answer) {
      return answer;
    }
    const url = new URL(request.url);
    if (request.method === "GET" && url.pathname === `/api/fees/advisory-schedules/${id}`) {
      const row = rows[Math.min(served, rows.length - 1)];
      served += 1;
      return json(row);
    }
    if (request.method === "POST" && url.pathname === "/api/fees/advisory-schedules/preview") {
      const body = (await request.json()) as { values: number[] };
      return json({
        currency: "NZD",
        items: body.values.map((value) => ({ value, bands: [], annualFee: 1, effectiveRatePercent: 1, dailyAccrual: 0.1 })),
      });
    }
    return undefined;
  };
}

function input(label: string) {
  return screen.getByLabelText(label) as HTMLInputElement;
}

function type(label: string, value: string) {
  fireEvent.change(input(label), { target: { value } });
}

function fieldOf(label: string) {
  return within(input(label).closest('[data-slot="field"]') as HTMLElement);
}

async function fillValidSchedule() {
  await chooseOption("Currency", "NZD");
  type("Effective from", "2027-02-08");
  type("Band 1 rate (%)", "1");
  fireEvent.click(screen.getByRole("button", { name: "Add band" }));
  type("Band 2 from", "500000");
  type("Band 2 rate (%)", "0.75");
}

describe("advisory fee schedule pages (adviser-portal-advisory-fees FA4–FA12, FA14)", () => {
  beforeEach(() => {
    stubBrowser("/fees/advisory/new");
    // 20:00 UTC on 20 Jan 2027 is 09:00 on 21 Jan in Auckland; tomorrow in UTC is 21 Jan.
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2027-01-20T20:00:00Z"));
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  describe("create", () => {
    const created: Handler = (request) =>
      request.method === "POST" && new URL(request.url).pathname === "/api/fees/advisory-schedules"
        ? json({ id: createdId }, 201)
        : undefined;

    it("gives each field its width, a band and an account value with Remove their rows, and the action a form-actions (adviser-portal-control-widths CW2, CW4, CW5)", async () => {
      renderFees(feeUser(), routes, "/fees/advisory/new", serve([], created));
      expect(await screen.findByRole("heading", { name: "New advisory fee schedule" })).toBeInTheDocument();

      const form = screen.getByRole("button", { name: "Create schedule" }).closest("form") as HTMLElement;
      expect(notStandard(form)).toEqual({ Currency: "short", "Effective from": "short", "Band 1 rate (%)": "short" });
      const rows = fieldRows(form);
      expect(rows[0]).toEqual(["Band 1 from", "Band 1 rate (%)"]);
      expect(rows.slice(1).length).toBeGreaterThan(0);
      expect(rows.slice(1).every((row, index) => row.join() === `Account value ${index + 1},Remove`)).toBe(true);
      expect(formActions(form)).toEqual([["Create schedule"]]);
    });
    it("posts currency, effectiveFrom and bands, without tenantId, a minimum or a cap, and opens the row (FA5)", async () => {
      const { requests, router } = renderFees(feeUser(), routes, "/fees/advisory/new", serve([], created));
      expect(await screen.findByRole("heading", { name: "New advisory fee schedule" })).toBeInTheDocument();
      expect(screen.queryByLabelText("Minimum")).not.toBeInTheDocument();
      expect(screen.queryByLabelText("Cap")).not.toBeInTheDocument();
      await fillValidSchedule();
      fireEvent.click(screen.getByRole("button", { name: "Create schedule" }));

      await waitFor(() => expect(router.state.location.pathname).toBe(`/fees/advisory/${createdId}`));
      const [post] = requestsTo(requests, "POST", "/fees/advisory-schedules");
      expect(post.headers.get("X-MyWealth-Request")).toBe("1");
      expect(await post.json()).toEqual({
        currency: "NZD",
        effectiveFrom: "2027-02-08",
        bands: [
          { from: 0, ratePercent: 1 },
          { from: 500000, ratePercent: 0.75 },
        ],
      });
    });

    it("keeps the first From at 0 and read-only, and blocks submit while From is not ascending (FA6)", async () => {
      const { requests } = renderFees(feeUser(), routes, "/fees/advisory/new", serve([], created));
      await fillValidSchedule();
      expect(input("Band 1 from").value).toBe("0");
      expect(input("Band 1 from")).toHaveAttribute("readonly");
      type("Band 2 from", "0");
      fireEvent.click(screen.getByRole("button", { name: "Create schedule" }));

      expect(await fieldOf("Band 2 from").findByText("Each band must start above the one before it.")).toBeInTheDocument();
      expect(requestsTo(requests, "POST", "/fees/advisory-schedules")).toHaveLength(0);
    });

    it("allows at most 10 bands (FA6)", async () => {
      renderFees(feeUser(), routes, "/fees/advisory/new", serve([]));
      await screen.findByLabelText("Band 1 from");
      for (let count = 1; count < 10; count += 1) {
        fireEvent.click(screen.getByRole("button", { name: "Add band" }));
      }

      expect(screen.getByLabelText("Band 10 from")).toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "Add band" })).not.toBeInTheDocument();
    });

    it("offers dates from tomorrow (UTC) and explains the first day and how to stop charging (FA11)", async () => {
      renderFees(feeUser(), routes, "/fees/advisory/new", serve([]));

      expect(await screen.findByLabelText("Effective from")).toHaveAttribute("min", "2027-01-21");
      expect(
        fieldOf("Effective from").getByText(
          "Dates are UTC days. A schedule from 1 Dec is used for the value of each account at the end of 1 Dec (UTC) and of every day after it. From that day on it cannot be changed.",
        ),
      ).toBeInTheDocument();
      expect(
        screen.getByText(
          "Accounts are charged from this date. The fee of a month is taken from the account's cash early in the next month. To stop charging, add a schedule with one band at 0%.",
        ),
      ).toBeInTheDocument();
    });

    it("shows a 400 errors.EffectiveFrom under the effective-from field (FA12)", async () => {
      renderFees(
        feeUser(),
        routes,
        "/fees/advisory/new",
        serve([], (request) =>
          request.method === "POST" && new URL(request.url).pathname === "/api/fees/advisory-schedules"
            ? problem(400, { errors: { EffectiveFrom: ["A schedule in NZD already starts on 2027-02-08."] } })
            : undefined,
        ),
      );
      await fillValidSchedule();
      fireEvent.click(screen.getByRole("button", { name: "Create schedule" }));

      expect(
        await fieldOf("Effective from").findByText("A schedule in NZD already starts on 2027-02-08."),
      ).toBeInTheDocument();
    });
  });

  describe("detail", () => {
    const path = `/fees/advisory/${id}`;
    const deleted: Handler = (request) => (request.method === "DELETE" ? new Response(null, { status: 204 }) : undefined);

    it("shows the stored row read-only with its rates a year", async () => {
      renderFees(feeUser(), routes, path, serve([advisorySchedule()]));

      expect(await screen.findByText("2027-02-08 UTC")).toBeInTheDocument();
      expect(screen.getByRole("heading", { name: "Advisory fee schedule" })).toBeInTheDocument();
      const bands = within(screen.getByRole("table", { name: "Bands" }));
      expect(within(bands.getByText("0.75%").closest("tr") as HTMLElement).getByText("500,000.00 NZD")).toBeInTheDocument();
      // adviser-portal-page-pass PP4.
      expect(numericColumns(screen.getByRole("table", { name: "Bands" }))).toEqual(numericOnly(["From", "Rate a year"]));
    });

    it("offers Edit and Delete to a TenantAdmin on a pending row (FA7)", async () => {
      renderFees(feeUser(), routes, path, serve([advisorySchedule()]));

      expect(await screen.findByRole("link", { name: "Edit" })).toHaveAttribute("href", `${path}/edit`);
      expect(screen.getByRole("button", { name: "Delete" })).toBeInTheDocument();
      expect(screen.queryByText(inEffectMessage)).not.toBeInTheDocument();
    });

    it("offers neither on a row in effect and says why (FA7)", async () => {
      renderFees(feeUser(), routes, path, serve([advisorySchedule({ inEffect: true })]));

      expect(await screen.findByText(inEffectMessage)).toBeInTheDocument();
      expect(screen.queryByRole("link", { name: "Edit" })).not.toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "Delete" })).not.toBeInTheDocument();
    });

    it("never offers Edit or Delete to an Adviser (FA7)", async () => {
      renderFees(adviser(), routes, path, serve([advisorySchedule()]));

      await screen.findByText("2027-02-08 UTC");
      expect(screen.queryByRole("link", { name: "Edit" })).not.toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "Delete" })).not.toBeInTheDocument();
    });

    it("deletes after confirmation and goes back to the tab (FA10)", async () => {
      const confirm = vi.spyOn(window, "confirm").mockReturnValue(true);
      const { requests, router } = renderFees(feeUser(), routes, path, serve([advisorySchedule()], deleted));
      fireEvent.click(await screen.findByRole("button", { name: "Delete" }));

      await waitFor(() => expect(router.state.location.pathname).toBe("/fees/advisory"));
      expect(confirm).toHaveBeenCalledWith(
        "Delete this schedule? Days from 2027-02-08 will be charged at the schedule before it, or not at all if there is none.",
      );
      expect(requestsTo(requests, "DELETE", `/fees/advisory-schedules/${id}`)).toHaveLength(1);
    });

    it("on 409 advisory_fee_schedule_in_effect shows the message, reloads the row and drops Edit and Delete (FA9)", async () => {
      vi.spyOn(window, "confirm").mockReturnValue(true);
      const { requests } = renderFees(
        feeUser(),
        routes,
        path,
        serve([advisorySchedule(), advisorySchedule({ inEffect: true })], (request) =>
          request.method === "DELETE"
            ? problem(409, { code: "advisory_fee_schedule_in_effect", detail: "In effect." })
            : undefined,
        ),
      );
      fireEvent.click(await screen.findByRole("button", { name: "Delete" }));

      expect(await screen.findByText(inEffectMessage)).toBeInTheDocument();
      await waitFor(() => expect(screen.queryByRole("button", { name: "Delete" })).not.toBeInTheDocument());
      expect(screen.queryByRole("link", { name: "Edit" })).not.toBeInTheDocument();
      expect(requestsTo(requests, "GET", `/fees/advisory-schedules/${id}`)).toHaveLength(2);
    });

    it("branches on the problem code, not on 409 alone (FA9)", async () => {
      vi.spyOn(window, "confirm").mockReturnValue(true);
      renderFees(
        feeUser(),
        routes,
        path,
        serve([advisorySchedule()], (request) =>
          request.method === "DELETE" ? problem(409, { code: "some_other_conflict", detail: "Try again later." }) : undefined,
        ),
      );
      fireEvent.click(await screen.findByRole("button", { name: "Delete" }));

      expect(await screen.findByText("Try again later.")).toBeInTheDocument();
      expect(screen.queryByText(inEffectMessage)).not.toBeInTheDocument();
    });

    it("shows Not found for an unknown or other-tenant id (FA14)", async () => {
      renderFees(feeUser(), routes, path);

      expect(await screen.findByText("Not found")).toBeInTheDocument();
    });
  });

  describe("edit", () => {
    const path = `/fees/advisory/${id}/edit`;

    it("loads the row with the currency read-only and puts it with rowVersion and without currency (FA8)", async () => {
      const { requests, router } = renderFees(
        feeUser(),
        routes,
        path,
        serve([advisorySchedule({ rowVersion: "v1" })], (request) =>
          request.method === "PUT" ? new Response(null, { status: 204 }) : undefined,
        ),
      );
      expect(await screen.findByLabelText("Band 2 from")).toHaveValue("500000");
      expect(input("Currency")).toHaveValue("NZD");
      expect(input("Currency")).toHaveAttribute("readonly");
      type("Band 2 rate (%)", "0.7");
      fireEvent.click(screen.getByRole("button", { name: "Save schedule" }));

      await waitFor(() => expect(router.state.location.pathname).toBe(`/fees/advisory/${id}`));
      const [sent] = requestsTo(requests, "PUT", `/fees/advisory-schedules/${id}`);
      expect(await sent.json()).toEqual({
        effectiveFrom: "2027-02-08",
        bands: [
          { from: 0, ratePercent: 1 },
          { from: 500000, ratePercent: 0.7 },
        ],
        rowVersion: "v1",
      });
    });

    it("on 409 stale_row_version shows the reload message and does not resend the old version (FA8)", async () => {
      const { requests } = renderFees(
        feeUser(),
        routes,
        path,
        serve([advisorySchedule()], (request) =>
          request.method === "PUT" ? problem(409, { code: "stale_row_version", detail: "Stale." }) : undefined,
        ),
      );
      await screen.findByLabelText("Band 2 from");
      fireEvent.click(screen.getByRole("button", { name: "Save schedule" }));

      expect(await screen.findByText(staleMessage)).toBeInTheDocument();
      fireEvent.click(screen.getByRole("button", { name: "Save schedule" }));
      expect(requestsTo(requests, "PUT", `/fees/advisory-schedules/${id}`)).toHaveLength(1);
    });

    it("on 409 advisory_fee_schedule_in_effect shows the message instead of the form (FA9)", async () => {
      const { requests } = renderFees(
        feeUser(),
        routes,
        path,
        serve([advisorySchedule(), advisorySchedule({ inEffect: true })], (request) =>
          request.method === "PUT"
            ? problem(409, { code: "advisory_fee_schedule_in_effect", detail: "In effect." })
            : undefined,
        ),
      );
      await screen.findByLabelText("Band 2 from");
      fireEvent.click(screen.getByRole("button", { name: "Save schedule" }));

      expect(await screen.findByText(inEffectMessage)).toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "Save schedule" })).not.toBeInTheDocument();
      expect(requestsTo(requests, "GET", `/fees/advisory-schedules/${id}`)).toHaveLength(2);
    });

    it("shows the in-effect message instead of the form on a row in effect (FA9)", async () => {
      renderFees(feeUser(), routes, path, serve([advisorySchedule({ inEffect: true })]));

      expect(await screen.findByText(inEffectMessage)).toBeInTheDocument();
      expect(screen.queryByLabelText("Band 1 from")).not.toBeInTheDocument();
    });
  });
});
