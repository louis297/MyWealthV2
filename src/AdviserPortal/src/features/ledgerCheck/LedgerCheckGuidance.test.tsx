import { screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { LedgerCheckPage } from "@/features/ledgerCheck/LedgerCheckPage";
import {
  cashBelowZero,
  check,
  checkPath,
  costDiffers,
  e3,
  fault,
  m1,
  tenant,
  tenantPath,
} from "@/features/ledgerCheck/ledgerFixtures";
import type { LedgerCheck } from "@/features/ledgerCheck/ledgerApi";
import { feeUser, json, renderFees, stubBrowser, type Handler } from "@/test/fees";
import { numericColumns, numericOnly } from "@/test/numeric";

function server(answer: LedgerCheck, closedThrough: string | null = null): Handler {
  return (request) => {
    const path = new URL(request.url).pathname;
    if (request.method === "GET" && path === `/api${tenantPath}`) {
      return json(tenant(closedThrough));
    }
    if (request.method === "GET" && path === `/api${checkPath}`) {
      return json(answer);
    }
    return undefined;
  };
}

function renderPage(answer: LedgerCheck, closedThrough: string | null = null) {
  return renderFees(feeUser(), [{ path: "/ledger-check", element: <LedgerCheckPage /> }], "/ledger-check", server(answer, closedThrough));
}

async function readDone() {
  await screen.findByText(/^Read 2026-11-29 15:10\./);
}

const faultOpen =
  "The cost of this holding is not known, and new entries on it are refused. Reverse the transaction at the fault and enter it again with the right date, or enter the transaction that is missing before it. Correct it before you close through 2026-06-01 UTC or a later day.";
const faultClosed =
  "The cost of this holding is not known, and new entries on it are refused. The fault is in the closed period (closed through 2026-06-30 UTC). It cannot be corrected until the close date is moved back.";
const faultCustodial = "A fault on a Custodial account is not expected. Report it to the platform team.";
const rowDiffersSentence = "The Holdings row is not the sum of its legs. This is not expected. Report it to the platform team.";
const costDiffersSentence =
  "The stored cost of a sale or a transfer out is not its cost in date order. No quantity and no cash is wrong. The platform team puts it right with a ledger repair: ask them, and name this account and this instrument.";
const cashOpen =
  "Enter the deposit or the transfer in that is missing before this step, or reverse this transaction and enter it again with the right date. Correct it before you close through 2026-06-01 UTC or a later day.";
const cashClosed = "In the closed period (closed through 2026-06-30 UTC). It cannot be corrected until the close date is moved back.";
const cashCustodial = "Not expected on a Custodial account. Report it to the platform team.";

describe("LedgerCheckPage, what to do and the closed period", () => {
  beforeEach(() => {
    stubBrowser("/ledger-check");
  });

  it("says what to do about a fault in the open period, with its UTC day (LC6)", async () => {
    renderPage(check({ holdings: [fault()], accounts: [] }));

    expect(await screen.findByText(faultOpen)).toBeInTheDocument();
  });

  it("says that a fault in the closed period waits for a reopening, with a link to Period close (LC6)", async () => {
    renderPage(check({ holdings: [fault()], accounts: [] }), "2026-06-30");

    const sentence = await screen.findByText(faultClosed);
    expect(within(sentence.parentElement!).getByRole("link", { name: "Period close" })).toHaveAttribute("href", "/period-close");
  });

  it("asks to report a fault on a Custodial account, in either period (LC6)", async () => {
    renderPage(check({ holdings: [fault({ account: m1 })], accounts: [] }), "2026-06-30");

    expect(await screen.findByText(faultCustodial)).toBeInTheDocument();
    expect(screen.queryByText(faultClosed)).not.toBeInTheDocument();
  });

  it("asks to report a Holdings row that differs, before the sentence of a cost that differs (LC6)", async () => {
    renderPage(check({ holdings: [costDiffers({ projectionAgrees: false })], accounts: [] }));

    expect(await screen.findByText(rowDiffersSentence)).toBeInTheDocument();
    expect(screen.queryByText(costDiffersSentence)).not.toBeInTheDocument();
  });

  it("says that the platform team repairs a cost that differs (LC6)", async () => {
    renderPage(check({ holdings: [costDiffers()], accounts: [] }));

    expect(await screen.findByText(costDiffersSentence)).toBeInTheDocument();
  });

  it("has numeric cells in the balance now, the amount and the balance after (adviser-portal-page-pass PP4)", async () => {
    renderPage(check({ holdings: [], accounts: [cashBelowZero()] }));

    const table = await screen.findByRole("table", { name: "Cash below 0" });
    expect(numericColumns(table)).toEqual(numericOnly(["Balance now", "Amount", "Balance after"]));
  });

  it("lists the Accounts with cash below 0 with their first step and what to do (LC8)", async () => {
    renderPage(check({ holdings: [], accounts: [cashBelowZero(), cashBelowZero({ account: m1 })] }));

    const table = await screen.findByRole("table", { name: "Cash below 0" });
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Account",
      "Balance now",
      "First step below 0",
      "Amount",
      "Balance after",
      "What to do",
    ]);
    const rows = within(table).getAllByRole("row").slice(1);
    const cells = within(rows[0]).getAllByRole("cell").map((cell) => cell.textContent);
    expect(cells).toEqual([
      "E3External",
      "600.00 USD",
      "2026-06-01 14:00TransferOutOpen",
      "-400.00 USD",
      "-400.00 USD",
      cashOpen,
    ]);
    expect(within(rows[0]).getByRole("link", { name: "E3" })).toHaveAttribute("href", `/accounts/${e3.id}`);
    expect(within(rows[0]).getByRole("link", { name: "Open" })).toHaveAttribute(
      "href",
      "/transactions/t3000004-0000-0000-0000-000000000004",
    );
    expect(within(rows[0]).getAllByText("-400.00 USD")[1]).toHaveClass("text-destructive");
    expect(within(rows[1]).getByText(cashCustodial)).toBeInTheDocument();
    expect(screen.getByText("Only the first step below 0 of each account is shown. Check again after a correction.")).toBeInTheDocument();
  });

  it("says that no cash balance was below 0 (LC8)", async () => {
    renderPage(check({ holdings: [costDiffers()], accounts: [] }));

    expect(await screen.findByText("No cash balance was below 0.")).toBeInTheDocument();
  });

  it("marks the last instant of the close date as closed and the first open instant as open (LC9)", async () => {
    const closedFault = fault({ fault: { ...fault().fault!, bookedAt: "2026-03-31T23:59:59Z" } });
    const openFault = fault({
      account: { ...e3, id: "a6666666-6666-6666-6666-666666666666", name: "E6" },
      fault: { ...fault().fault!, bookedAt: "2026-04-01T00:00:00Z" },
    });
    const closedCash = cashBelowZero({ firstBelowZero: { ...cashBelowZero().firstBelowZero, bookedAt: "2026-03-31T23:59:59Z" } });
    const openCash = cashBelowZero({
      account: { ...e3, id: "a6666666-6666-6666-6666-666666666666", name: "E6" },
      firstBelowZero: { ...cashBelowZero().firstBelowZero, bookedAt: "2026-04-01T00:00:00Z" },
    });
    renderPage(check({ holdings: [closedFault, openFault], accounts: [closedCash, openCash] }), "2026-03-31");

    await readDone();
    expect(screen.getByText(faultClosed.replace("2026-06-30", "2026-03-31"))).toBeInTheDocument();
    expect(screen.getByText(faultOpen.replace("2026-06-01", "2026-04-01"))).toBeInTheDocument();
    expect(screen.getByText(cashClosed.replace("2026-06-30", "2026-03-31"))).toBeInTheDocument();
    expect(screen.getByText(cashOpen.replace("2026-06-01", "2026-04-01"))).toBeInTheDocument();
  });

  it("names the UTC day of every fault and cash step when no period is closed (LC9)", async () => {
    renderPage(check({ holdings: [fault()], accounts: [cashBelowZero()] }));

    expect(await screen.findByText(faultOpen)).toBeInTheDocument();
    expect(screen.getByText(cashOpen)).toBeInTheDocument();
  });

  it("counts the faults and the cash steps of the open period before a close (LC10)", async () => {
    renderPage(check());

    expect(
      await screen.findByText(
        "1 fault and 1 cash balance below 0 are in the open period. Correct them before you close a period that holds them. After a close they cannot be corrected until the close date is moved back, and the date cannot always be moved back.",
      ),
    ).toBeInTheDocument();
    // visual language VL8: a warning box has the fill and the text colour of the attention tone.
    expect(screen.getByText("Before you close").parentElement).toHaveClass("bg-status-attention", "text-status-attention-foreground");
  });

  it("leaves a count of 0 out of the sentence (LC10)", async () => {
    renderPage(
      check({
        holdings: [fault(), fault({ account: { ...e3, id: "a6666666-6666-6666-6666-666666666666", name: "E6" } }), costDiffers()],
        accounts: [],
      }),
    );

    expect(
      await screen.findByText(
        "2 faults are in the open period. Correct them before you close a period that holds them. After a close they cannot be corrected until the close date is moved back, and the date cannot always be moved back.",
      ),
    ).toBeInTheDocument();
  });

  it("shows no block when only costs differ, or when every fault and cash step is closed (LC10)", async () => {
    renderPage(check({ holdings: [costDiffers()], accounts: [] }));
    await readDone();
    expect(screen.queryByText(/are in the open period/)).not.toBeInTheDocument();
  });

  it("shows no block when every fault and cash step is in the closed period (LC10)", async () => {
    renderPage(check(), "2026-06-30");
    await readDone();
    expect(screen.queryByText(/in the open period/)).not.toBeInTheDocument();
  });
});
