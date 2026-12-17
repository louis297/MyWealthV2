import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { AlertsPage } from "@/features/monitoring/AlertsPage";
import type { MonitoringAlert } from "@/features/monitoring/monitoringApi";
import { admin, customerId, renderPortal } from "@/test/dueDiligence";
import { chooseOption, openSelect } from "@/test/chooseOption";
import { json, stubBrowser } from "@/test/fees";
import { alertId, explained, handAlert, handAlertId, newPayeeAlert, page, payerAlert, riley } from "@/test/monitoring";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

// adviser-portal-account-monitoring "The alerts of the firm" (AM3).

const routes = [
  { path: "/monitoring-alerts", element: <AlertsPage /> },
  { path: "/monitoring-alerts/:id", element: <p>the page of an alert</p> },
];

function serve(items: MonitoringAlert[]) {
  return (request: Request) =>
    request.method === "GET" && new URL(request.url).pathname === "/api/monitoring-alerts" ? json(page(items)) : undefined;
}

function alertCalls(requests: Request[]) {
  return requests.filter((request) => new URL(request.url).pathname === "/api/monitoring-alerts").map((request) => new URL(request.url));
}

describe("the alerts of the firm (adviser-portal-account-monitoring AM3)", () => {
  beforeEach(() => stubBrowser("/monitoring-alerts"));

  it("lists the alerts with their columns and the sentence over them, opens on Open and has no action", async () => {
    const closed = newPayeeAlert({ customer: riley, status: "Closed", closed: explained });
    const { requests } = renderPortal(admin(), routes, "/monitoring-alerts", serve([payerAlert(), closed, handAlert()]));

    expect(await screen.findByRole("heading", { level: 1, name: "Alerts" })).toBeInTheDocument();
    expect(
      screen.getByText(
        "An alert says that two things the platform holds differ, or that a person wrote a note. It does not say that anything is wrong, and it stops nothing.",
      ),
    ).toBeInTheDocument();
    await screen.findByRole("link", { name: "Payer name" });
    const table = screen.getByRole("table");
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Customer",
      "Alert",
      "Raised",
      "Watched as",
      "Status",
    ]);
    const rows = within(table).getAllByRole("row").slice(1);

    expect(within(rows[0]).getByText("Jordan Lee")).toBeInTheDocument();
    expect(within(rows[0]).queryByRole("link", { name: "Jordan Lee" })).not.toBeInTheDocument();
    expect(within(rows[0]).getByRole("link", { name: "Payer name" })).toHaveAttribute("href", `/monitoring-alerts/${alertId}`);
    expect(within(rows[0]).getByText('A deposit of 5,000.00 NZD, value date 2027-01-11, was paid by "RIVERS S", account ****4410.')).toBeInTheDocument();
    expect(within(rows[0]).getByText("2027-01-11 15:15")).toBeInTheDocument();
    expect(within(rows[0]).getByText("Low")).toBeInTheDocument();
    expect(within(rows[0]).getByText("Open")).toHaveAttribute("data-tone", "attention");

    expect(within(rows[1]).getByText("Riley Shaw")).toBeInTheDocument();
    expect(within(rows[1]).getByText("Closed: explained")).toHaveAttribute("data-tone", "neutral");
    expect(within(rows[1]).getByText("by Taylor Admin on 2027-01-12 14:40")).toBeInTheDocument();

    expect(within(rows[2]).getByRole("link", { name: "Raised by a person" })).toHaveAttribute("href", `/monitoring-alerts/${handAlertId}`);
    expect(within(rows[2]).getByText("Asked on the phone how to pay in cash through a friend's account.")).toBeInTheDocument();
    expect(within(rows[2]).getByText("2027-03-06 14:00 by Alex Adviser")).toBeInTheDocument();

    expect(within(table).queryAllByRole("button")).toHaveLength(0);
    expect(within(table).queryAllByRole("checkbox")).toHaveLength(0);
    const sent = alertCalls(requests)[0];
    expect(sent.searchParams.get("status")).toBe("Open");
    expect(sent.searchParams.get("rule")).toBeNull();
    expect(sent.searchParams.get("pageSize")).toBe("20");
  });

  it("cuts a long note of an alert by hand at 200 characters", async () => {
    const long = "x".repeat(250);
    renderPortal(admin(), routes, "/monitoring-alerts", serve([handAlert({ note: long })]));

    expect(await screen.findByText(`${"x".repeat(200)}…`)).toBeInTheDocument();
  });

  it("keeps the filters in the address and sends them as written", async () => {
    const { requests, router } = renderPortal(admin(), routes, "/monitoring-alerts", serve([payerAlert()]));
    await screen.findByRole("link", { name: "Payer name" });

    await chooseOption("Rule", "New payee");
    await waitFor(() => expect(router.state.location.search).toContain("rule=NewPayee"));
    await waitFor(() => expect(alertCalls(requests).at(-1)?.searchParams.get("rule")).toBe("NewPayee"));

    await chooseOption("Status", "Closed");
    await waitFor(() => expect(router.state.location.search).toContain("status=Closed"));
    await waitFor(() => expect(alertCalls(requests).at(-1)?.searchParams.get("status")).toBe("Closed"));

    await chooseOption("Status", "All");
    await waitFor(() => expect(alertCalls(requests).at(-1)?.searchParams.get("status")).toBeNull());
  });

  it("opens on All with a customer in the address, with the line of the filter", async () => {
    const path = `/monitoring-alerts?customerId=${customerId}`;
    stubBrowser("/monitoring-alerts");
    const { requests, router } = renderPortal(admin(), routes, path, serve([payerAlert()]));

    expect(await screen.findByText("Alerts of Jordan Lee")).toBeInTheDocument();
    const sent = alertCalls(requests)[0];
    expect(sent.searchParams.get("status")).toBeNull();
    expect(sent.searchParams.get("customerId")).toBe(customerId);
    await openSelect("Status");
    expect(screen.getByRole("option", { name: "All" })).toHaveAttribute("aria-selected", "true");

    fireEvent.click(screen.getByRole("button", { name: "Show all customers" }));
    await waitFor(() => expect(router.state.location.search).not.toContain("customerId"));
  });

  it("names one customer when the filtered list is empty", async () => {
    stubBrowser("/monitoring-alerts");
    renderPortal(admin(), routes, `/monitoring-alerts?customerId=${customerId}`, serve([]));
    expect(await screen.findByText("Alerts of one customer")).toBeInTheDocument();
  });

  it("says that no alert is open, and offers to clear a filter that finds none", async () => {
    const { router } = renderPortal(admin(), routes, "/monitoring-alerts", serve([]));
    expect(await screen.findByText("No alert is open.")).toBeInTheDocument();

    await router.navigate("/monitoring-alerts?status=Closed");
    expect(await screen.findByText("No alert matches these filters.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Clear filters" }));
    await waitFor(() => expect(router.state.location.search).not.toContain("status=Closed"));
  });
});
