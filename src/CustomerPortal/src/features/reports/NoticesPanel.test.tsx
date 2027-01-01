import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { openSelect } from "@/test/chooseOption";
import { fifReport, fundExitNotice, fundTaxStatement, pricingErrorNotice, renderReports, run, tradeConfirmation } from "@/test/reports";
import { savedFiles, sent } from "@/test/units";

// customer-portal-fund-tax "Notices" (C175).

const title = "Notices";
const reports = [fifReport, fundTaxStatement, tradeConfirmation, pricingErrorNotice, fundExitNotice];

const errorInJune = run(pricingErrorNotice, { id: "n-june", created: "2027-06-23T13:02:00Z" });
const errorInMay = run(pricingErrorNotice, { id: "n-may", created: "2028-05-02T09:00:00Z" });
const exit = run(fundExitNotice, { id: "n-exit", created: "2028-01-05T13:02:10Z" });
const both = { [pricingErrorNotice.id]: [errorInMay, errorInJune], [fundExitNotice.id]: [exit] };

const headings = () => screen.getAllByRole("heading", { level: 2 }).map((heading) => heading.textContent);
const panel = () => screen.getByRole("heading", { level: 2, name: title }).closest("section")!;
const rows = (scope = panel()) =>
  within(scope).getAllByRole("listitem").map((item) => [...item.children].map((part) => part.textContent));

/** The query of each read of the executions of an event. */
const eventReads = () =>
  sent()
    .filter((call) => call.startsWith("GET /reports/executions?"))
    .map((call) => Object.fromEntries(new URLSearchParams(call.split("?")[1])))
    .filter((query) => query.triggerKind !== undefined);
const readOf = (reportId: string) => ({ scope: "Customer", triggerKind: "Event", reportId, page: "1", pageSize: "20" });

describe("the notices of a managed fund on the Reports page (C175)", () => {
  it("lists the notices of both kinds, the newest first, each with its name, its day and its download", async () => {
    await renderReports({ reports, events: both });

    expect(headings()).toEqual(["History", title]);
    expect(rows()).toEqual([
      ["Pricing Error Notice", "Made 2028-05-02", "Download"],
      // 13:02 UTC is the next day in Auckland.
      ["Fund Exit Notice", "Made 2028-01-06", "Download"],
      ["Pricing Error Notice", "Made 2027-06-24", "Download"],
    ]);
    expect(panel()).toHaveTextContent(
      "Documents that your adviser's firm made for you about a managed fund. A notice that belongs to an entry is also linked on the page of its account.",
    );
    expect(panel()).not.toHaveTextContent("The newest 20 of each kind are shown.");
    expect(eventReads()).toEqual([readOf(pricingErrorNotice.id), readOf(fundExitNotice.id)]);
  });

  it("leaves the dropdown and History as they are", async () => {
    await renderReports({ reports, events: both, history: [run(fundTaxStatement, { id: "r-1", status: "Queued" })] });

    const history = screen.getByRole("heading", { level: 2, name: "History" }).closest("section")!;
    expect(rows(history)).toHaveLength(1);
    await openSelect("Report");
    expect(screen.getAllByRole("option").map((option) => option.textContent)).toEqual(["Select a report", "FIF Report", "Fund Tax Statement"]);
  });

  it("does not list an execution that has not succeeded", async () => {
    await renderReports({
      reports,
      events: {
        [pricingErrorNotice.id]: [run(pricingErrorNotice, { id: "n-1", status: "Failed" }), errorInJune],
        [fundExitNotice.id]: [run(fundExitNotice, { id: "n-2", status: "Queued" })],
      },
    });
    expect(rows().map(([name]) => name)).toEqual(["Pricing Error Notice"]);
  });

  it.each([
    ["the Customer has no notice", {}],
    ["no notice has succeeded", { [fundExitNotice.id]: [run(fundExitNotice, { status: "Running" })] }],
    ["both reads failed", { [pricingErrorNotice.id]: () => new Response("", { status: 500 }), [fundExitNotice.id]: () => Response.error() }],
  ])("is not there when %s", async (_case, events) => {
    await renderReports({ reports, events });

    expect(eventReads()).toHaveLength(2);
    expect(headings()).toEqual(["History"]);
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("shows the notices of one kind when the read of the other failed", async () => {
    await renderReports({ reports, events: { ...both, [pricingErrorNotice.id]: () => new Response("", { status: 500 }) } });
    expect(rows().map(([name]) => name)).toEqual(["Fund Exit Notice"]);
  });

  it("asks for no report that the firm was not granted", async () => {
    await renderReports({ reports: [fifReport, tradeConfirmation], events: both });
    expect(eventReads()).toEqual([]);
    expect(headings()).toEqual(["History"]);
  });

  it("asks for the one report that the firm was granted", async () => {
    await renderReports({ reports: [fundExitNotice], events: both });
    expect(eventReads()).toEqual([readOf(fundExitNotice.id)]);
    expect(rows()).toHaveLength(1);
  });

  it("says that the newest 20 of each kind are shown when there are more of one", async () => {
    await renderReports({
      reports,
      events: { ...both, [fundExitNotice.id]: () => Response.json({ items: [exit], page: 1, pageSize: 20, totalCount: 21 }) },
    });
    expect(within(panel()).getByText("The newest 20 of each kind are shown.")).toBeInTheDocument();
  });

  it("downloads a notice, and says beside one that it is not available", async () => {
    const saved = savedFiles();
    await renderReports({ reports, events: { ...both, [fundExitNotice.id]: () => Response.json({ items: [exit], page: 1, pageSize: 20, totalCount: 1 }) } });
    const downloads = within(panel()).getAllByRole("button", { name: "Download" });

    fireEvent.click(downloads[0]);
    await waitFor(() => expect(saved).toHaveLength(1));
    expect(sent()).toContain("GET /reports/executions/n-may/download");
    // The world serves no file of an answer that it does not know.
    fireEvent.click(downloads[1]);
    const words = await screen.findByText("Download not available.");
    expect(words.closest("li")).toBe(downloads[1].closest("li"));
  });
});
