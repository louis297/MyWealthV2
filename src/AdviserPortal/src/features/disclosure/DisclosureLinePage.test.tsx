import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { today } from "@/features/advice/adviceParts";
import type { DisclosureLine } from "@/features/disclosure/disclosureApi";
import { formatInstant } from "@/shared/time/instant";
import { admin, advicePath, adviser, disclosuresPath, officer, sentBody } from "@/test/advice";
import { chooseOption } from "@/test/chooseOption";
import {
  alexRef,
  disclosureLine,
  disclosureWorld,
  event,
  firstLineId,
  pat,
  renderDisclosure,
  secondLineId,
  texts,
} from "@/test/disclosure";
import { json, problem, requestsTo, stubBrowser } from "@/test/fees";

// adviser-portal-disclosure "The page of one line" (DS23 to DS25).

const pagePath = `${advicePath}/disclosure/${firstLineId}`;
const linePath = `${disclosuresPath}/${firstLineId}`;
const acknowledge = "Record the acknowledgement";
const inForce = "The customer reads this line in their portal, with these texts, without the notes and without who recorded it.";

const acknowledgement = {
  on: "2026-12-24",
  channel: "Phone",
  note: "Said so when we spoke.",
  recordedBy: pat,
  recordedAt: "2026-12-24T01:00:00Z",
};
const withdrawal = { by: pat, at: "2026-12-30T02:00:00Z", note: "Recorded under the wrong customer." };

const open = (line: DisclosureLine = disclosureLine(), me = admin()) => renderDisclosure(me, pagePath, disclosureWorld({ line }));

/** Renders the page over a line that each write changes to `after`, and answers a write with `answer`. */
function openOver(after: Partial<DisclosureLine>, answer: () => Response) {
  let line = disclosureLine();
  return renderDisclosure(admin(), pagePath, disclosureWorld(), (request) => {
    const path = new URL(request.url).pathname.replace(/^\/api/, "");
    if (request.method === "POST") {
      line = disclosureLine(after);
      return answer();
    }
    return path === linePath ? json(line) : undefined;
  });
}

const noContent = () => new Response(null, { status: 204 });
const dialog = () => within(screen.getByRole("dialog"));

/** The buttons of the line, without those of the header of the Customer. */
function buttonsOfTheLine() {
  const section = screen.getByRole("heading", { name: "Disclosure of 2026-12-23" }).closest("section") as HTMLElement;
  return within(section).queryAllByRole("button").map((button) => button.textContent);
}

describe("the page of a disclosure line (adviser-portal-disclosure DS23)", () => {
  beforeEach(() => stubBrowser(pagePath));

  it("shows how it was given, the texts of the version it names, the rates of its day and the statement about the Adviser", async () => {
    open();

    expect(await screen.findByRole("heading", { name: "Disclosure of 2026-12-23" })).toBeInTheDocument();
    expect(screen.getByText("Given on 2026-12-23, Email.")).toBeInTheDocument();
    expect(screen.getByText("In writing")).toBeInTheDocument();

    expect(screen.getByRole("heading", { name: "The statement of North Advisory, version 1" })).toBeInTheDocument();
    const names = ["Products and providers", "Limits of the advice", "Fees", "Conflicts of interest and incentives"];
    const headings = screen.getAllByRole("heading").map((heading) => heading.textContent ?? "");
    expect(headings.filter((heading) => names.includes(heading))).toEqual(names);
    expect(screen.getByText(/^We give advice on our own model portfolios/).textContent).toBe(texts.Products);
    expect(screen.queryByRole("heading", { name: "Duties" })).not.toBeInTheDocument();

    expect(screen.getByRole("heading", { name: "Advisory fee rates on 2026-12-23" })).toBeInTheDocument();
    const rates = within(screen.getByRole("table", { name: "NZD, from 2026-01-18" }));
    expect(rates.getAllByRole("row").slice(1).map((row) => within(row).getAllByRole("cell").map((cell) => cell.textContent))).toEqual([
      ["0", "1%"],
      ["500,000", "0.75%"],
    ]);

    expect(screen.getByRole("heading", { name: "The statement about Alex Adviser, version 1" })).toBeInTheDocument();
    expect(screen.getByText("Alex Adviser is a financial adviser and gives advice on behalf of your firm.")).toBeInTheDocument();
    expect(screen.getByText("Your firm states no reliability event for Alex Adviser.")).toBeInTheDocument();

    expect(screen.getByText("Sent with the first email.")).toBeInTheDocument();
    expect(screen.getByText(`Recorded ${formatInstant("2026-12-23T04:10:00Z")} by Alex Adviser`)).toBeInTheDocument();
    expect(screen.getByText("No acknowledgement recorded.")).toBeInTheDocument();
    expect(screen.getByText(inForce)).toBeInTheDocument();
    expect(screen.queryByText(/Withdrawn/)).not.toBeInTheDocument();
    expect(buttonsOfTheLine()).toEqual([acknowledge, "Withdraw"]);
    expect(screen.getByRole("link", { name: "Back to the disclosure" })).toHaveAttribute("href", `${advicePath}/disclosure`);
  });

  it.each([
    [true, "Not in writing. The customer was told that it is available in writing on request."],
    [false, "Not in writing. The customer was not told that it is available in writing."],
  ])("says of a line that was not in writing whether it was offered (%s)", async (writtenOffered, words) => {
    open(disclosureLine({ inWriting: false, writtenOffered, channel: "Phone" }));

    expect(await screen.findByText(words)).toBeInTheDocument();
    expect(screen.getByText("Given on 2026-12-23, Phone.")).toBeInTheDocument();
  });

  it("leaves out what the line does not name", async () => {
    const { advisoryFeeSchedules: _rates, ...line } = disclosureLine({ adviser: null, note: null });
    open({ ...line, statement: { version: 1, sections: [{ section: "Duties", stage: "Advice", text: texts.Duties }] } });

    expect(await screen.findByText(texts.Duties)).toBeInTheDocument();
    expect(screen.queryByText(/Advisory fee rates/)).not.toBeInTheDocument();
    expect(screen.queryByText(/The statement about/)).not.toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Note" })).not.toBeInTheDocument();
  });

  it("shows a line of the statement about the Adviser only, by the name the line kept", async () => {
    const { advisoryFeeSchedules: _rates, ...line } = disclosureLine({ statement: null });
    open({ ...line, adviser: { ...alexRef, name: "Alex Former", version: 2, financialAdviser: false, reliability: event } });

    expect(await screen.findByRole("heading", { name: "The statement about Alex Former, version 2" })).toBeInTheDocument();
    expect(screen.getByText("Your firm states that Alex Former is not a financial adviser who gives advice on its behalf.")).toBeInTheDocument();
    expect(screen.getByText(/A finding of the Disciplinary Committee/).textContent).toBe(event);
    expect(screen.queryByText(/The statement of North Advisory/)).not.toBeInTheDocument();
  });

  it("says that the firm had no fee schedule on the day", async () => {
    open(disclosureLine({ advisoryFeeSchedules: [] }));

    expect(await screen.findByText("Your firm had no advisory fee schedule on that day.")).toBeInTheDocument();
  });

  it("shows the acknowledgement with its note and who recorded it", async () => {
    open(disclosureLine({ acknowledgement }));

    expect(await screen.findByText("The customer acknowledged it on 2026-12-24, Phone.")).toBeInTheDocument();
    expect(screen.getByText("Said so when we spoke.")).toBeInTheDocument();
    expect(screen.getByText(`Recorded ${formatInstant("2026-12-24T01:00:00Z")} by Pat Admin`)).toBeInTheDocument();
    expect(screen.queryByText("No acknowledgement recorded.")).not.toBeInTheDocument();
  });

  it("shows a withdrawn line with who withdrew it and why, and that it counts for nothing", async () => {
    open(disclosureLine({ withdrawn: withdrawal }));

    expect(
      await screen.findByText(`Withdrawn ${formatInstant("2026-12-30T02:00:00Z")} by Pat Admin: Recorded under the wrong customer.`),
    ).toBeInTheDocument();
    expect(screen.getByText("Withdrawn")).toBeInTheDocument();
    expect(screen.getByText("The customer no longer reads this line, and it counts for nothing.")).toBeInTheDocument();
    expect(screen.queryByText(inForce)).not.toBeInTheDocument();
    expect(buttonsOfTheLine()).toEqual([]);
  });

  it("shows Not found for a line that is not of this Customer", async () => {
    open(disclosureLine({ id: secondLineId }));

    expect(await screen.findByText("Not found")).toBeInTheDocument();
  });

  it("says that the line could not be read", async () => {
    renderDisclosure(admin(), pagePath, undefined, (request) => (request.url.endsWith(firstLineId) ? problem(500, {}) : undefined));

    expect(await screen.findByText("The disclosure line could not be read.")).toBeInTheDocument();
  });

  it("offers a ComplianceOfficer no action", async () => {
    open(undefined, officer());

    expect(await screen.findByText(inForce)).toBeInTheDocument();
    expect(buttonsOfTheLine()).toEqual([]);
  });
});

describe("Record the acknowledgement (adviser-portal-disclosure DS24)", () => {
  beforeEach(() => stubBrowser(pagePath));

  it("sends what the customer said, and reads the line again", async () => {
    const { requests } = openOver({ acknowledgement }, noContent);

    fireEvent.click(await screen.findByRole("button", { name: acknowledge }));
    expect(dialog().getByRole("heading", { name: acknowledge })).toBeInTheDocument();
    expect(
      dialog().getByText(
        "Record that the customer told your firm they received this. It is recorded once and cannot be changed: if it is wrong, the line is withdrawn and recorded again. The platform asks for no acknowledgement.",
      ),
    ).toBeInTheDocument();
    expect(dialog().getByText("The customer does not read this note.")).toBeInTheDocument();
    expect(dialog().getByLabelText("The customer said so on")).toHaveValue(today());
    expect(dialog().getByLabelText("The customer said so on")).toHaveAttribute("min", "2026-12-23");
    fireEvent.change(dialog().getByLabelText("The customer said so on"), { target: { value: "2026-12-24" } });
    await chooseOption("How", "Phone", dialog());
    fireEvent.change(dialog().getByLabelText("Note"), { target: { value: " " } });
    fireEvent.click(dialog().getByRole("button", { name: "Record" }));

    expect(await screen.findByText("The customer acknowledged it on 2026-12-24, Phone.")).toBeInTheDocument();
    expect(await sentBody(requests, "POST", `${linePath}/acknowledgement`)).toEqual({
      acknowledgedOn: "2026-12-24",
      channel: "Phone",
      note: null,
    });
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(screen.queryByRole("button", { name: acknowledge })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Withdraw" })).toBeInTheDocument();
  });

  it("keeps the dialog with the server's sentence after a 400, and reads the line again", async () => {
    const errors = { Status: ["The line has an acknowledgement."], AcknowledgedOn: ["AcknowledgedOn is before GivenOn."] };
    const { requests } = openOver({ acknowledgement }, () => problem(400, { errors }));

    fireEvent.click(await screen.findByRole("button", { name: acknowledge }));
    fireEvent.change(dialog().getByLabelText("Note"), { target: { value: "Typed." } });
    fireEvent.click(dialog().getByRole("button", { name: "Record" }));

    expect(await dialog().findByText("The line has an acknowledgement.")).toBeInTheDocument();
    expect(dialog().getByText("AcknowledgedOn is before GivenOn.")).toBeInTheDocument();
    expect(await screen.findByText("The customer acknowledged it on 2026-12-24, Phone.")).toBeInTheDocument();
    expect(dialog().getByLabelText("Note")).toHaveValue("Typed.");
    expect(requestsTo(requests, "GET", linePath)).toHaveLength(2);
  });

  it("is not offered for a line that has one", async () => {
    open(disclosureLine({ acknowledgement }), adviser());

    expect(await screen.findByRole("button", { name: "Withdraw" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: acknowledge })).not.toBeInTheDocument();
  });
});

describe("Withdraw (adviser-portal-disclosure DS25)", () => {
  beforeEach(() => stubBrowser(pagePath));

  it("asks for a note, sends it and shows the withdrawn line", async () => {
    const { requests } = openOver({ withdrawn: withdrawal }, noContent);

    fireEvent.click(await screen.findByRole("button", { name: "Withdraw" }));
    expect(
      dialog().getByText(
        "Withdraw a line that was recorded by mistake: under the wrong customer, twice, or with the wrong version. It then counts for nothing, and the customer no longer reads it. It stays on the file. An advice record that was given while it counted is not changed. A withdrawal cannot be taken back.",
      ),
    ).toBeInTheDocument();
    fireEvent.click(dialog().getByRole("button", { name: "Withdraw" }));
    expect(await dialog().findByText("Enter a note.")).toBeInTheDocument();
    expect(requests.filter((request) => request.method === "POST")).toEqual([]);

    fireEvent.change(dialog().getByLabelText("Note"), { target: { value: " Recorded under the wrong customer. " } });
    fireEvent.click(dialog().getByRole("button", { name: "Withdraw" }));

    expect(await screen.findByText("The customer no longer reads this line, and it counts for nothing.")).toBeInTheDocument();
    expect(await sentBody(requests, "POST", `${linePath}/withdraw`)).toEqual({ note: "Recorded under the wrong customer." });
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(buttonsOfTheLine()).toEqual([]);
  });

  it("keeps the dialog with the server's sentence after a 400, and reads the line again", async () => {
    openOver({ withdrawn: withdrawal }, () => problem(400, { errors: { Status: ["The line is withdrawn."] } }));

    fireEvent.click(await screen.findByRole("button", { name: "Withdraw" }));
    fireEvent.change(dialog().getByLabelText("Note"), { target: { value: "Typed." } });
    fireEvent.click(dialog().getByRole("button", { name: "Withdraw" }));

    expect(await dialog().findByText("The line is withdrawn.")).toBeInTheDocument();
    expect(await screen.findByText("The customer no longer reads this line, and it counts for nothing.")).toBeInTheDocument();
    expect(dialog().getByLabelText("Note")).toHaveValue("Typed.");
  });

  it.each([
    ["a server that fails", () => problem(500, { title: "An error occurred." })],
    ["a gateway with no answer", () => new Response("", { status: 502 })],
  ])("keeps the dialog and what was typed after %s, and says so", async (_what, answer) => {
    const { requests } = openOver({}, answer);

    fireEvent.click(await screen.findByRole("button", { name: "Withdraw" }));
    fireEvent.change(dialog().getByLabelText("Note"), { target: { value: "Typed." } });
    fireEvent.click(dialog().getByRole("button", { name: "Withdraw" }));

    expect(await dialog().findByText("The request failed.")).toBeInTheDocument();
    expect(dialog().getByLabelText("Note")).toHaveValue("Typed.");
    expect(requestsTo(requests, "GET", linePath)).toHaveLength(1);
  });
});
