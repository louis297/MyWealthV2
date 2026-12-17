import { screen, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { CustomersListPage } from "@/features/customers/CustomersListPage";
import type { CurrentUser } from "@/features/session/sessionSlice";
import { admin, adviserMe, customer, customerId, renderDueDiligence, renderPortal, world } from "@/test/dueDiligence";
import { json, stubBrowser } from "@/test/fees";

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
