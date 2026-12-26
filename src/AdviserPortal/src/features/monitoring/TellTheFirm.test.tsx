import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { CustomersListPage } from "@/features/customers/CustomersListPage";
import type { CurrentUser } from "@/features/session/sessionSlice";
import { admin, adviserMe, customer, customerId, renderDueDiligence, renderPortal, world } from "@/test/dueDiligence";
import { chooseOption } from "@/test/chooseOption";
import { feeUser, json, problem, stubBrowser } from "@/test/fees";
import { accountId, page } from "@/test/monitoring";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

// adviser-portal-account-monitoring "Tell the firm" (AM7, AM8).

const tabPath = `/customers/${customerId}/due-diligence`;
const newAlertId = "a1e70000-0000-0000-0000-0000000000aa";

const accounts = [
  { id: accountId, customerId, customerName: "Jordan Lee", name: "Jordan Lee NZD", custodyMode: "Custodial", currency: "NZD", status: "Open" },
  { id: "acc00000-0000-0000-0000-000000000002", customerId, customerName: "Jordan Lee", name: "Jordan Lee KiwiSaver", custodyMode: "External", currency: "NZD", status: "Open" },
];

function renderPage(me: CurrentUser, path = tabPath, answer: () => Response = () => json({ id: newAlertId }, 201)) {
  stubBrowser(path);
  return renderDueDiligence(me, path, world(), (request) => {
    const url = new URL(request.url);
    if (request.method === "POST" && url.pathname === "/api/monitoring-alerts") {
      return answer();
    }
    if (request.method === "GET" && url.pathname === "/api/accounts") {
      return json(page(accounts));
    }
    return undefined;
  });
}

async function openDialog() {
  fireEvent.click(await screen.findByRole("button", { name: "Tell the firm" }));
  return screen.findByRole("dialog");
}

describe("Tell the firm (adviser-portal-account-monitoring AM7)", () => {
  beforeEach(() => undefined);

  it("is in the header of the customer page on every tab, for a TenantAdmin, an Adviser and a ComplianceOfficer", async () => {
    for (const [me, path] of [
      [admin(), `/customers/${customerId}`],
      [adviserMe(), tabPath],
      [feeUser({ role: "complianceOfficer" }), tabPath],
    ] as const) {
      const { unmount } = renderPage(me, path);
      expect(await screen.findByRole("button", { name: "Tell the firm" })).toBeInTheDocument();
      unmount();
    }
  });

  it("asks what the person saw and the account, says that no answer comes back, and sends the body", async () => {
    const { requests } = renderPage(adviserMe());
    const dialog = await openDialog();

    expect(
      within(dialog).getByText(
        "This goes to the people of your firm who look at alerts. You will not see it again here, and no answer comes back through the platform. The customer is not told.",
      ),
    ).toBeInTheDocument();
    await chooseOption("Account", "Jordan Lee KiwiSaver", within(dialog));
    fireEvent.change(within(dialog).getByLabelText("What you saw"), { target: { value: "Sample data: asked how to pay in cash." } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Send" }));

    await waitFor(() => expect(requests.filter((request) => request.method === "POST")).toHaveLength(1));
    const posted = requests.find((request) => request.method === "POST") as Request;
    expect(await posted.json()).toEqual({
      customerId,
      accountId: "acc00000-0000-0000-0000-000000000002",
      note: "Sample data: asked how to pay in cash.",
    });
    expect(await within(dialog).findByText("Sent.")).toBeInTheDocument();
    expect(within(dialog).queryByRole("link")).not.toBeInTheDocument();
  });

  it("sends accountId null for no account in particular, and gives a holder a link to the alert", async () => {
    const { requests } = renderPage(admin());
    const dialog = await openDialog();
    fireEvent.change(within(dialog).getByLabelText("What you saw"), { target: { value: "Sample data." } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Send" }));

    await waitFor(() => expect(requests.filter((request) => request.method === "POST")).toHaveLength(1));
    expect((await (requests.find((request) => request.method === "POST") as Request).json()).accountId).toBeNull();
    expect(await within(dialog).findByText("Sent.")).toBeInTheDocument();
    expect(within(dialog).getByRole("link", { name: "The alert" })).toHaveAttribute("href", `/monitoring-alerts/${newAlertId}`);
  });

  it("sends nothing without a note, and shows a refusal at its field", async () => {
    const { requests } = renderPage(adviserMe(), tabPath, () =>
      problem(400, { title: "Bad Request", errors: { AccountId: ["AccountId must be an account of this customer."] } }),
    );
    const dialog = await openDialog();
    fireEvent.click(within(dialog).getByRole("button", { name: "Send" }));
    expect(await within(dialog).findByText("Write what you saw.")).toBeInTheDocument();
    expect(requests.filter((request) => request.method === "POST")).toHaveLength(0);

    fireEvent.change(within(dialog).getByLabelText("What you saw"), { target: { value: "Sample data." } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Send" }));
    expect(await within(dialog).findByText("AccountId must be an account of this customer.")).toBeInTheDocument();
  });
});

describe("nothing of an alert on the pages of an Adviser (adviser-portal-account-monitoring AM8)", () => {
  it("changes nothing on the customer page after Tell the firm", async () => {
    renderPage(adviserMe());
    await screen.findByRole("heading", { name: "Particulars" });
    // The currencies are read after the record: the amounts take their decimal places then.
    await screen.findByText("60,000.00 NZD");
    await waitFor(() => expect(screen.queryByText("Loading…")).not.toBeInTheDocument());
    const before = document.body.textContent;
    const dialog = await openDialog();
    fireEvent.change(within(dialog).getByLabelText("What you saw"), { target: { value: "Sample data." } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Send" }));
    await within(dialog).findByText("Sent.");
    fireEvent.click(within(dialog).getByRole("button", { name: "Done" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());

    // The page reads its parts again after the sending.
    await waitFor(() => expect(document.body.textContent).toBe(before));
    expect(document.body.textContent).not.toMatch(/\balerts?\b/i);
  });

  it("draws no mark, count or word of an alert on the Customers list", async () => {
    stubBrowser("/customers");
    renderPortal(adviserMe(), [{ path: "/customers", element: <CustomersListPage /> }], "/customers", (request) =>
      request.method === "GET" && new URL(request.url).pathname === "/api/users/customers" ? json(page([customer])) : undefined,
    );
    expect(await screen.findByRole("link", { name: "Jordan Lee" })).toBeInTheDocument();
    expect(document.body.textContent).not.toMatch(/\balerts?\b/i);
  });
});
