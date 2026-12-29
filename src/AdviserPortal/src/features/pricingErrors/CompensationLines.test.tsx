import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { formatInstant } from "@/shared/time/instant";
import { chooseOption } from "@/test/chooseOption";
import { officer } from "@/test/complianceOfficer";
import { feeUser, json, problem } from "@/test/fees";
import { F, noContent, page, queriesTo, renderFund, requestsOf, sentTo, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";
import { appliedError, colleague, compensationLine, errorPath, fundWithUnit, linesCall, notice, pricingError } from "@/test/pricingErrors";

const appliedAt = "2026-12-28T13:00:55Z";
const at = formatInstant(appliedAt);
const table = () => screen.findByRole("table", { name: "Compensation lines" });
const open = (lines: unknown[], me = feeUser(), more: Record<string, unknown> = {}) =>
  renderFund(errorPath, { [F]: fundWithUnit(), [errorPath]: appliedError(), [linesCall]: page(lines), ...more }, me);
/** The cell "What was done" of the only line. */
const done = async () => (await table()).querySelectorAll("tbody td")[6] as HTMLElement;
const units = compensationLine({ remedy: "Units", expectedRemedy: null, transactionId: "t-1", appliedAt });
const paid = compensationLine({ remedy: "Payment", expectedRemedy: null, transactionId: "t-2", dealingSettlementId: "s-1", settled: false, appliedAt });
const outside = compensationLine({ id: "l-9", remedy: "OutsidePlatform", expectedRemedy: null, appliedAt });
const recordName = "Record a payment made outside the platform";

describe("The compensation lines of a pricing error (adviser-portal-fund-pricing-errors PE20)", () => {
  it("shows what each account got too little or too much, in the order of the read", async () => {
    open([
      compensationLine(),
      compensationLine({ id: "l-2", position: "Advantaged", loss: -27, units: null, amount: null, expectedRemedy: null }),
      compensationLine({ id: "l-3", position: "Unaffected", loss: 0, units: null, amount: null, expectedRemedy: null }),
      compensationLine({ id: "l-4", loss: 2.39, units: 2.1717, amount: 2.39, belowMinimum: true, expectedRemedy: null }),
    ]);

    const shown = await table();
    const who = ["Taylor Reid", "Taylor custodial NZD"];
    expect(tableRows(shown)).toEqual([
      ["Customer", "Account", "Position", "Difference", "Units short", "Amount", "What was done", "Notice"],
      [...who, "Got too little", "14.65 NZD", "13.3110", "14.65 NZD", "Expected: money into the accountDecided when the error is applied.", ""],
      [...who, "Got too much", "-27.00 NZD", "", "", "", ""],
      [...who, "No difference", "0.00 NZD", "", "", "", ""],
      [...who, "Got too little", "2.39 NZD", "2.1717", "2.39 NZD", "Below the least compensation: nothing is issued or paid", ""],
    ]);
    expect(numericColumns(shown)).toEqual(numericOnly(["Difference", "Units short", "Amount"]));
    expect(within(shown).getAllByRole("link", { name: "Taylor Reid" })[0]).toHaveAttribute("href", "/customers/c-1");
    expect(within(shown).getAllByRole("link", { name: "Taylor custodial NZD" })[0]).toHaveAttribute("href", "/accounts/a-1");
    expect(
      screen.getByText(
        "One line for each account that dealt at a price of this error, netted over its deals. An account that holds units when the error is applied is issued the units it is short of. One that holds none is paid the money into its account. One that takes no posting is paid by your firm outside the platform.",
      ),
    ).toBeInTheDocument();
    expect(screen.getByText("The platform stores a notice and sends it to nobody. Giving it to the person is your firm's to do.")).toBeInTheDocument();
  });

  it.each([
    ["Units", "Expected: units"],
    ["Payment", "Expected: money into the account"],
    ["OutsidePlatform", "Expected: the firm pays outside the platform"],
  ])("says what is expected of a line while it has no remedy: %s", async (expectedRemedy, words) => {
    open([compensationLine({ expectedRemedy })]);

    expect((await done()).textContent).toBe(`${words}Decided when the error is applied.`);
  });

  it("filters by position, by remedy and to those below the least compensation, from the first page", async () => {
    const { requests } = open([], feeUser(), { [linesCall]: () => json({ items: [compensationLine()], page: 1, pageSize: 20, totalCount: 45 }) });

    await table();
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(queriesTo(requests, linesCall)).toHaveLength(2));
    await table();
    await chooseOption("Position", "Got too little");
    await waitFor(() => expect(queriesTo(requests, linesCall)).toHaveLength(3));
    await chooseOption("Remedy", "Units issued");
    await waitFor(() => expect(queriesTo(requests, linesCall)).toHaveLength(4));
    fireEvent.click(screen.getByRole("checkbox", { name: "Below the least compensation only" }));
    await waitFor(() => expect(queriesTo(requests, linesCall)).toHaveLength(5));

    expect(queriesTo(requests, linesCall)).toEqual([
      { page: "1", pageSize: "20" },
      { page: "2", pageSize: "20" },
      { position: "Disadvantaged", page: "1", pageSize: "20" },
      { position: "Disadvantaged", remedy: "Units", page: "1", pageSize: "20" },
      { position: "Disadvantaged", remedy: "Units", belowMinimum: "true", page: "1", pageSize: "20" },
    ]);
  });

  it("says that nobody dealt at the price, or that no line matches", async () => {
    open([]);

    expect(await screen.findByText("Nobody dealt at a price of this error.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("checkbox", { name: "Below the least compensation only" }));
    expect(await screen.findByText("No line matches these filters.")).toBeInTheDocument();
  });
});

describe("What was done for a line (adviser-portal-fund-pricing-errors PE21)", () => {
  it("links a line that was issued units to its Transaction", async () => {
    open([units]);

    const cell = await done();
    expect(cell.textContent).toBe(`Units issued${at}Transaction`);
    expect(within(cell).getByRole("link", { name: "Transaction" })).toHaveAttribute("href", "/transactions/t-1");
  });

  it.each([
    [true, "The money has arrived"],
    [false, "The fund has not paid it yet"],
  ])("links a line that was paid to its Transaction and its settlement, settled %s", async (settled, words) => {
    open([{ ...paid, settled }]);

    const cell = await done();
    expect(cell.textContent).toBe(`Money paid into the account${at}${words}TransactionDealing settlement`);
    expect(within(cell).getByRole("link", { name: "Transaction" })).toHaveAttribute("href", "/transactions/t-2");
    expect(within(cell).getByRole("link", { name: "Dealing settlement" })).toHaveAttribute("href", `${F}/dealing/settlements/s-1`);
  });
});

describe("A payment made outside the platform (adviser-portal-fund-pricing-errors PE22)", () => {
  const record = `${linesCall}/l-9/record-payment`;

  it("is recorded with the rowVersion of the line", async () => {
    const { requests } = open([outside], feeUser(), { [`POST ${record}`]: noContent });

    const cell = await done();
    expect(within(cell).getByText("Your firm pays this person directly. No payment is recorded yet.")).toHaveClass("text-status-attention-foreground");
    fireEvent.click(within(cell).getByRole("button", { name: recordName }));
    const dialog = within(await screen.findByRole("dialog", { name: recordName }));
    expect(
      dialog.getByText(
        "14.65 NZD is owed to Taylor Reid. The platform moves no money for this line and checks nothing about the payment. A recorded payment cannot be changed.",
      ),
    ).toBeInTheDocument();
    fireEvent.click(dialog.getByRole("button", { name: "Record the payment" }));
    expect(await dialog.findByText("Enter the day it was paid.")).toBeInTheDocument();
    expect(dialog.getByText("Enter a note.")).toBeInTheDocument();
    fireEvent.change(dialog.getByLabelText("Paid on"), { target: { value: "2026-12-29" } });
    fireEvent.change(dialog.getByLabelText("Note"), { target: { value: " By cheque. " } });
    fireEvent.click(dialog.getByRole("button", { name: "Record the payment" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(await sentTo(requests, "POST", record)).toEqual({ paidOn: "2026-12-29", note: "By cheque.", rowVersion: "AAAL" });
    await waitFor(() => expect(queriesTo(requests, linesCall)).toHaveLength(2));
  });

  it("shows a 400 in the dialog, and reads the lines again after a 409", async () => {
    let stale = false;
    const { requests } = open([outside], feeUser(), {
      [`POST ${record}`]: () =>
        stale ? problem(409, { code: "stale_row_version" }) : problem(400, { errors: { PaidOn: ["Before it was applied."], Note: ["Too long."], "": ["Recorded."] } }),
    });

    fireEvent.click(within(await done()).getByRole("button", { name: recordName }));
    const dialog = within(await screen.findByRole("dialog", { name: recordName }));
    fireEvent.change(dialog.getByLabelText("Paid on"), { target: { value: "2026-12-01" } });
    fireEvent.change(dialog.getByLabelText("Note"), { target: { value: "By cheque." } });
    fireEvent.click(dialog.getByRole("button", { name: "Record the payment" }));
    for (const message of ["Before it was applied.", "Too long.", "Recorded."]) {
      expect(await dialog.findByText(message)).toBeInTheDocument();
    }
    stale = true;
    fireEvent.click(dialog.getByRole("button", { name: "Record the payment" }));

    expect(await screen.findByText("Another person changed this line. The lines are shown as they are now.")).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    await waitFor(() => expect(queriesTo(requests, linesCall)).toHaveLength(2));
  });

  it("shows a recorded payment with its person, and no action", async () => {
    const recordedAt = "2026-12-29T02:00:00Z";
    open([{ ...outside, paidOutside: { paidOn: "2026-12-29", note: "By cheque.", by: colleague, at: recordedAt } }]);

    const cell = await done();
    expect(cell.textContent).toBe(`Paid outside the platform on 2026-12-29: By cheque.Blair Admin, ${formatInstant(recordedAt)}`);
    expect(within(cell).queryByRole("button")).not.toBeInTheDocument();
  });

  it("offers a ComplianceOfficer no record of a payment", async () => {
    open([outside], officer());

    const cell = await done();
    expect(cell.textContent).toBe("Your firm pays this person directly. No payment is recorded yet.");
  });

  it("is recorded on a Closed fund too", async () => {
    open([outside], feeUser(), { [F]: fundWithUnit({}, { status: "Closed", isActive: false }) });

    expect(within(await done()).getByRole("button", { name: recordName })).toBeInTheDocument();
  });
});

describe("The notice of a line (adviser-portal-fund-pricing-errors PE23)", () => {
  const cellOfNotice = async () => (await table()).querySelectorAll("tbody td")[7] as HTMLElement;
  const withNotice = (status: string) => ({ ...units, documents: { notice: notice(status) } });

  it("downloads only when it was made", async () => {
    vi.stubGlobal("URL", Object.assign(URL, { createObjectURL: () => "blob:notice" }));
    const { requests } = open([withNotice("Succeeded")], feeUser(), { "/reports/executions/x-Succeeded/download": () => new Response("%PDF") });

    fireEvent.click(within(await cellOfNotice()).getByRole("button", { name: "Notice" }));

    await waitFor(() => expect(requestsOf(requests, "GET", "/reports/executions/x-Succeeded/download")).toHaveLength(1));
  });

  it.each([
    ["Queued", "Notice: Being made"],
    ["Running", "Notice: Being made"],
    ["Failed", "Notice: Could not be madeMake again"],
  ])("says the state of one that is %s", async (status, words) => {
    open([withNotice(status)]);

    expect((await cellOfNotice()).textContent).toBe(words);
  });

  it("is made again, and the lines are read again", async () => {
    const { requests } = open([withNotice("Failed")], feeUser(), { "POST /reports/executions/x-Failed/retry": () => json({ id: "x-2" }, 202) });

    fireEvent.click(within(await cellOfNotice()).getByRole("button", { name: "Make again" }));

    await waitFor(() => expect(queriesTo(requests, linesCall)).toHaveLength(2));
    expect(requestsOf(requests, "POST", "/reports/executions/x-Failed/retry")).toHaveLength(1);
  });

  it.each([
    ["Succeeded", "Notice: Made"],
    ["Running", "Notice: Being made"],
    ["Failed", "Notice: Could not be made"],
  ])("shows a ComplianceOfficer the state and no link: %s", async (status, words) => {
    open([withNotice(status)], officer());

    const cell = await cellOfNotice();
    expect(cell.textContent).toBe(words);
    expect(cell.querySelector("a, button")).toBeNull();
  });
});

describe("The lines of a draft (adviser-portal-fund-pricing-errors PE20)", () => {
  it("are read with the page", async () => {
    const { requests } = renderFund(errorPath, { [F]: fundWithUnit(), [errorPath]: pricingError(), [linesCall]: page([compensationLine()]) });

    await table();
    expect(queriesTo(requests, linesCall)).toEqual([{ page: "1", pageSize: "20" }]);
  });
});
