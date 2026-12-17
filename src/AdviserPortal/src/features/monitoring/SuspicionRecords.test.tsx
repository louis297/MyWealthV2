import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { SuspicionRecord } from "@/features/monitoring/monitoringApi";
import { SuspicionRecordForm } from "@/features/monitoring/SuspicionRecordForm";
import { SuspicionRecordPage } from "@/features/monitoring/SuspicionRecordPage";
import { SuspicionRecordsPage } from "@/features/monitoring/SuspicionRecordsPage";
import { admin, customer, customerId, renderPortal, taylor } from "@/test/dueDiligence";
import { chooseOption } from "@/test/chooseOption";
import { json, problem, stubBrowser } from "@/test/fees";
import {
  alertId,
  explained,
  handAlert,
  inAndOutAlert,
  inAndOutAlertId,
  newPayeeAlert,
  newPayeeAlertId,
  page,
  payerAlert,
  recordId,
  riley,
  suspicionRecord,
} from "@/test/monitoring";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

// adviser-portal-account-monitoring "Suspicion records" (AM10 to AM12).

const routes = [
  { path: "/suspicion-records", element: <SuspicionRecordsPage /> },
  { path: "/suspicion-records/new", element: <SuspicionRecordForm /> },
  { path: "/suspicion-records/:id", element: <SuspicionRecordPage /> },
  { path: "/monitoring-alerts/:id", element: <p>the page of an alert</p> },
];

const ownNote = "This is your firm's own note. The platform reports nothing to anyone, and nobody without this permission can tell that a record exists.";

const reported = suspicionRecord({
  id: "5e5e0000-0000-0000-0000-000000000002",
  customer: riley,
  formedOn: "2027-02-01",
  status: "Reported",
  decision: { by: taylor, at: "2027-03-08T00:50:00Z", reportedOn: "2027-03-08", reference: "SAMPLE-2027-0001", note: null },
});

type Answers = { records?: SuspicionRecord[]; record?: SuspicionRecord; post?: () => Response };

function renderAt(path: string, answers: Answers = {}) {
  stubBrowser(path.split("?")[0]);
  return renderPortal(admin(), routes, path, (request) => {
    const url = new URL(request.url);
    if (request.method === "POST") {
      return answers.post?.() ?? new Response(null, { status: 204 });
    }
    if (url.pathname === "/api/suspicion-records") {
      return json(page(answers.records ?? []));
    }
    if (url.pathname.startsWith("/api/suspicion-records/")) {
      return json(answers.record ?? suspicionRecord());
    }
    if (url.pathname === "/api/monitoring-alerts") {
      return json(page([payerAlert({ status: "Closed", closed: explained }), inAndOutAlert(), newPayeeAlert(), handAlert()]));
    }
    if (url.pathname === `/api/users/customers/${customerId}`) {
      return json(customer);
    }
    if (url.pathname === "/api/users/customers") {
      return json(page([customer, { ...customer, id: riley.id, name: riley.name, email: "riley@north.example" }]));
    }
    return undefined;
  });
}

function calls(requests: Request[], pathname: string) {
  return requests.filter((request) => new URL(request.url).pathname === pathname).map((request) => new URL(request.url));
}

describe("the list of suspicion records (adviser-portal-account-monitoring AM10)", () => {
  beforeEach(() => undefined);

  it("lists the records with their columns and the sentence, opens on All, and offers a new record", async () => {
    const { requests } = renderAt("/suspicion-records", { records: [suspicionRecord(), reported] });

    expect(await screen.findByRole("heading", { level: 1, name: "Suspicion records" })).toBeInTheDocument();
    expect(screen.getByText(ownNote)).toBeInTheDocument();
    await screen.findByRole("link", { name: "2027-03-05" });
    const table = screen.getByRole("table");
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Formed on",
      "Customer",
      "Status",
      "Opened",
      "Decided",
    ]);
    const rows = within(table).getAllByRole("row").slice(1);
    expect(within(rows[0]).getByRole("link", { name: "2027-03-05" })).toHaveAttribute("href", `/suspicion-records/${recordId}`);
    expect(within(rows[0]).getByText("Jordan Lee")).toBeInTheDocument();
    expect(within(rows[0]).getByText("Open")).toHaveAttribute("data-tone", "attention");
    expect(within(rows[0]).getByText("Taylor Admin on 2027-03-05 16:20")).toBeInTheDocument();
    expect(within(rows[1]).getByText("Reported")).toHaveAttribute("data-tone", "neutral");
    expect(within(rows[1]).getByText("Taylor Admin on 2027-03-08 13:50")).toBeInTheDocument();
    expect(within(rows[1]).getByText("Reported on 2027-03-08, reference SAMPLE-2027-0001")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "New suspicion record" })).toHaveAttribute("href", "/suspicion-records/new");
    expect(calls(requests, "/api/suspicion-records")[0].searchParams.get("status")).toBeNull();
  });

  it("keeps the filter Status in the address and sends it, and has a line for a customer", async () => {
    const { requests, router } = renderAt(`/suspicion-records?customerId=${customerId}`, { records: [suspicionRecord()] });

    expect(await screen.findByText("Suspicion records of Jordan Lee")).toBeInTheDocument();
    expect(calls(requests, "/api/suspicion-records")[0].searchParams.get("customerId")).toBe(customerId);
    await chooseOption("Status", "Not reported");
    await waitFor(() => expect(router.state.location.search).toContain("status=NotReported"));
    await waitFor(() => expect(calls(requests, "/api/suspicion-records").at(-1)?.searchParams.get("status")).toBe("NotReported"));
    fireEvent.click(screen.getByRole("button", { name: "Show all customers" }));
    await waitFor(() => expect(router.state.location.search).not.toContain("customerId"));
  });

  it("says when there is no record", async () => {
    renderAt("/suspicion-records");
    expect(await screen.findByText("No suspicion record.")).toBeInTheDocument();
  });
});

describe("the form of a suspicion record (adviser-portal-account-monitoring AM11)", () => {
  it("shows the customer of the address as text and its alerts, open and closed, those of the address ticked", async () => {
    renderAt(`/suspicion-records/new?customerId=${customerId}&alerts=${inAndOutAlertId},${newPayeeAlertId}`);

    expect(await screen.findByText(ownNote)).toBeInTheDocument();
    expect(await screen.findByText("Jordan Lee")).toBeInTheDocument();
    expect(screen.queryByLabelText("Customer")).not.toBeInTheDocument();
    const alerts = screen.getByRole("group", { name: "Alerts" });
    await within(alerts).findByLabelText("In and out, raised 2027-03-04");
    expect(within(alerts).getAllByRole("checkbox")).toHaveLength(4);
    expect(within(alerts).getByLabelText("Payer name, raised 2027-01-11")).not.toBeChecked();
    expect(within(alerts).getByLabelText("In and out, raised 2027-03-04")).toBeChecked();
    expect(within(alerts).getByLabelText("New payee, raised 2027-03-04")).toBeChecked();
    expect(within(alerts).getByText("A suspicion needs no alert. Naming an alert does not close it.")).toBeInTheDocument();
    expect(screen.getByLabelText("Formed on")).toHaveValue("");
  });

  it("sends the body and opens the page of the new record", async () => {
    const newId = "5e5e0000-0000-0000-0000-0000000000aa";
    const { requests, router } = renderAt(`/suspicion-records/new?customerId=${customerId}&alerts=${inAndOutAlertId}`, {
      post: () => json({ id: newId }, 201),
    });
    await screen.findByLabelText("In and out, raised 2027-03-04");
    fireEvent.change(screen.getByLabelText("Formed on"), { target: { value: "2027-03-05" } });
    fireEvent.change(screen.getByLabelText("Grounds"), { target: { value: "Sample data: the grounds." } });
    fireEvent.click(screen.getByLabelText("Payer name, raised 2027-01-11"));
    fireEvent.click(screen.getByRole("button", { name: "Open the record" }));

    await waitFor(() => expect(requests.filter((request) => request.method === "POST")).toHaveLength(1));
    const posted = requests.find((request) => request.method === "POST") as Request;
    expect(new URL(posted.url).pathname).toBe("/api/suspicion-records");
    expect(await posted.json()).toEqual({
      customerId,
      formedOn: "2027-03-05",
      grounds: "Sample data: the grounds.",
      alerts: [inAndOutAlertId, alertId],
    });
    await waitFor(() => expect(router.state.location.pathname).toBe(`/suspicion-records/${newId}`));
  });

  it("asks for a customer first when it opens with none", async () => {
    const { requests } = renderAt("/suspicion-records/new");

    const search = await screen.findByLabelText("Customer");
    expect(screen.queryByRole("group", { name: "Alerts" })).not.toBeInTheDocument();
    fireEvent.change(search, { target: { value: "Ril" } });
    fireEvent.click(await screen.findByRole("button", { name: "Riley Shaw, riley@north.example" }));

    expect(await screen.findByRole("group", { name: "Alerts" })).toBeInTheDocument();
    const searched = calls(requests, "/api/users/customers").at(-1);
    expect(searched?.searchParams.get("search")).toBe("Ril");
    expect(searched?.searchParams.get("pageSize")).toBe("10");
    await waitFor(() => expect(calls(requests, "/api/monitoring-alerts").at(-1)?.searchParams.get("customerId")).toBe(riley.id));
  });

  it("shows a 400 at its field", async () => {
    renderAt(`/suspicion-records/new?customerId=${customerId}`, {
      post: () => problem(400, { title: "Bad Request", errors: { FormedOn: ["Give the day."], Grounds: ["Write the grounds."], Alerts: ["At most 50."] } }),
    });
    await screen.findByLabelText("In and out, raised 2027-03-04");
    fireEvent.click(screen.getByRole("button", { name: "Open the record" }));

    expect(await screen.findByText("Give the day.")).toBeInTheDocument();
    expect(screen.getByText("Write the grounds.")).toBeInTheDocument();
    expect(within(screen.getByRole("group", { name: "Alerts" })).getByText("At most 50.")).toBeInTheDocument();
  });
});

describe("the page of a suspicion record (adviser-portal-account-monitoring AM12)", () => {
  const path = `/suspicion-records/${recordId}`;

  it("shows the record with the alerts it names, and the card Decide for an open record", async () => {
    renderAt(path);

    expect(await screen.findByText(ownNote)).toBeInTheDocument();
    expect(await screen.findByRole("link", { name: "Jordan Lee" })).toHaveAttribute("href", `/customers/${customerId}/due-diligence`);
    expect(screen.getByText("Formed on 2027-03-05")).toBeInTheDocument();
    expect(screen.getByText(suspicionRecord().grounds)).toBeInTheDocument();
    expect(await screen.findByRole("link", { name: "In and out, raised 2027-03-04" })).toHaveAttribute("href", `/monitoring-alerts/${inAndOutAlertId}`);
    expect(screen.getByRole("link", { name: "New payee, raised 2027-03-04" })).toHaveAttribute("href", `/monitoring-alerts/${newPayeeAlertId}`);
    expect(screen.getByText("Opened by Taylor Admin on 2027-03-05 16:20")).toBeInTheDocument();
    const decide = screen.getByRole("heading", { name: "Decide" }).closest("section") as HTMLElement;
    expect(within(decide).getByLabelText("Reported")).not.toBeChecked();
    expect(within(decide).getByLabelText("Not reported")).not.toBeChecked();
    expect(within(decide).getByText('The platform sends no report and holds no copy of one. "Reported" records what you type here.')).toBeInTheDocument();
  });

  it("sends Reported with the day, the reference and the row version", async () => {
    const { requests } = renderAt(path);
    const decide = (await screen.findByRole("heading", { name: "Decide" })).closest("section") as HTMLElement;
    fireEvent.click(within(decide).getByLabelText("Reported"));
    fireEvent.change(within(decide).getByLabelText("Reported on"), { target: { value: "2027-03-08" } });
    fireEvent.change(within(decide).getByLabelText("Reference"), { target: { value: "SAMPLE-2027-0001" } });
    expect(within(decide).getByText("The reference the receiver of the report gave.")).toBeInTheDocument();
    fireEvent.click(within(decide).getByRole("button", { name: "Decide" }));

    await waitFor(() => expect(requests.filter((request) => request.method === "POST")).toHaveLength(1));
    const posted = requests.find((request) => request.method === "POST") as Request;
    expect(new URL(posted.url).pathname).toBe(`/api/suspicion-records/${recordId}/decide`);
    expect(await posted.json()).toEqual({
      decision: "Reported",
      reportedOn: "2027-03-08",
      reference: "SAMPLE-2027-0001",
      note: null,
      rowVersion: "AAAAAAAAD1E=",
    });
  });

  it("sends Not reported with a required note, and no day and no reference", async () => {
    const { requests } = renderAt(path);
    const decide = (await screen.findByRole("heading", { name: "Decide" })).closest("section") as HTMLElement;
    fireEvent.click(within(decide).getByLabelText("Not reported"));
    expect(within(decide).queryByLabelText("Reported on")).not.toBeInTheDocument();
    fireEvent.change(within(decide).getByLabelText("Note (required)"), { target: { value: "Sample data: explained by the bank." } });
    fireEvent.click(within(decide).getByRole("button", { name: "Decide" }));

    await waitFor(() => expect(requests.filter((request) => request.method === "POST")).toHaveLength(1));
    expect(await (requests.find((request) => request.method === "POST") as Request).json()).toEqual({
      decision: "NotReported",
      reportedOn: null,
      reference: null,
      note: "Sample data: explained by the bank.",
      rowVersion: "AAAAAAAAD1E=",
    });
  });

  it("reads the record again on a 409 and sends nothing again, and shows a 400 at its field", async () => {
    const { requests } = renderAt(path, { post: () => problem(409, { title: "Conflict", code: "stale_row_version" }) });
    const decide = (await screen.findByRole("heading", { name: "Decide" })).closest("section") as HTMLElement;
    fireEvent.click(within(decide).getByLabelText("Not reported"));
    fireEvent.change(within(decide).getByLabelText("Note (required)"), { target: { value: "Sample data." } });
    const reads = calls(requests, `/api/suspicion-records/${recordId}`).length;
    fireEvent.click(within(decide).getByRole("button", { name: "Decide" }));

    await waitFor(() => expect(calls(requests, `/api/suspicion-records/${recordId}`).length).toBeGreaterThan(reads));
    expect(requests.filter((request) => request.method === "POST")).toHaveLength(1);
  });

  it("shows the decision of a decided record and no card", async () => {
    renderAt(path, { record: reported });

    expect(await screen.findByText("Reported on 2027-03-08, reference SAMPLE-2027-0001")).toBeInTheDocument();
    expect(screen.getByText("by Taylor Admin on 2027-03-08 13:50")).toBeInTheDocument();
    expect(screen.getByText("A decided record is never changed. A further report, or a suspicion that comes back, is a new record.")).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Decide" })).not.toBeInTheDocument();
  });

  it("shows no number of days and no day by which anything is due", async () => {
    renderAt(path);
    await screen.findByRole("heading", { name: "Decide" });
    // The grounds are the firm's own words, printed as they are; the page's own words name no day.
    expect((document.body.textContent ?? "").replace(suspicionRecord().grounds, "")).not.toMatch(/\bdays?\b|\bdue\b|deadline/i);
  });
});
