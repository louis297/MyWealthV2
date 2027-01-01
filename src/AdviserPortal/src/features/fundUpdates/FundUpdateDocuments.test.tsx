import { act, fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { problem, requestsTo } from "@/test/fees";
import {
  documentOf, fundUpdateReport, pdf, quarterFigures, quarterNotReady, releaseOf, renderQuarter, savedFiles, sectionOf, tableIn, updatedFund, withDocuments,
} from "@/test/fundUpdates";
import { F, fundId, pathOf, queriesTo, sentTo } from "@/test/managedFunds";
import { formatInstant } from "@/shared/time/instant";

const make = { name: "Make the Fund Update" };
const made = formatInstant("2028-04-03T02:31:00Z");
const notGranted = "The Fund Update is not among the reports of your firm. The platform team grants a report.";

afterEach(() => {
  vi.useRealTimers();
  vi.restoreAllMocks();
});

describe("Making the Fund Update (adviser-portal-fund-update UP17)", () => {
  it.each([["an Open fund", {}], ["a Closed fund", { status: "Closed", isActive: false }]])("is offered to a TenantAdmin on a ready quarter end of %s", async (_case, ofFund) => {
    renderQuarter(quarterFigures(), { ...withDocuments(), [F]: updatedFund(ofFund) });

    const document = await sectionOf("The document");
    expect(await within(document).findByRole("button", make)).toBeEnabled();
    expect(within(document).getByText(
      "The Fund Update is one PDF of this fund and this quarter end. It can be made any number of times; each prints the figures and the texts as they are then. Read a document before you release it: the platform checks nothing in it.",
    )).toBeInTheDocument();
    expect(within(document).queryByText(notGranted)).not.toBeInTheDocument();
  });

  it("is not offered on a quarter end that is not ready, whose documents are listed still", async () => {
    renderQuarter(quarterNotReady("NotDealt"), withDocuments([documentOf("e-1")]));

    expect(await screen.findByRole("table", { name: "Documents made" })).toBeInTheDocument();
    expect(screen.queryByRole("button", make)).not.toBeInTheDocument();
  });

  it("says that the firm has no such report, and nothing else", async () => {
    const { requests } = renderQuarter(quarterFigures(), { "/reports": [{ ...fundUpdateReport, code: "limit-breaches" }] });

    const document = await sectionOf("The document");
    expect(await within(document).findByText(notGranted)).toBeInTheDocument();
    expect(document.querySelectorAll("p, button, table")).toHaveLength(1);
    expect(screen.queryByRole("heading", { name: "Documents made" })).not.toBeInTheDocument();
    expect(requestsTo(requests, "GET", "/reports/executions")).toEqual([]);
  });

  it("shows a ComplianceOfficer no part of it, and reads no report", async () => {
    const { requests } = renderQuarter(quarterFigures(), {}, officer());

    await sectionOf("The fund");
    expect(screen.queryByRole("heading", { name: /^(The document|Documents made)$/ })).not.toBeInTheDocument();
    expect(requests.filter((request) => pathOf(request).startsWith("/reports"))).toEqual([]);
  });

  it("sends the fund and the quarter end, and shows the document asked for until it can be downloaded", async () => {
    let status = "Running";
    const saved = savedFiles();
    const { requests } = renderQuarter(quarterFigures(), {
      ...withDocuments(),
      "POST /reports/request": () => Response.json({ id: "e-9" }, { status: 202 }),
      "/reports/executions/e-9": () => Response.json(documentOf("e-9", { status })),
      "/reports/executions/e-9/download": pdf,
    });

    const button = await screen.findByRole("button", make);
    vi.useFakeTimers();
    await act(async () => {
      fireEvent.click(button);
      await vi.advanceTimersByTimeAsync(0);
    });
    expect(await sentTo(requests, "POST", "/reports/request")).toEqual({ reportId: fundUpdateReport.id, parameters: { managedFundId: fundId, quarterEnd: "2028-03-31" } });
    const run = screen.getByRole("region", { name: "Run queued" });
    expect(within(run).getByText("Queued")).toBeInTheDocument();
    expect(within(run).getByRole("link", { name: "History" })).toHaveAttribute("href", "/reports/history");
    await act(() => vi.advanceTimersByTimeAsync(2000));
    expect(within(run).getByText("Running")).toBeInTheDocument();
    expect(within(run).queryByRole("button", { name: "Download" })).not.toBeInTheDocument();
    status = "Succeeded";
    await act(() => vi.advanceTimersByTimeAsync(2000));
    vi.useRealTimers();
    fireEvent.click(within(run).getByRole("button", { name: "Download" }));
    await waitFor(() => expect(saved).toHaveLength(1));
    // The list was read at first, after the request, and when the document was done.
    await waitFor(() => expect(requestsTo(requests, "GET", "/reports/executions")).toHaveLength(3));
  });

  it.each([
    ["the words of a 400", () => problem(400, { errors: { quarterEnd: ["The dealing of North Balanced Fund is not done through 2028-03-31 yet."] } }),
      "The dealing of North Balanced Fund is not done through 2028-03-31 yet."],
    ["a report that is no longer granted", () => new Response("", { status: 404 }), "Report is not available."],
    ["another failure", () => new Response("", { status: 503 }), "The report could not be queued."],
  ])("shows %s at the button", async (_case, answer, message) => {
    renderQuarter(quarterFigures(), { ...withDocuments(), "POST /reports/request": answer });

    fireEvent.click(await screen.findByRole("button", make));
    expect(await within(await sectionOf("The document")).findByText(message)).toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Run queued" })).not.toBeInTheDocument();
    expect(screen.getByRole("button", make)).toBeEnabled();
  });
});

describe("The documents made (adviser-portal-fund-update UP18)", () => {
  it("lists those of this fund and this quarter end, from one call, each with the state of its release", async () => {
    const withdrawn = { reason: "An error.", by: { id: "u-1", name: "Alex Admin" }, at: "2028-04-06T01:00:00Z" };
    const { requests } = renderQuarter(
      quarterFigures({
        releases: [
          releaseOf({ id: "r-4", executionId: "e-4" }),
          releaseOf({ id: "r-3", executionId: "e-3", current: false, withdrawn }),
          releaseOf({ id: "r-2", executionId: "e-4", current: false, withdrawn }),
          releaseOf({ id: "r-1", executionId: "e-2", current: false, replacedAt: "2028-04-05T01:00:00Z" }),
        ],
      }),
      withDocuments([
        documentOf("e-6", { status: "Running", created: "2028-04-08T02:31:00Z" }),
        documentOf("e-5", { status: "Failed" }),
        documentOf("x-1", { parameters: { managedFundId: fundId, quarterEnd: "2027-12-31" } }),
        documentOf("e-4"), documentOf("e-3"), documentOf("e-2"),
        documentOf("x-2", { parameters: { managedFundId: "f1f1", quarterEnd: "2028-03-31" } }),
        documentOf("e-1"),
      ]),
    );

    await screen.findByRole("table", { name: "Documents made" });
    const documents = await sectionOf("Documents made");
    expect(tableIn(documents).map((cells) => cells.slice(0, 3))).toEqual([
      ["Made", "Status", "Release"],
      [formatInstant("2028-04-08T02:31:00Z"), "Running", ""],
      [made, "Failed", ""],
      [made, "Succeeded", "Current"],
      [made, "Succeeded", `Withdrawn ${formatInstant(withdrawn.at)}`],
      [made, "Succeeded", `Replaced ${formatInstant("2028-04-05T01:00:00Z")}`],
      [made, "Succeeded", ""],
    ]);
    expect(within(documents).getAllByRole("row").slice(1).map((row) => within(row).queryAllByRole("button", { name: "Download" }).length)).toEqual([0, 0, 1, 1, 1, 1]);
    expect(within(documents).getByText("From the newest 100 documents of the Fund Update that your firm made, for all its funds.")).toBeInTheDocument();
    expect(queriesTo(requests, "/reports/executions")).toEqual([{ scope: "Tenant", page: "1", pageSize: "100", reportId: fundUpdateReport.id }]);
  });

  it("downloads one, and says when it is not available", async () => {
    const saved = savedFiles();
    let sent = true;
    renderQuarter(quarterFigures(), { ...withDocuments([documentOf("e-1")]), "/reports/executions/e-1/download": () => (sent ? pdf() : new Response("", { status: 404 })) });

    const download = await screen.findByRole("button", { name: "Download" });
    fireEvent.click(download);
    await waitFor(() => expect(saved).toHaveLength(1));
    sent = false;
    fireEvent.click(download);
    expect(await screen.findByText("Download not available.")).toBeInTheDocument();
  });

  it("says that none is made yet", async () => {
    renderQuarter(quarterFigures(), withDocuments([documentOf("x-1", { parameters: { managedFundId: fundId, quarterEnd: "2027-12-31" } })]));

    expect(await screen.findByText("No document of this quarter end is made yet.")).toBeInTheDocument();
    expect(screen.queryByRole("table", { name: "Documents made" })).not.toBeInTheDocument();
  });
});
