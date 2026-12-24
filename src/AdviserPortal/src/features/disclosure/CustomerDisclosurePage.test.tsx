import { screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import type { CustomerDisclosures } from "@/features/disclosure/disclosureApi";
import { formatInstant } from "@/shared/time/instant";
import { admin, advicePath, adviser, customerId, disclosuresPath, nothingDisclosed, officer } from "@/test/advice";
import {
  alexId,
  allGiven,
  disclosureWorld,
  event,
  feesChanged,
  feesNote,
  firstLineId,
  nothingGiven,
  renderDisclosure,
  secondLineId,
  secondWrittenAt,
  thirdWrittenAt,
  withdrawnLine,
  withdrawnLineId,
} from "@/test/disclosure";
import { sent } from "@/test/dueDiligence";
import { problem, stubBrowser } from "@/test/fees";

// adviser-portal-disclosure "The page of a Customer's disclosure" (DS14 to DS17).

const pagePath = `${advicePath}/disclosure`;
const lineHref = (id: string) => `${pagePath}/${id}`;

function open(disclosures: CustomerDisclosures = feesChanged(), me = admin()) {
  return renderDisclosure(me, pagePath, disclosureWorld({ disclosures }));
}

async function block(title: string) {
  return within((await screen.findByRole("heading", { name: title })).closest("section") as HTMLElement);
}

const cells = (row: HTMLElement) => within(row).getAllByRole("cell").map((cell) => cell.textContent);

/** The rows of a table that hold cells, without its heads and the headings of its stages. */
const rows = (table: HTMLElement) => within(table).getAllByRole("row").filter((row) => within(row).queryAllByRole("cell").length > 0);

function rowOf(table: HTMLElement, name: string) {
  return rows(table).find((row) => cells(row)[0] === name) as HTMLElement;
}

describe("the table of the firm's statement (adviser-portal-disclosure DS14, DS15)", () => {
  beforeEach(() => stubBrowser(pagePath));

  it("reads the disclosure of the Customer and nothing else, and shows the summary of the section without its link", async () => {
    const { requests } = open();

    const summary = await block("Summary");
    expect(summary.getByText("When the nature and scope of the advice is known: not all given.")).toBeInTheDocument();
    expect(summary.getByText("Changed since it was given: Fees.")).toBeInTheDocument();
    expect(summary.getByText("2 disclosure lines. The latest was given on 2026-12-29.")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Open the disclosure" })).not.toBeInTheDocument();
    expect(sent(requests).sort()).toEqual([`GET /users/customers/${customerId}`, `GET ${disclosuresPath}`]);
    expect(screen.getByRole("link", { name: "Back to Advice" })).toHaveAttribute("href", advicePath);
  });

  it("shows a row for each section under the heading of its stage, with its state and the line it was given by", async () => {
    open();

    const table = await screen.findByRole("table", { name: "Your firm's statement" });
    expect(screen.getByRole("link", { name: "Your firm's statement, version 3" })).toHaveAttribute("href", "/disclosure-statement");
    expect(within(table).getAllByRole("columnheader").map((head) => head.textContent)).toEqual(["Section", "State", "Given", "Changed since"]);
    expect(within(table).getAllByRole("rowheader").map((head) => head.textContent)).toEqual([
      "When the nature and scope of the advice is known",
      "With the advice",
    ]);
    expect(rows(table).map(cells)).toEqual([
      ["Products and providers", "Given", "2026-12-23, version 1", "—"],
      ["Limits of the advice", "Given", "2026-12-23, version 1", "—"],
      [
        "Fees",
        "Changed since it was given",
        "2026-12-23, version 1",
        `Version 2, written ${formatInstant(secondWrittenAt)}: ${feesNote}`,
      ],
      ["Conflicts of interest and incentives", "Given", "2026-12-23, version 1", "—"],
      ["Complaints and dispute resolution", "Given", "2026-12-29, version 1", "—"],
      ["Duties", "Given", "2026-12-29, version 1", "—"],
    ]);
    expect(within(rowOf(table, "Fees")).getByRole("link")).toHaveAttribute("href", lineHref(firstLineId));
    expect(within(rowOf(table, "Duties")).getByRole("link")).toHaveAttribute("href", lineHref(secondLineId));
  });

  it("shows a dash for a section that was not given", async () => {
    open(nothingGiven());

    const table = await screen.findByRole("table", { name: "Your firm's statement" });
    expect(cells(rowOf(table, "Fees"))).toEqual(["Fees", "Not given", "—", "—"]);
  });

  it("shows each change with its note, or that it has none", async () => {
    const changes = [
      { version: 2, writtenAt: secondWrittenAt, changeNote: feesNote },
      { version: 3, writtenAt: thirdWrittenAt, changeNote: null },
    ];
    open(feesChanged({}, { changes }));

    const row = rowOf(await screen.findByRole("table", { name: "Your firm's statement" }), "Fees");
    expect(within(row).getByText(`Version 2, written ${formatInstant(secondWrittenAt)}: ${feesNote}`)).toBeInTheDocument();
    expect(within(row).getByText(`Version 3, written ${formatInstant(thirdWrittenAt)}. No note.`)).toBeInTheDocument();
  });

  it("says on the row of the fees that a new fee schedule took effect, only when one did", async () => {
    open(feesChanged({}, { feeScheduleChangedOn: "2027-04-01" }));

    const table = await screen.findByRole("table", { name: "Your firm's statement" });
    const sentence =
      "A new advisory fee schedule took effect on 2027-04-01, after the customer was given this section. The state does not change by it: your firm writes a new version when it holds that the change is material.";
    expect(within(rowOf(table, "Fees")).getByText(sentence)).toBeInTheDocument();
  });

  it("does not say it when no schedule changed", async () => {
    open();

    await screen.findByRole("table", { name: "Your firm's statement" });
    expect(screen.queryByText(/A new advisory fee schedule took effect/)).not.toBeInTheDocument();
  });

  it("names the sections that have no text", async () => {
    open();

    expect(
      await screen.findByText("Not listed, because your firm's statement has no text for them: Reliability events of the firm."),
    ).toBeInTheDocument();
  });

  it("names none when each section has a text", async () => {
    const reliability = { ...allGiven().sections[0], section: "Reliability" };
    open(allGiven({ sections: [...allGiven().sections, reliability] }));

    await screen.findByRole("table", { name: "Your firm's statement" });
    expect(screen.queryByText(/^Not listed/)).not.toBeInTheDocument();
  });

  it("leaves the table out while the firm has no statement", async () => {
    open(nothingDisclosed);

    expect(await screen.findByText("Your firm has no disclosure statement yet.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Your firm's statement" })).toHaveAttribute("href", "/disclosure-statement");
    expect(screen.queryByRole("table", { name: "Your firm's statement" })).not.toBeInTheDocument();
    expect(screen.queryByText(/^Not listed/)).not.toBeInTheDocument();
  });

  it("says that the disclosure could not be read", async () => {
    renderDisclosure(admin(), pagePath, undefined, (request) => (request.url.endsWith("/disclosures") ? problem(500, {}) : undefined));

    expect(await screen.findByText("The disclosure of this customer could not be read.")).toBeInTheDocument();
  });
});

describe("the statement about the adviser of the Customer (adviser-portal-disclosure DS16)", () => {
  beforeEach(() => stubBrowser(pagePath));
  const title = "The statement about the customer's adviser";
  const now = "This is the adviser the customer is assigned to now. A line that names another adviser does not count here.";

  it("shows the name, the state, the line it was given by and the two sentences", async () => {
    open();

    const part = await block(title);
    expect(part.getByText("Alex Adviser: Given")).toBeInTheDocument();
    expect(part.getByRole("link", { name: "Given on 2026-12-23, version 1" })).toHaveAttribute("href", lineHref(firstLineId));
    expect(part.getByText("Alex Adviser is a financial adviser and gives advice on behalf of your firm.")).toBeInTheDocument();
    expect(part.getByText("Your firm states no reliability event for Alex Adviser.")).toBeInTheDocument();
    expect(part.getByText("Version 1, last changed materially in version 1")).toBeInTheDocument();
    expect(part.getByText(now)).toBeInTheDocument();
  });

  it("shows the events of a statement that changed since it was given", async () => {
    const changed = { ...allGiven().adviser, version: 2, changedIn: 2, reliability: event, state: "Changed" };
    open(allGiven({ natureAndScope: "Incomplete", adviser: changed }));

    const part = await block(title);
    expect(part.getByText("Alex Adviser: Changed since it was given")).toBeInTheDocument();
    expect(part.getByText("Reliability events")).toBeInTheDocument();
    expect(part.getByText(/A finding of the Disciplinary Committee/).textContent).toBe(event);
    expect(part.getByRole("link", { name: "Given on 2026-12-23, version 1" })).toBeInTheDocument();
  });

  it("shows no line for a statement that was not given", async () => {
    open(nothingGiven());

    const part = await block(title);
    expect(part.getByText("Alex Adviser: Not given")).toBeInTheDocument();
    expect(part.queryByRole("link")).not.toBeInTheDocument();
  });

  it.each([
    ["a TenantAdmin", admin(), true],
    ["an Adviser", adviser(), false],
    ["a ComplianceOfficer", officer(), false],
  ])("says to %s that no statement is written, with a link only for who writes it", async (_who, me, writes) => {
    open(nothingDisclosed, me);

    const part = await block(title);
    expect(part.getByText("Alex Adviser: No statement written")).toBeInTheDocument();
    expect(part.getByText("Your firm has written no statement about Alex Adviser.")).toBeInTheDocument();
    expect(part.queryByText(/financial adviser/)).not.toBeInTheDocument();
    expect(part.getByText(now)).toBeInTheDocument();
    if (writes) {
      expect(part.getByRole("link", { name: "Write it" })).toHaveAttribute("href", `/advisers/${alexId}`);
      expect(part.queryByText("A TenantAdmin of your firm writes it.")).not.toBeInTheDocument();
    } else {
      expect(part.queryByRole("link")).not.toBeInTheDocument();
      expect(part.getByText("A TenantAdmin of your firm writes it.")).toBeInTheDocument();
    }
  });
});

describe("the table of the disclosure lines (adviser-portal-disclosure DS17)", () => {
  beforeEach(() => stubBrowser(pagePath));

  it("lists every line of the read, with a withdrawn one in muted text", async () => {
    open(allGiven({ lines: [withdrawnLine, ...allGiven().lines] }));

    const table = await screen.findByRole("table", { name: "Disclosure lines" });
    expect(within(table).getAllByRole("columnheader").map((head) => head.textContent)).toEqual([
      "Given on",
      "How",
      "What",
      "Acknowledged",
      "Recorded",
      "Status",
    ]);
    expect(rows(table).map(cells)).toEqual([
      [
        "2027-01-15",
        "In person, not in writing",
        "Products and providers (version 1)",
        "—",
        `${formatInstant("2027-01-15T02:00:00Z")} by Pat Admin`,
        "Withdrawn",
      ],
      [
        "2026-12-29",
        "Email, in writing",
        "Complaints and dispute resolution, Duties (version 1)",
        "—",
        `${formatInstant("2026-12-29T03:25:00Z")} by Alex Adviser`,
        "",
      ],
      [
        "2026-12-23",
        "Email, in writing",
        "Products and providers, Limits of the advice, Fees, Conflicts of interest and incentives (version 1)The statement about Alex Adviser, version 1",
        "2026-12-24",
        `${formatInstant("2026-12-23T04:10:00Z")} by Alex Adviser`,
        "",
      ],
    ]);
    expect(rows(table).map((row) => row.classList.contains("text-muted-foreground"))).toEqual([true, false, false]);
    expect(rows(table).map((row) => within(row).getByRole("link").getAttribute("href"))).toEqual([
      lineHref(withdrawnLineId),
      lineHref(secondLineId),
      lineHref(firstLineId),
    ]);
  });

  it("says that there is none yet", async () => {
    open(nothingGiven());

    expect(await screen.findByText("No disclosure line yet.")).toBeInTheDocument();
    expect(screen.queryByRole("table", { name: "Disclosure lines" })).not.toBeInTheDocument();
  });

  it.each([
    ["a TenantAdmin", admin(), true],
    ["an Adviser", adviser(), true],
    ["a ComplianceOfficer", officer(), false],
  ])("offers a new line to %s only when the role may write", async (_who, me, mayWrite) => {
    open(allGiven(), me);

    await screen.findByRole("table", { name: "Disclosure lines" });
    const record = screen.queryByRole("link", { name: "Record a disclosure" });
    if (mayWrite) {
      expect(record).toHaveAttribute("href", `${pagePath}/new`);
    } else {
      expect(record).not.toBeInTheDocument();
    }
  });
});
