import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { AlertPage } from "@/features/monitoring/AlertPage";
import { SuspicionRecordForm } from "@/features/monitoring/SuspicionRecordForm";
import { SuspicionRecordPage } from "@/features/monitoring/SuspicionRecordPage";
import { SuspicionRecordsPage } from "@/features/monitoring/SuspicionRecordsPage";
import { admin, customer, customerId, renderPortal } from "@/test/dueDiligence";
import { json, stubBrowser } from "@/test/fees";
import { alertId, page, payerAlert, recordId, suspicionRecord } from "@/test/monitoring";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

// adviser-portal-account-monitoring AM15: DB1 to DB5 for an alert, a note and a suspicion record; AB1 and AB2.

const grounds = "Sample data: grounds that must not stay in the browser.";
const reference = "SAMPLE-REF-9931";
const typedGrounds = "Sample data: typed grounds that must not stay.";
const closingNote = "Sample data: a closing note that must not stay.";

const routes = [
  { path: "/monitoring-alerts/:id", element: <AlertPage /> },
  { path: "/suspicion-records", element: <SuspicionRecordsPage /> },
  { path: "/suspicion-records/new", element: <SuspicionRecordForm /> },
  { path: "/suspicion-records/:id", element: <SuspicionRecordPage /> },
  { path: "/elsewhere", element: <p>elsewhere</p> },
];

const record = suspicionRecord({
  grounds,
  status: "Reported",
  decision: { by: { id: "x", name: "Taylor Admin" }, at: "2027-03-08T00:50:00Z", reportedOn: "2027-03-08", reference, note: null },
});

function handler(request: Request) {
  const url = new URL(request.url);
  if (request.method === "POST") {
    return json({ status: 400, title: "Bad Request", errors: { Note: ["Sample refusal."] } }, 400);
  }
  if (url.pathname === "/api/suspicion-records") {
    return json(page([record]));
  }
  if (url.pathname.startsWith("/api/suspicion-records/")) {
    return json(record);
  }
  if (url.pathname === `/api/monitoring-alerts/${alertId}`) {
    return json(payerAlert());
  }
  if (url.pathname === "/api/monitoring-alerts") {
    return json(page([payerAlert()]));
  }
  if (url.pathname === `/api/users/customers/${customerId}`) {
    return json(customer);
  }
  return undefined;
}

describe("what stays in the browser of account monitoring (adviser-portal-account-monitoring AM15)", () => {
  const consoleCalls: unknown[][] = [];

  beforeEach(() => {
    stubBrowser("/suspicion-records");
    consoleCalls.length = 0;
    for (const method of ["log", "info", "warn", "error", "debug"] as const) {
      vi.spyOn(console, method).mockImplementation((...args: unknown[]) => {
        consoleCalls.push(args);
      });
    }
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("keeps no grounds, reference or note in storage, the address, a cookie, the console or the title (DB1, DB3, DB4, AB1)", async () => {
    const title = document.title;
    const { router } = renderPortal(admin(), routes, "/suspicion-records", handler);

    expect(await screen.findByText("Reported on 2027-03-08, reference SAMPLE-REF-9931")).toBeInTheDocument();
    await router.navigate(`/suspicion-records/${recordId}`);
    expect(await screen.findByText(grounds)).toBeInTheDocument();
    expect(document.title).toBe(title);
    await router.navigate(`/suspicion-records/new?customerId=${customerId}`);
    fireEvent.change(await screen.findByLabelText("Grounds"), { target: { value: typedGrounds } });
    expect(document.title).toBe(title);

    await router.navigate(`/monitoring-alerts/${alertId}`);
    fireEvent.click(await screen.findByRole("button", { name: "Close" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByLabelText("Explained"));
    fireEvent.change(within(dialog).getByLabelText("Note"), { target: { value: closingNote } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Close the alerts" }));
    await within(dialog).findByText("Sample refusal.");
    await router.navigate("/elsewhere");

    const kept = [
      ...Object.keys(localStorage).map((key) => `${key}=${localStorage.getItem(key)}`),
      ...Object.keys(sessionStorage).map((key) => `${key}=${sessionStorage.getItem(key)}`),
      document.cookie,
      `${router.state.location.pathname}${router.state.location.search}${router.state.location.hash}`,
      JSON.stringify(consoleCalls),
      document.title,
    ].join("\n");
    for (const value of [grounds, reference, typedGrounds, closingNote]) {
      expect(kept).not.toContain(value);
    }
    expect(document.title).toBe(title);
  });

  it("keeps no read of a suspicion record in the cache of reads once the page is left (AB2)", async () => {
    const { router, store } = renderPortal(admin(), routes, `/suspicion-records/${recordId}`, handler);

    expect(await screen.findByText(grounds)).toBeInTheDocument();
    expect(JSON.stringify(store.getState())).toContain(grounds);
    await router.navigate("/elsewhere");

    await waitFor(() => expect(JSON.stringify(store.getState())).not.toContain(grounds));
    expect(JSON.stringify(store.getState())).not.toContain(reference);
  });

  it("reads a suspicion record again when its page is opened again (DB5, AB2)", async () => {
    const { router, requests } = renderPortal(admin(), routes, `/suspicion-records/${recordId}`, handler);

    await screen.findByText(grounds);
    const reads = () => requests.filter((request) => new URL(request.url).pathname === `/api/suspicion-records/${recordId}`).length;
    const first = reads();
    await router.navigate("/elsewhere");
    await screen.findByText("elsewhere");
    await router.navigate(`/suspicion-records/${recordId}`);
    await screen.findByText(grounds);
    await waitFor(() => expect(reads()).toBeGreaterThan(first));
  });
});
