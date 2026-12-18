import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import {
  adviserMe,
  customerId,
  evidence,
  licence,
  licenceId,
  partyId,
  passport,
  passportId,
  renderDueDiligence,
  submitted,
  verification,
  verificationId,
  world,
  type World,
} from "@/test/dueDiligence";
import { problem, requestsTo, stubBrowser } from "@/test/fees";
import { kauriId, relianceVerification, relianceVerificationId } from "@/test/reliance";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

// adviser-portal-due-diligence-reliance "Under a verification by reliance" and "The form of a receipt" (RL9, RL10).

const tabPath = `/customers/${customerId}/due-diligence`;
const dd = `/users/customers/${customerId}/due-diligence`;
const requestPath = `${dd}/verifications/${relianceVerificationId}/records/request`;
const receivePath = `${dd}/verifications/${relianceVerificationId}/records/receive`;
const receiptPath = `${tabPath}/verifications/${relianceVerificationId}/records`;
const mayAsk =
  "Your firm may ask the other firm for the copies it used to verify. The platform counts no days and sends no reminder. Nothing waits for the copies.";

function today() {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, "0")}-${String(now.getDate()).padStart(2, "0")}`;
}

function renderAt(path: string, w: World, handler: (request: Request) => Response | undefined = () => undefined) {
  stubBrowser(path);
  return renderDueDiligence(adviserMe(), path, w, handler);
}

function withVerification(item = relianceVerification(), documents = [passport(), licence()]) {
  return world({ evidence: evidence(documents, [item]) });
}

/** The row of the verification by reliance and the rows under it, up to the next verification. */
async function relianceRows() {
  const cell = await screen.findByText("Another firm verified");
  const table = cell.closest("table")!;
  return within(table);
}

describe("under a verification by reliance (adviser-portal-due-diligence-reliance RL9)", () => {
  it("names the method, the firm with its basis as a link, and records not requested with both buttons", async () => {
    renderAt(tabPath, withVerification());

    const rows = await relianceRows();
    expect(rows.getByRole("link", { name: "Kauri Wealth Limited" })).toHaveAttribute("href", `/reliance-arrangements/${kauriId}`);
    expect(rows.getByText(/^By reliance on/).textContent).toBe("By reliance on Kauri Wealth Limited (Reporting entity)");
    expect(rows.getByText("Verification records not requested.")).toBeInTheDocument();
    expect(rows.getByText(mayAsk)).toBeInTheDocument();
    expect(rows.getByRole("button", { name: "Record the request" })).toBeInTheDocument();
    expect(rows.getByRole("link", { name: "Record the receipt" })).toHaveAttribute("href", receiptPath);
    expect(rows.queryByText(/The arrangement ended/)).not.toBeInTheDocument();
  });

  it("says the request with its day and name, and offers the receipt only", async () => {
    renderAt(tabPath, withVerification(relianceVerification("Requested")));

    const rows = await relianceRows();
    expect(rows.getByText("Verification records requested on 2027-03-10, recorded by Alex Adviser.")).toBeInTheDocument();
    expect(rows.getByText(mayAsk)).toBeInTheDocument();
    expect(rows.queryByRole("button", { name: "Record the request" })).not.toBeInTheDocument();
    expect(rows.getByRole("link", { name: "Record the receipt" })).toBeInTheDocument();
  });

  it("says the receipt, the request, the note and the documents that came, with no button and no sentence of copies", async () => {
    renderAt(tabPath, withVerification(relianceVerification("Received")));

    const rows = await relianceRows();
    expect(rows.getByText("Verification records received on 2027-03-12, recorded by Alex Adviser.")).toBeInTheDocument();
    expect(rows.getByText("Verification records requested on 2027-03-10, recorded by Alex Adviser.")).toBeInTheDocument();
    expect(rows.getByText("The report and a copy of the passport came by secure email.")).toBeInTheDocument();
    expect(rows.getByText("Came with them:")).toBeInTheDocument();
    expect(rows.getAllByRole("link", { name: "Passport" }).some((link) => link.getAttribute("href") === `${tabPath}/documents/${passportId}`)).toBe(true);
    expect(rows.queryByText(mayAsk)).not.toBeInTheDocument();
    expect(rows.queryByRole("button", { name: "Record the request" })).not.toBeInTheDocument();
    expect(rows.queryByRole("link", { name: "Record the receipt" })).not.toBeInTheDocument();
  });

  it("says that the arrangement ended", async () => {
    renderAt(tabPath, withVerification(relianceVerification("NotRequested", {}, "2027-09-30")));

    const rows = await relianceRows();
    expect(rows.getByText("The arrangement ended on 2027-09-30.")).toBeInTheDocument();
  });

  it("offers no button under a withdrawn verification", async () => {
    const withdrawn = relianceVerification("NotRequested", {
      withdrawn: { by: { id: "x", name: "Taylor Admin" }, at: "2027-03-09T00:00:00Z", reason: "Wrong Customer." },
    });
    renderAt(tabPath, withVerification(withdrawn));

    const rows = await relianceRows();
    expect(rows.getByText("Verification records not requested.")).toBeInTheDocument();
    expect(rows.queryByRole("button", { name: "Record the request" })).not.toBeInTheDocument();
    expect(rows.queryByRole("link", { name: "Record the receipt" })).not.toBeInTheDocument();
  });

  it("offers the buttons while the record is submitted", async () => {
    renderAt(tabPath, { ...withVerification(), record: submitted() });

    const rows = await relianceRows();
    expect(rows.getByRole("button", { name: "Record the request" })).toBeInTheDocument();
    expect(rows.getByRole("link", { name: "Record the receipt" })).toBeInTheDocument();
  });

  it("draws nothing of reliance under another method", async () => {
    renderAt(tabPath, world({ evidence: evidence([passport()], [verification()]) }));

    await screen.findByText("In person");
    expect(screen.queryByText(/By reliance on/)).not.toBeInTheDocument();
    expect(screen.queryByText(/Verification records/)).not.toBeInTheDocument();
  });
});

describe("Record the request (adviser-portal-due-diligence-reliance RL10)", () => {
  it("asks for a day, opened on today, says a request is not undone, and sends it", async () => {
    const { requests } = renderAt(tabPath, withVerification(), (request) =>
      request.method === "POST" ? new Response(null, { status: 204 }) : undefined,
    );

    fireEvent.click(await screen.findByRole("button", { name: "Record the request" }));
    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByLabelText("Requested on")).toHaveValue(today());
    expect(within(dialog).getByText("A request is not undone.")).toBeInTheDocument();
    fireEvent.change(within(dialog).getByLabelText("Requested on"), { target: { value: "2027-03-10" } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Record the request" }));

    await waitFor(() => expect(requestsTo(requests, "POST", requestPath)).toHaveLength(1));
    expect(JSON.parse(await requestsTo(requests, "POST", requestPath)[0].clone().text())).toEqual({ requestedOn: "2027-03-10" });
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
  });

  it("shows errors.RequestedOn at the field, and errors.Records with a read of the evidence", async () => {
    let answer = problem(400, { errors: { RequestedOn: ["Enter a day that is not in the future."] } });
    const { requests } = renderAt(tabPath, withVerification(), (request) => (request.method === "POST" ? answer : undefined));

    fireEvent.click(await screen.findByRole("button", { name: "Record the request" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "Record the request" }));
    expect(await within(dialog).findByText("Enter a day that is not in the future.")).toBeInTheDocument();

    const reads = () => requestsTo(requests, "GET", `${dd}/evidence`).length;
    const before = reads();
    answer = problem(400, { errors: { Records: ["The verification records were requested already."] } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Record the request" }));
    expect(await within(dialog).findByText("The verification records were requested already.")).toBeInTheDocument();
    await waitFor(() => expect(reads()).toBeGreaterThan(before));
  });
});

describe("the form of a receipt (adviser-portal-due-diligence-reliance RL10)", () => {
  it("lists the documents the verification does not rest on, marks the note required while none is ticked, and sends the receipt", async () => {
    const restsOnPassport = relianceVerification("Requested", { documents: [passportId] });
    const { requests, router } = renderAt(receiptPath, withVerification(restsOnPassport), (request) =>
      request.method === "POST" ? new Response(null, { status: 204 }) : undefined,
    );

    expect(await screen.findByLabelText("Received on")).toHaveValue(today());
    expect(screen.getByText("Record each document that came and add its copy first, on the page of the party. Then tick it here.")).toBeInTheDocument();
    expect(screen.getByText("The verification rests on these documents from then on. They and their copies can no longer be removed.")).toBeInTheDocument();
    expect(screen.getByText("A receipt is not undone.")).toBeInTheDocument();
    const documents = screen.getByRole("group", { name: "Documents that came" });
    expect(within(documents).getAllByRole("checkbox")).toHaveLength(1);
    expect(within(documents).getByLabelText("Driver licence, Class 1, ****1234")).toBeInTheDocument();
    expect(screen.getByLabelText("Note (required)")).toBeInTheDocument();
    expect(screen.getByText("What came.")).toBeInTheDocument();

    fireEvent.click(within(documents).getByLabelText("Driver licence, Class 1, ****1234"));
    expect(screen.getByLabelText("Note")).toBeInTheDocument();
    fireEvent.change(screen.getByLabelText("Received on"), { target: { value: "2027-03-12" } });
    expect(screen.getByText("You are stating that the verification records of Kauri Wealth Limited came on 2027-03-12.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(requestsTo(requests, "POST", receivePath)).toHaveLength(1));
    expect(JSON.parse(await requestsTo(requests, "POST", receivePath)[0].clone().text())).toEqual({
      receivedOn: "2027-03-12",
      documents: [licenceId],
      note: null,
    });
    await waitFor(() => expect(router.state.location.pathname).toBe(tabPath));
  });

  it("returns to the page of the party it was opened from", async () => {
    const { router } = renderAt(`${receiptPath}?party=${partyId}`, withVerification(), (request) =>
      request.method === "POST" ? new Response(null, { status: 204 }) : undefined,
    );

    fireEvent.change(await screen.findByLabelText("Note (required)"), { target: { value: "The report came; no copy." } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(router.state.location.pathname).toBe(`${tabPath}/parties/${partyId}`));
  });

  it("shows a 400 at its field and errors.Records over the form", async () => {
    renderAt(receiptPath, withVerification(), (request) =>
      request.method === "POST"
        ? problem(400, { errors: { Note: ["Say what came."], Records: ["The verification records were received already."] } })
        : undefined,
    );

    fireEvent.click(await screen.findByRole("button", { name: "Save" }));

    expect(await screen.findByText("Say what came.")).toBeInTheDocument();
    expect(screen.getByText("The verification records were received already.")).toBeInTheDocument();
  });

  it.each([
    ["not by reliance", verification({ id: relianceVerificationId }), "This verification does not rest on another firm."],
    [
      "withdrawn",
      relianceVerification("NotRequested", { withdrawn: { by: { id: "x", name: "Taylor Admin" }, at: "2027-03-09T00:00:00Z", reason: "Wrong." } }),
      "This verification was withdrawn.",
    ],
    ["with its records received", relianceVerification("Received"), "The verification records of this verification were received."],
  ])("shows the sentence and no form for a verification %s", async (_case, item, sentence) => {
    renderAt(receiptPath, withVerification(item));

    expect(await screen.findByText(sentence)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Save" })).not.toBeInTheDocument();
  });

  it("shows Not found for a verification the evidence does not have", async () => {
    renderAt(`${tabPath}/verifications/${verificationId}/records`, world({ evidence: evidence([passport()], []) }));

    expect(await screen.findByText("Not found")).toBeInTheDocument();
  });

  it("shows the header of the Customer and the tabs with Due diligence current", async () => {
    renderAt(receiptPath, withVerification());

    expect(await screen.findByLabelText("Received on")).toBeInTheDocument();
    expect(screen.getByRole("heading", { level: 1, name: "Jordan Lee" })).toBeInTheDocument();
    const nav = screen.getByRole("navigation", { name: "Customer pages" });
    expect(within(nav).getByRole("link", { name: "Due diligence" })).toHaveAttribute("aria-current", "page");
  });
});
