import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import * as reportDownload from "@/features/reports/reportDownload";
import { formatInstant } from "@/shared/time/instant";
import { officer } from "@/test/complianceOfficer";
import { adviser, feeUser, json, problem } from "@/test/fees";
import { fundId, fundName, noContent, requestsOf, sentTo } from "@/test/managedFunds";
import { A, customerId, instructionDetail, instructionId, renderDealing } from "@/test/unitDealing";

const path = `/dealing-instructions/${instructionId}`;
const title = (kind = "Application") => screen.findByRole("heading", { level: 1, name: new RegExp(`^${kind} for ${fundName} \\(EXBF\\)`) });
const grid = () => Object.fromEntries([...document.querySelectorAll("dt")].map((label) => [label.textContent, label.nextElementSibling?.textContent]));
const dealt = (overrides: Record<string, unknown> = {}) =>
  instructionDetail({
    status: "Dealt", canCancel: false, units: 958.5889, price: 1.0432, amount: 1000, settled: true, dealtAt: "2026-12-26T13:04:00Z", transactionId: "t-1",
    dealingSettlementId: "s-1", ...overrides,
  });
const confirmation = (status: string) => ({ documents: { confirmation: { executionId: "e-1", status } } });

afterEach(() => vi.restoreAllMocks());

describe("The page of an instruction (adviser-portal-fund-dealing UD14 to UD18)", () => {
  it("shows a waiting application, and cancels it after one question (UD14, UD15)", async () => {
    let cancelled = false;
    const { requests } = renderDealing(path, {
      [path]: () =>
        json(cancelled
          ? instructionDetail({ status: "Cancelled", canCancel: false, cancelledBy: { id: "p", name: "Pat Admin" }, cancelledAt: "2026-12-23T21:00:00Z" })
          : instructionDetail({ memo: "First application" })),
      [`POST ${path}/cancel`]: () => {
        cancelled = true;
        return noContent();
      },
    });

    expect(await title()).toHaveTextContent("Waiting for its price");
    expect(grid()).toEqual({
      Customer: "Mia Robinson",
      Account: "Mia units",
      "Asked for": "1,000.00 NZD",
      "Pricing day": "2026-12-24",
      "Cut-off": formatInstant("2026-12-24T02:00:00Z"),
      Entered: `${formatInstant("2026-12-23T20:15:00Z")} by Ann Adviser`,
      Memo: "First application",
    });
    expect(screen.getByRole("link", { name: "Mia Robinson" })).toHaveAttribute("href", `/customers/${customerId}`);
    expect(screen.getByRole("link", { name: "Mia units" })).toHaveAttribute("href", A);
    expect(screen.getByRole("link", { name: fundName })).toHaveAttribute("href", `/managed-funds/${fundId}`);
    expect(screen.getByText("It waits for the price of 2026-12-24, which is worked out after that day.")).toBeInTheDocument();
    expect(screen.queryByText(/^First set for/)).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Cancel" }));
    expect(requestsOf(requests, "POST", `${path}/cancel`)).toHaveLength(0);
    fireEvent.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Cancel the application" }));

    expect(await screen.findByText(`Cancelled by Pat Admin, ${formatInstant("2026-12-23T21:00:00Z")}`)).toBeInTheDocument();
    expect(await sentTo(requests, "POST", `${path}/cancel`)).toEqual({ rowVersion: "AAAI" });
    expect(screen.queryByRole("button", { name: "Cancel" })).not.toBeInTheDocument();
  });

  it("says that an instruction moved on, and that its cut-off has passed", async () => {
    renderDealing(path, { [path]: instructionDetail({ firstPricingDay: "2026-12-23", canCancel: false }) });

    expect(await screen.findByText(
      "First set for 2026-12-23. That day had no price, so the instruction moved on. Its cut-off has passed.",
    )).toBeInTheDocument();
    expect(screen.getByText("The cut-off has passed, so it cannot be cancelled.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Cancel" })).not.toBeInTheDocument();
  });

  it("offers an Adviser the cancel and names the fund as text, and offers a ComplianceOfficer none (UD14, UD15, UD26)", async () => {
    renderDealing(path, { [path]: instructionDetail() }, adviser());
    await title();
    expect(screen.getByRole("button", { name: "Cancel" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: fundName })).not.toBeInTheDocument();
  });

  it("offers a ComplianceOfficer no cancel (UD26)", async () => {
    renderDealing(path, { [path]: instructionDetail() }, officer());
    await title();
    expect(screen.queryByRole("button", { name: "Cancel" })).not.toBeInTheDocument();
  });

  it("shows a refusal of the cancel in the dialog, and reads the instruction again after a 409", async () => {
    const answers = [() => problem(400, { errors: { "": ["The cut-off has passed."] } }), () => problem(409, { code: "stale_row_version" })];
    const { requests } = renderDealing(path, { [path]: instructionDetail(), [`POST ${path}/cancel`]: () => answers.shift()!() });

    await title();
    fireEvent.click(screen.getByRole("button", { name: "Cancel" }));
    const confirm = () => fireEvent.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Cancel the application" }));
    confirm();
    expect(await within(screen.getByRole("dialog")).findByText("The cut-off has passed.")).toBeInTheDocument();
    confirm();

    expect(await screen.findByText("This application changed in the meantime. It is shown as it is now.")).toBeInTheDocument();
    await waitFor(() => expect(requestsOf(requests, "GET", path)).toHaveLength(2));
  });

  it("shows the deal of an application, with its Transaction and its settlement (UD16)", async () => {
    renderDealing(path, { [path]: dealt() });

    expect(await title()).toHaveTextContent("Dealt");
    expect(grid()).toMatchObject({
      Units: "958.5889", "Price per unit": "1.0432 NZD", Amount: "1,000.00 NZD", Dealt: formatInstant("2026-12-26T13:04:00Z"),
    });
    expect(screen.getByRole("link", { name: "Transaction" })).toHaveAttribute("href", "/transactions/t-1");
    expect(screen.getByRole("link", { name: "Dealing settlement" })).toHaveAttribute("href", `/managed-funds/${fundId}/dealing/settlements/s-1`);
    expect(screen.queryByText("This redemption took all the units of the account.")).not.toBeInTheDocument();
    expect(screen.queryByText(/has not paid this money/)).not.toBeInTheDocument();
  });

  it("says of a dealt redemption that it took all the units and that its money has not arrived (UD16)", async () => {
    renderDealing(path, { [path]: dealt({ kind: "Redemption", form: "All", requestedAmount: null, allUnits: true, settled: false }) }, adviser());

    expect(await title("Redemption")).toHaveTextContent("Dealt, the money has not arrived");
    expect(screen.getByText("This redemption took all the units of the account.")).toBeInTheDocument();
    expect(screen.getByText(
      "The fund has not paid this money into the client money account yet. It can buy, and cannot be withdrawn.",
    )).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Transaction" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Dealing settlement" })).not.toBeInTheDocument();
  });

  it("downloads the Unit confirmation that was made (UD17)", async () => {
    const download = vi.spyOn(reportDownload, "downloadExecution").mockResolvedValueOnce(true).mockResolvedValueOnce(false);
    renderDealing(path, { [path]: dealt(confirmation("Succeeded")) });

    const link = await screen.findByRole("button", { name: "Unit confirmation" });
    fireEvent.click(link);
    await waitFor(() => expect(download).toHaveBeenCalledWith("e-1"));
    expect(screen.queryByText("Download not available.")).not.toBeInTheDocument();
    fireEvent.click(link);
    expect(await screen.findByText("Download not available.")).toBeInTheDocument();
  });

  it.each([
    ["Failed", "The unit confirmation could not be made."],
    ["Queued", "The unit confirmation is being made."],
    ["Running", "The unit confirmation is being made."],
  ])("says in words that the Unit confirmation is %s (UD17)", async (status, words) => {
    renderDealing(path, { [path]: dealt(confirmation(status)) });

    expect(await screen.findByText(words)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Unit confirmation" })).not.toBeInTheDocument();
  });

  it("says nothing of a Unit confirmation that is not there (UD17)", async () => {
    renderDealing(path, { [path]: dealt() });

    await title();
    expect(screen.queryByText(/confirmation/i)).not.toBeInTheDocument();
  });

  it.each([
    ["Application", "The amount buys no unit at the price of the day."],
    ["Redemption", "The account held no unit when it was dealt."],
  ])("says why a %s was rejected, with no action (UD18)", async (kind, reason) => {
    renderDealing(path, {
      [path]: instructionDetail({ kind, form: kind === "Redemption" ? "All" : null, status: "Rejected", canCancel: false, rejectedReason: "NoUnits" }),
    }, feeUser());

    expect(await title(kind)).toHaveTextContent("Rejected");
    expect(screen.getByText(reason)).toBeInTheDocument();
    expect(screen.getByText("Nothing was booked.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Cancel" })).not.toBeInTheDocument();
  });

  it("says that an instruction was not found", async () => {
    renderDealing(path, { [path]: () => problem(404, {}) });

    expect(await screen.findByText("Not found")).toBeInTheDocument();
  });
});
