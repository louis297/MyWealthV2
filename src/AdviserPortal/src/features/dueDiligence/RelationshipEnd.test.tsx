import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { CustomersListPage } from "@/features/customers/CustomersListPage";
import type { CurrentUser } from "@/features/session/sessionSlice";
import { admin, adviserMe, customer, customerId, renderDueDiligence, renderPortal, world } from "@/test/dueDiligence";
import { feeUser, json, problem, stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

// adviser-portal-due-diligence-file "The end of a business relationship" (DF1 to DF4).

const tabPath = `/customers/${customerId}/due-diligence`;
const ended = { ...customer, relationship: { endedOn: "2027-08-14", keepUntil: "2032-08-14" } };
const notEnded = { ...customer, relationship: null };
const headerLine = "The business relationship ended on 2027-08-14. Records kept until 2032-08-14.";

function renderAt(me: CurrentUser, path: string, item: typeof ended | typeof notEnded = ended) {
  stubBrowser(path);
  return renderDueDiligence(me, path, world({ customer: item as typeof customer }));
}

describe("an ended relationship in the header and on the list (adviser-portal-due-diligence-file DF1)", () => {
  it("shows the badge and the line in the header of the customer page on every tab", async () => {
    for (const path of [`/customers/${customerId}`, tabPath]) {
      const { unmount } = renderAt(admin(), path);
      const heading = await screen.findByRole("heading", { level: 1, name: "Jordan Lee" });
      const header = heading.closest("div")?.parentElement?.parentElement as HTMLElement;
      expect(within(header).getByText("Relationship ended")).toHaveAttribute("data-tone", "neutral");
      expect(screen.getByText(headerLine)).toBeInTheDocument();
      unmount();
    }
  });

  it("shows neither for a Customer whose relationship has not ended", async () => {
    renderAt(adviserMe(), tabPath, notEnded);
    await screen.findByRole("heading", { level: 1, name: "Jordan Lee" });
    await screen.findByRole("heading", { name: "Particulars" });
    expect(screen.queryByText("Relationship ended")).not.toBeInTheDocument();
    expect(screen.queryByText(/Records kept until/)).not.toBeInTheDocument();
  });

  it("marks the Customer on the Customers list, with no day", async () => {
    stubBrowser("/customers");
    renderPortal(admin(), [{ path: "/customers", element: <CustomersListPage /> }], "/customers", (request) =>
      request.method === "GET" && new URL(request.url).pathname === "/api/users/customers"
        ? json({ items: [ended, { ...notEnded, id: "dddddddd-dddd-dddd-dddd-dddddddddddd", name: "Riley Shaw" }], page: 1, pageSize: 20, totalCount: 2 })
        : undefined,
    );
    const row = (await screen.findByRole("link", { name: "Jordan Lee" })).closest("tr") as HTMLElement;
    expect(within(row).getByText("Relationship ended")).toHaveAttribute("data-tone", "neutral");
    expect(row).not.toHaveTextContent("2027-08-14");
    const other = screen.getByRole("link", { name: "Riley Shaw" }).closest("tr") as HTMLElement;
    expect(within(other).queryByText("Relationship ended")).not.toBeInTheDocument();
  });
});

describe("the section of an end on the tab, for everyone (adviser-portal-due-diligence-file DF2)", () => {
  it("says to an Adviser that the relationship ended and that no account opens, and sends no call of the ends", async () => {
    const { requests } = renderAt(adviserMe(), tabPath);
    const section = (await screen.findByRole("heading", { name: "End of the business relationship" })).closest("section") as HTMLElement;
    expect(
      within(section).getByText(
        "The business relationship ended on 2027-08-14. Records kept until 2032-08-14. No account is opened or reopened for this customer while this stands.",
      ),
    ).toBeInTheDocument();
    expect(within(section).queryByRole("table")).not.toBeInTheDocument();
    expect(requests.some((request) => new URL(request.url).pathname.endsWith("/relationship-ends"))).toBe(false);
  });

  it("shows an Adviser no section when the relationship has not ended", async () => {
    renderAt(adviserMe(), tabPath, notEnded);
    await screen.findByRole("heading", { name: "Particulars" });
    expect(screen.queryByRole("heading", { name: "End of the business relationship" })).not.toBeInTheDocument();
  });
});

const endsPath = `/api/users/customers/${customerId}/relationship-ends`;
const endId = "e0d00000-0000-0000-0000-000000000001";
const oldEndId = "e0d00000-0000-0000-0000-000000000002";
const riley = { id: "77777777-7777-7777-7777-777777777777", name: "Riley Admin" };

const inForce = {
  id: endId,
  endedOn: "2027-08-14",
  note: "Sample data: the customer asked to close.",
  recordedBy: riley,
  recordedAt: "2027-08-16T01:05:00Z",
  withdrawn: null as null | { by: { id: string; name: string }; at: string; note: string },
};
const withdrawnEnd = {
  ...inForce,
  id: oldEndId,
  endedOn: "2026-01-10",
  note: "Sample data: a wrong day.",
  recordedAt: "2026-01-11T01:00:00Z",
  withdrawn: { by: { id: "x", name: "Taylor Admin" }, at: "2026-01-12T02:00:00Z", note: "Sample data: the day was wrong." },
};

type EndsWorld = { item?: typeof ended | typeof notEnded; ends?: (typeof inForce)[]; openAccounts?: number; post?: (path: string) => Response };

function renderEnds(me: CurrentUser, w: EndsWorld = {}) {
  stubBrowser(tabPath);
  return renderDueDiligence(me, tabPath, world({ customer: (w.item ?? ended) as typeof customer }), (request) => {
    const url = new URL(request.url);
    if (request.method === "POST" && url.pathname.startsWith(endsPath)) {
      return w.post?.(url.pathname) ?? (url.pathname === endsPath ? json({ id: "e0d00000-0000-0000-0000-0000000000aa" }, 201) : new Response(null, { status: 204 }));
    }
    if (request.method === "GET" && url.pathname === endsPath) {
      return json({ items: w.ends ?? [inForce, withdrawnEnd], page: 1, pageSize: 20, totalCount: (w.ends ?? [inForce, withdrawnEnd]).length });
    }
    if (request.method === "GET" && url.pathname === "/api/accounts") {
      return json({ items: [], page: 1, pageSize: 1, totalCount: w.openAccounts ?? 0 });
    }
    return undefined;
  });
}

async function endSection() {
  return (await screen.findByRole("heading", { name: "End of the business relationship" })).closest("section") as HTMLElement;
}

describe("the history of the ends (adviser-portal-due-diligence-file DF2)", () => {
  it("shows a TenantAdmin the ends, newest first, with the sentence of the keep-until day", async () => {
    const { requests } = renderEnds(admin());
    const section = await endSection();

    const table = await within(section).findByRole("table");
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual(["Ended on", "State", "Recorded", "Note", "Withdrawn", "Actions"]);
    const rows = within(table).getAllByRole("row").slice(1);
    expect(rows[0]).toHaveTextContent("2027-08-14In forceRiley Admin on 2027-08-16 13:05Sample data: the customer asked to close.");
    expect(rows[1]).toHaveTextContent("2026-01-10WithdrawnRiley Admin on 2026-01-11 14:00Sample data: a wrong day.Taylor Admin on 2026-01-12 15:00: Sample data: the day was wrong.");
    expect(within(rows[0]).getByText("In force")).toHaveAttribute("data-tone", "neutral");
    expect(
      within(section).getByText(
        "The keep-until day is the day of the end plus 5 years, the number your firm set. It is the last day of the time your firm keeps these records for. Nothing happens on it: the platform removes nothing.",
      ),
    ).toBeInTheDocument();
    expect(requests.some((request) => new URL(request.url).pathname === endsPath)).toBe(true);
  });

  it("says when no end is recorded", async () => {
    renderEnds(admin(), { item: notEnded, ends: [] });
    const section = await endSection();
    expect(await within(section).findByText("No end of the business relationship is recorded.")).toBeInTheDocument();
  });

  it("shows a ComplianceOfficer the table, no action and the sentence of who records an end", async () => {
    renderEnds(feeUser({ role: "complianceOfficer", name: "Morgan Reid" }));
    const section = await endSection();
    await within(section).findByRole("table");
    expect(within(section).getByText("A firm administrator records and withdraws an end.")).toBeInTheDocument();
    expect(within(section).queryByRole("button", { name: /^(Record the end of the relationship|Withdraw)$/ })).not.toBeInTheDocument();
  });
});

describe("Record the end of the relationship (adviser-portal-due-diligence-file DF3)", () => {
  it("is offered to a TenantAdmin when no end is in force, also in a Tenant that reserves compliance", async () => {
    for (const me of [admin(), admin({ compliancePermissions: false })]) {
      const { unmount } = renderEnds(me, { item: notEnded, ends: [] });
      const section = await endSection();
      expect(await within(section).findByRole("button", { name: "Record the end of the relationship" })).toBeInTheDocument();
      unmount();
    }
  });

  it("is not offered while an end is in force", async () => {
    renderEnds(admin());
    const section = await endSection();
    await within(section).findByRole("table");
    expect(within(section).queryByRole("button", { name: "Record the end of the relationship" })).not.toBeInTheDocument();
  });

  it("says that an account is open, with no field, when the customer has one", async () => {
    const { requests } = renderEnds(admin(), { item: notEnded, ends: [], openAccounts: 1 });
    fireEvent.click(await within(await endSection()).findByRole("button", { name: "Record the end of the relationship" }));
    const dialog = await screen.findByRole("dialog");

    expect(await within(dialog).findByText("This customer has an open account. Close every account before you record the end of the relationship.")).toBeInTheDocument();
    expect(within(dialog).getByRole("link", { name: "Accounts" })).toHaveAttribute("href", `/customers/${customerId}`);
    expect(within(dialog).queryByLabelText("Ended on")).not.toBeInTheDocument();
    const read = requests.map((request) => new URL(request.url)).find((url) => url.pathname === "/api/accounts");
    expect([read?.searchParams.get("customerId"), read?.searchParams.get("status"), read?.searchParams.get("pageSize")]).toEqual([customerId, "Open", "1"]);
  });

  it("asks for the day and the note, says what an end does, and sends them", async () => {
    const { requests } = renderEnds(admin(), { item: notEnded, ends: [] });
    fireEvent.click(await within(await endSection()).findByRole("button", { name: "Record the end of the relationship" }));
    const dialog = await screen.findByRole("dialog");

    const day = await within(dialog).findByLabelText("Ended on");
    expect(day).toHaveValue("");
    expect(
      within(dialog).getByText("While an end is in force no account is opened or reopened for this customer. It disables nobody: the customer can still sign in. It can be withdrawn."),
    ).toBeInTheDocument();
    fireEvent.change(day, { target: { value: "2027-08-14" } });
    fireEvent.change(within(dialog).getByLabelText("Note"), { target: { value: "Sample data: the customer asked to close." } });
    const reads = requests.filter((request) => request.method === "GET" && new URL(request.url).pathname === `/api/users/customers/${customerId}`).length;
    fireEvent.click(within(dialog).getByRole("button", { name: "Record the end" }));

    await waitFor(() => expect(requests.filter((request) => request.method === "POST")).toHaveLength(1));
    const posted = requests.find((request) => request.method === "POST") as Request;
    expect(new URL(posted.url).pathname).toBe(endsPath);
    expect(await posted.json()).toEqual({ endedOn: "2027-08-14", note: "Sample data: the customer asked to close." });
    await waitFor(() =>
      expect(requests.filter((request) => request.method === "GET" && new URL(request.url).pathname === `/api/users/customers/${customerId}`).length).toBeGreaterThan(reads),
    );
  });

  it("shows a 400 at its field, and errors.Status over the fields", async () => {
    renderEnds(admin(), {
      item: notEnded,
      ends: [],
      post: () => problem(400, { title: "Bad Request", errors: { EndedOn: ["Give a day."], Status: ["An end is in force."] } }),
    });
    fireEvent.click(await within(await endSection()).findByRole("button", { name: "Record the end of the relationship" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.change(await within(dialog).findByLabelText("Ended on"), { target: { value: "2027-08-14" } });
    fireEvent.change(within(dialog).getByLabelText("Note"), { target: { value: "Sample data." } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Record the end" }));

    expect(await within(dialog).findByText("Give a day.")).toBeInTheDocument();
    expect(within(dialog).getByText("An end is in force.")).toBeInTheDocument();
  });
});

describe("Withdraw (adviser-portal-due-diligence-file DF4)", () => {
  it("withdraws the end in force with a required note, and reads the item and the ends again", async () => {
    const { requests } = renderEnds(admin());
    const section = await endSection();
    const table = await within(section).findByRole("table");
    expect(within(table).getAllByRole("button", { name: "Withdraw" })).toHaveLength(1);
    fireEvent.click(within(table).getByRole("button", { name: "Withdraw" }));
    const dialog = await screen.findByRole("dialog");
    expect(
      within(dialog).getByText("Use this to correct a wrong day, or when the customer comes back. The end stays on the record as withdrawn. The customer then has no keep-until day."),
    ).toBeInTheDocument();
    fireEvent.change(within(dialog).getByLabelText("Note"), { target: { value: "Sample data: the customer came back." } });
    const reads = requests.filter((request) => request.method === "GET" && new URL(request.url).pathname === endsPath).length;
    fireEvent.click(within(dialog).getByRole("button", { name: "Withdraw" }));

    await waitFor(() => expect(requests.filter((request) => request.method === "POST")).toHaveLength(1));
    const posted = requests.find((request) => request.method === "POST") as Request;
    expect(new URL(posted.url).pathname).toBe(`${endsPath}/${endId}/withdraw`);
    expect(await posted.json()).toEqual({ note: "Sample data: the customer came back." });
    await waitFor(() => expect(requests.filter((request) => request.method === "GET" && new URL(request.url).pathname === endsPath).length).toBeGreaterThan(reads));
  });
});
