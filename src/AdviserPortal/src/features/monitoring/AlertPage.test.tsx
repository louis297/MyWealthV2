import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { AlertPage } from "@/features/monitoring/AlertPage";
import type { MonitoringAlert } from "@/features/monitoring/monitoringApi";
import { admin, customerId, renderPortal } from "@/test/dueDiligence";
import { feeUser, json, problem, stubBrowser } from "@/test/fees";
import {
  accountId,
  alertId,
  depositId,
  expectedAlert,
  explained,
  handAlert,
  inAndOutAlert,
  newPayeeAlert,
  ownerAlert,
  page,
  payerAlert,
  recordId,
  transferId,
  withdrawalId,
} from "@/test/monitoring";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

// adviser-portal-account-monitoring "One alert" (AM4, AM5).

const routes = [{ path: "/monitoring-alerts/:id", element: <AlertPage /> }];

function renderAlert(alert: MonitoringAlert, me = admin(), others: MonitoringAlert[] = []) {
  const path = `/monitoring-alerts/${alert.id}`;
  stubBrowser(path);
  return renderPortal(me, routes, path, (request) => {
    const url = new URL(request.url);
    if (request.method !== "GET") {
      return undefined;
    }
    if (url.pathname === `/api/monitoring-alerts/${alert.id}`) {
      return json(alert);
    }
    if (url.pathname === "/api/monitoring-alerts") {
      return json(page(others));
    }
    return undefined;
  });
}

function alertSection() {
  return screen.getByRole("heading", { level: 1 }).closest("main, div") as HTMLElement;
}

describe("the page of an alert (adviser-portal-account-monitoring AM4)", () => {
  beforeEach(() => undefined);

  it("shows the alert in the words of its rule, with its extra line, what the rule cannot tell, who raised it and the band", async () => {
    renderAlert(payerAlert());

    expect(await screen.findByRole("heading", { level: 1, name: "Payer name" })).toBeInTheDocument();
    expect(screen.getAllByText("Open")[0]).toHaveAttribute("data-tone", "attention");
    expect(screen.getByRole("link", { name: "Jordan Lee" })).toHaveAttribute("href", `/customers/${customerId}/due-diligence`);
    expect(
      screen.getByText(
        'A deposit of 5,000.00 NZD, value date 2027-01-11, was paid by "RIVERS S", account ****4410. That name does not hold the name on the approved record.',
      ),
    ).toBeInTheDocument();
    expect(screen.getByText("Earlier deposits from this payer: 0.")).toBeInTheDocument();
    expect(screen.getByText("The rule compares two texts. It does not say whose account paid.")).toBeInTheDocument();
    expect(screen.getByText("Raised 2027-01-11 15:15 by the platform's check")).toBeInTheDocument();
    expect(screen.getByText("Watched as: Low")).toBeInTheDocument();
    expect(screen.queryByText("The numbers are those of your firm's settings at that moment. A later change of the settings changes no alert.")).not.toBeInTheDocument();
  });

  it("links the subject and the account for a caller who may open them", async () => {
    renderAlert(payerAlert());

    expect(await screen.findByRole("link", { name: "The deposit" })).toHaveAttribute("href", `/transactions/${depositId}`);
    expect(screen.getByRole("link", { name: "The account" })).toHaveAttribute("href", `/accounts/${accountId}`);
  });

  it("names the subject and the account as text for a ComplianceOfficer", async () => {
    renderAlert(newPayeeAlert(), feeUser({ role: "complianceOfficer" }));

    expect(await screen.findByText("The withdrawal")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "The withdrawal" })).not.toBeInTheDocument();
    expect(screen.getByText("The account")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "The account" })).not.toBeInTheDocument();
  });

  it("says the words of each rule, and that the numbers are those of the settings for a rule with a number", async () => {
    renderAlert(expectedAlert());
    expect(
      await screen.findByText(
        "175,000.00 NZD came in from 2026-03-03 to 2027-03-02, in 3 deposits. That is more than 200 % of the 60,000.00 NZD a year that submission 1 expects.",
      ),
    ).toBeInTheDocument();
    expect(screen.getByText("An amount had no exchange rate and is left out of the sum.")).toBeInTheDocument();
    expect(screen.getByText("The rule adds deposits up and compares them with what the record expects.")).toBeInTheDocument();
    expect(screen.getByText("The numbers are those of your firm's settings at that moment. A later change of the settings changes no alert.")).toBeInTheDocument();
  });

  it("says the words of InAndOut, NewPayee and OwnerChange", async () => {
    const first = renderAlert(inAndOutAlert());
    expect(
      await screen.findByText(
        "A withdrawal of 140,000.00 NZD was requested. From 2027-02-25 to 2027-03-04, 150,000.00 NZD came in (1 deposits) and 140,000.00 NZD was asked out (1 withdrawals). The smaller is at least 50 % of the larger.",
      ),
    ).toBeInTheDocument();
    expect(screen.getByText("The rule reads amounts and days. It does not know that the money that leaves is the money that came.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "The withdrawal" })).toHaveAttribute("href", `/withdrawals/${withdrawalId}`);
    first.unmount();

    const second = renderAlert(newPayeeAlert());
    expect(
      await screen.findByText("A withdrawal was requested on 2027-03-04 to a bank account that was verified on 2027-03-03, fewer than 7 days before."),
    ).toBeInTheDocument();
    expect(screen.getByText("The rule counts days between two dates.")).toBeInTheDocument();
    second.unmount();

    renderAlert(ownerAlert());
    expect(await screen.findByText("A transfer of securities in says that the beneficial owner changes.")).toBeInTheDocument();
    expect(screen.getByText("The flag is what the person who requested the transfer said.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "The transfer" })).toHaveAttribute("href", `/transfers/${transferId}`);
  });

  it("says that the bank gave no payer name, and that a link by first payment was open", async () => {
    renderAlert(payerAlert({ detail: { ...payerAlert().detail, payerName: null, firstPaymentLinkOpen: true } }));
    expect(await screen.findByText(/The bank gave no payer name\./)).toBeInTheDocument();
    expect(screen.getByText("A link by first payment was open at that moment.")).toBeInTheDocument();
  });

  it("shows an alert by hand with its note, who raised it and no band", async () => {
    renderAlert(handAlert());
    expect(await screen.findByRole("heading", { level: 1, name: "Raised by a person" })).toBeInTheDocument();
    expect(screen.getByText("Asked on the phone how to pay in cash through a friend's account.")).toBeInTheDocument();
    expect(screen.getByText("Raised 2027-03-06 14:00 by Alex Adviser")).toBeInTheDocument();
    expect(screen.queryByText(/Watched as/)).not.toBeInTheDocument();
  });

  it("prints a rule it does not know by its name, with its detail field by field", async () => {
    renderAlert(payerAlert({ rule: "SomethingNew", detail: { count: 4, day: "2027-04-01" } }));
    expect(await screen.findByRole("heading", { level: 1, name: "SomethingNew" })).toBeInTheDocument();
    expect(screen.getByText("count: 4")).toBeInTheDocument();
    expect(screen.getByText("day: 2027-04-01")).toBeInTheDocument();
  });

  it("links to the account activity and to a new suspicion record with this customer and this alert", async () => {
    renderAlert(payerAlert());
    expect(await screen.findByRole("link", { name: "Account activity" })).toHaveAttribute("href", `/customers/${customerId}/due-diligence`);
    expect(screen.getByRole("link", { name: "Open a suspicion record" })).toHaveAttribute(
      "href",
      `/suspicion-records/new?customerId=${customerId}&alerts=${alertId}`,
    );
  });
});

describe("a closed alert (adviser-portal-account-monitoring AM5)", () => {
  it("shows its outcome, who closed it, when and the note", async () => {
    renderAlert(payerAlert({ status: "Closed", closed: explained }));

    expect(await screen.findByText("Closed as explained")).toBeInTheDocument();
    expect(screen.getByText("by Taylor Admin on 2027-01-12 14:40")).toBeInTheDocument();
    expect(screen.getByText(explained.note)).toBeInTheDocument();
    expect(screen.getByText("Closed: explained")).toHaveAttribute("data-tone", "neutral");
  });

  it("says that a closing as not explained made the record due for review, with the link", async () => {
    renderAlert(payerAlert({ status: "Closed", closed: { ...explained, outcome: "Unexplained" }, reviewReason: "4ea50000-0000-0000-0000-000000000009" }));

    expect(await screen.findByText("Closed as not explained")).toBeInTheDocument();
    expect(screen.getByText("This closing made the due diligence record due for review.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Review" })).toHaveAttribute("href", `/customers/${customerId}/due-diligence/review`);
  });

  it("links to the suspicion records that name it with one plain link and no number", async () => {
    renderAlert(payerAlert({ suspicionRecords: [recordId, "5e5e0000-0000-0000-0000-000000000002"] }));

    const link = await screen.findByRole("link", { name: "Suspicion records that name this alert" });
    expect(link).toHaveAttribute("href", `/suspicion-records?customerId=${customerId}`);
    expect(link.closest("[data-tone]")).toBeNull();
    expect(alertSection()).not.toHaveTextContent(/\b2 suspicion/);
  });

  it("draws no such link when no record names it", async () => {
    renderAlert(payerAlert());
    await screen.findByRole("heading", { level: 1, name: "Payer name" });
    expect(screen.queryByRole("link", { name: "Suspicion records that name this alert" })).not.toBeInTheDocument();
    expect(within(document.body).queryByText("This closing made the due diligence record due for review.")).not.toBeInTheDocument();
  });
});

describe("the other alerts of the customer and Close (adviser-portal-account-monitoring AM6)", () => {
  function renderWithClose(alert: MonitoringAlert, others: MonitoringAlert[], answer: () => Response = () => new Response(null, { status: 204 })) {
    const path = `/monitoring-alerts/${alert.id}`;
    stubBrowser(path);
    return renderPortal(admin(), routes, path, (request) => {
      const url = new URL(request.url);
      if (request.method === "POST" && url.pathname === "/api/monitoring-alerts/close") {
        return answer();
      }
      if (request.method !== "GET") {
        return undefined;
      }
      if (url.pathname === `/api/monitoring-alerts/${alert.id}`) {
        return json(alert);
      }
      if (url.pathname === "/api/monitoring-alerts") {
        return json(page([alert, ...others]));
      }
      return undefined;
    });
  }

  function othersSection() {
    return screen.getByRole("heading", { name: "Other alerts of this customer" }).closest("section") as HTMLElement;
  }

  it("lists the other alerts of the customer, the open ones first, with a checkbox on each open one", async () => {
    const closedOne = newPayeeAlert({ status: "Closed", closed: explained, raisedAt: "2027-01-01T00:00:00Z" });
    const { requests } = renderWithClose(payerAlert(), [closedOne, handAlert(), ownerAlert()]);

    await screen.findByRole("heading", { name: "Other alerts of this customer" });
    const table = within(othersSection()).getByRole("table");
    await within(table).findByText("Raised by a person");
    const rows = within(table).getAllByRole("row").slice(1);
    expect(rows).toHaveLength(3);
    expect(rows[0]).toHaveTextContent("Raised by a person");
    expect(rows[1]).toHaveTextContent("Owner change");
    expect(rows[2]).toHaveTextContent("New payee");
    expect(within(rows[0]).getByRole("checkbox")).toBeInTheDocument();
    expect(within(rows[2]).queryByRole("checkbox")).not.toBeInTheDocument();
    expect(within(table).queryByText("Payer name")).not.toBeInTheDocument();
    const read = requests.map((request) => new URL(request.url)).find((url) => url.pathname === "/api/monitoring-alerts");
    expect(read?.searchParams.get("customerId")).toBe(customerId);
  });

  it("says when the customer has no other alert", async () => {
    renderWithClose(payerAlert(), []);
    expect(await screen.findByText("No other alert of this customer.")).toBeInTheDocument();
  });

  it("closes this alert and the ticked ones with an outcome and a required note", async () => {
    const { requests } = renderWithClose(payerAlert(), [handAlert(), ownerAlert()]);

    const table = within(await screen.findByRole("heading", { name: "Other alerts of this customer" }).then(() => othersSection())).getByRole("table");
    const handRow = (await within(table).findByText("Raised by a person")).closest("tr") as HTMLElement;
    fireEvent.click(within(handRow).getByRole("checkbox"));
    fireEvent.click(screen.getByRole("button", { name: "Close" }));

    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByText("Payer name, raised 2027-01-11")).toBeInTheDocument();
    expect(within(dialog).getByText("Raised by a person, raised 2027-03-06")).toBeInTheDocument();
    expect(within(dialog).queryByText(/Owner change/)).not.toBeInTheDocument();
    expect(within(dialog).getByLabelText("Explained")).not.toBeChecked();
    expect(within(dialog).getByLabelText("Not explained")).not.toBeChecked();
    expect(
      within(dialog).getByText("What your firm knows of the customer accounts for what the alert shows. Nothing follows on the platform."),
    ).toBeInTheDocument();
    expect(
      within(dialog).getByText(
        "It does not. The customer's due diligence record becomes due for review, when it is approved. This does not say that your firm suspects anything.",
      ),
    ).toBeInTheDocument();
    expect(
      within(dialog).getByText("One person closes an alert. A closed alert is not opened again. A suspicion is a record of its own, and no outcome names one."),
    ).toBeInTheDocument();

    fireEvent.click(within(dialog).getByLabelText("Not explained"));
    fireEvent.change(within(dialog).getByLabelText("Note"), { target: { value: "Sample data: the customer gave no reason." } });
    const before = requests.filter((request) => request.method === "GET" && new URL(request.url).pathname.startsWith("/api/monitoring-alerts")).length;
    fireEvent.click(within(dialog).getByRole("button", { name: "Close the alerts" }));

    await waitFor(() => expect(requests.filter((request) => request.method === "POST")).toHaveLength(1));
    const posted = requests.find((request) => request.method === "POST") as Request;
    expect(new URL(posted.url).pathname).toBe("/api/monitoring-alerts/close");
    expect(await posted.json()).toEqual({
      alerts: [alertId, handAlert().id],
      outcome: "Unexplained",
      note: "Sample data: the customer gave no reason.",
    });
    await waitFor(() =>
      expect(requests.filter((request) => request.method === "GET" && new URL(request.url).pathname.startsWith("/api/monitoring-alerts")).length).toBeGreaterThan(before + 1),
    );
  });

  it("sends nothing without an outcome and a note", async () => {
    const { requests } = renderWithClose(payerAlert(), []);
    fireEvent.click(await screen.findByRole("button", { name: "Close" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "Close the alerts" }));
    expect(await within(dialog).findByText("Choose an outcome.")).toBeInTheDocument();
    expect(within(dialog).getByText("Write what you looked at and what you found.")).toBeInTheDocument();
    expect(requests.filter((request) => request.method === "POST")).toHaveLength(0);
  });

  it("shows a refusal in the dialog and reads the alert and the table again", async () => {
    const { requests } = renderWithClose(payerAlert(), [], () =>
      problem(400, { title: "Bad Request", errors: { Alerts: ["An alert is no longer open."] } }),
    );
    fireEvent.click(await screen.findByRole("button", { name: "Close" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByLabelText("Explained"));
    fireEvent.change(within(dialog).getByLabelText("Note"), { target: { value: "Sample data." } });
    const before = requests.filter((request) => request.method === "GET").length;
    fireEvent.click(within(dialog).getByRole("button", { name: "Close the alerts" }));

    expect(await within(dialog).findByText("An alert is no longer open.")).toBeInTheDocument();
    await waitFor(() => expect(requests.filter((request) => request.method === "GET").length).toBeGreaterThan(before));
  });

  it("offers no Close for a closed alert", async () => {
    renderWithClose(payerAlert({ status: "Closed", closed: explained }), []);
    await screen.findByText("Closed as explained");
    expect(screen.queryByRole("button", { name: "Close" })).not.toBeInTheDocument();
  });
});
