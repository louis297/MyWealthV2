import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { appRoutes } from "@/app/router";
import { admin, advicePath, adviser, customer, officer } from "@/test/advice";
import { accepted, givenId, givenRecord, openRecord, recordReads, recordRoute, recordWorld } from "@/test/adviceRecords";
import { chooseOption, openSelect, pickOption } from "@/test/chooseOption";
import { renderPortal } from "@/test/dueDiligence";
import { json, requestsTo, stubBrowser } from "@/test/fees";
import type { CurrentUser } from "@/features/session/sessionSlice";

function renderList(me: CurrentUser, path = "/advice-records", records = [openRecord(), givenRecord({ decision: accepted })]) {
  const reads = recordReads(recordWorld(records));
  return renderPortal(me, appRoutes, path, (request) => (new URL(request.url).pathname === "/api/users/me" ? json(me) : reads(request)));
}

const lastSearch = (requests: Request[]) => new URL(requestsTo(requests, "GET", "/advice-records").at(-1)!.url).search;

describe("the advice records of the firm (adviser-portal-advice-records AR16)", () => {
  beforeEach(() => stubBrowser("/advice-records"));

  it.each([
    ["a TenantAdmin", admin()],
    ["an Adviser", adviser()],
    ["a ComplianceOfficer", officer()],
  ])("lists them for %s with a link to the customer and to the record, and no action", async (_who, me) => {
    renderList(me);

    const table = await screen.findByRole("table", { name: "Advice records" }, { timeout: 5000 });
    expect([...table.querySelectorAll("th")].map((cell) => cell.textContent)).toEqual([
      "Customer",
      "Title",
      "Status",
      "Given on",
      "By",
      "Recommendations",
      "Decision",
    ]);
    const row = within(within(table).getAllByRole("row")[2]);
    expect(row.getByRole("link", { name: customer.name })).toHaveAttribute("href", advicePath);
    expect(row.getByRole("link", { name: "Investing your savings for retirement" })).toHaveAttribute("href", recordRoute(givenId));
    expect(row.getByText("Accepted")).toBeInTheDocument();
    expect(within(table).queryByRole("button")).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "New advice record" })).not.toBeInTheDocument();
    const nav = screen.getByRole("link", { name: "Advice records" });
    expect(nav).toHaveAttribute("aria-current", "page");
  });

  it("keeps the three filters in the address and sends them as written", async () => {
    const { requests, router } = renderList(admin());

    await screen.findByRole("table", { name: "Advice records" }, { timeout: 5000 });
    expect(lastSearch(requests)).toBe("?page=1&pageSize=20");
    await openSelect("Profile match");
    expect(screen.getAllByRole("option").map((option) => option.textContent)).toEqual([
      "All",
      "Departure",
      "Nothing stated for the portfolio",
      "No risk profile",
      "Stated",
    ]);
    await pickOption("Departure");
    await chooseOption("Decision", "None recorded");
    await chooseOption("Status", "Given");

    await waitFor(() => expect(lastSearch(requests)).toBe("?status=Given&decision=None&profileMatch=NotNamed&page=1&pageSize=20"));
    expect(Object.fromEntries(new URLSearchParams(router.state.location.search))).toEqual({
      status: "Given",
      decision: "None",
      profileMatch: "NotNamed",
      page: "1",
    });
  });

  it("opens on the filters of its address, and ignores a value it does not have", async () => {
    const { requests } = renderList(admin(), "/advice-records?status=Withdrawn&decision=Perhaps", []);

    expect(await screen.findByText("No advice record matches these filters.", {}, { timeout: 5000 })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Clear filters" })).toBeInTheDocument();
    expect(lastSearch(requests)).toBe("?status=Withdrawn&page=1&pageSize=20");
  });

  it("has the filter Disclosure, sent as written, with its sentence while it is set and no column (adviser-portal-disclosure DS29)", async () => {
    const { requests, router } = renderList(admin());
    const sentence =
      "Given and withdrawn records by what they kept on the day of the advice; records in preparation by how it is now.";

    const table = await screen.findByRole("table", { name: "Advice records" }, { timeout: 5000 });
    expect(within(table).queryByRole("columnheader", { name: "Disclosure" })).not.toBeInTheDocument();
    expect(screen.queryByText(sentence)).not.toBeInTheDocument();
    await openSelect("Disclosure");
    expect(screen.getAllByRole("option").map((option) => option.textContent)).toEqual(["All", "All given", "Not all given"]);
    await pickOption("Not all given");

    await waitFor(() => expect(lastSearch(requests)).toBe("?disclosure=Incomplete&page=1&pageSize=20"));
    expect(new URLSearchParams(router.state.location.search).get("disclosure")).toBe("Incomplete");
    expect(await screen.findByText(sentence)).toBeInTheDocument();
    await chooseOption("Disclosure", "All given");
    await waitFor(() => expect(lastSearch(requests)).toBe("?disclosure=Complete&page=1&pageSize=20"));
    await chooseOption("Disclosure", "All");
    await waitFor(() => expect(screen.queryByText(sentence)).not.toBeInTheDocument());
  });

  it("says that the firm has none", async () => {
    renderList(admin(), "/advice-records", []);

    expect(await screen.findByText("No advice record yet.", {}, { timeout: 5000 })).toBeInTheDocument();
  });
});
