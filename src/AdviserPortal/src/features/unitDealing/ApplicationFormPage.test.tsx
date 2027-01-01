import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { formatInstant } from "@/shared/time/instant";
import { optionsOf } from "@/test/chooseOption";
import { officer } from "@/test/complianceOfficer";
import { json, problem } from "@/test/fees";
import { pdf, savedFiles } from "@/test/fundUpdates";
import { fundAccount, fundId, fundName, page, requestsOf, sentTo } from "@/test/managedFunds";
import { A, accountId, dealingAccount, dealingFund, instructionId, otherFund, renderDealing } from "@/test/unitDealing";

const path = `${A}/apply`;
const title = () => screen.findByRole("heading", { level: 2, name: "Apply for units" });
const type = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });
const enter = () => fireEvent.click(screen.getByRole("button", { name: "Enter application" }));
const funds = (...items: unknown[]) => ({ "/dealing-funds": page(items) });
const amountPart = () => screen.getByLabelText("Amount (NZD)").closest("[data-slot=form-part]") as HTMLElement;

describe("The form of an application (adviser-portal-fund-dealing UD4 to UD8)", () => {
  it("keeps the header of the account, and chooses the only fund in the currency of the account", async () => {
    renderDealing(path, funds(dealingFund(), otherFund({ baseCurrency: "USD" })));

    await title();
    expect(screen.getByRole("heading", { level: 1, name: "Mia units" })).toBeInTheDocument();
    expect(screen.getByRole("combobox", { name: "Fund" })).toHaveTextContent(fundName);
    expect(screen.getByRole("link", { name: "Cancel" })).toHaveAttribute("href", `${A}/holdings`);
    expect(await optionsOf("Fund")).toEqual([fundName]);
  });

  it("chooses none of several funds", async () => {
    renderDealing(path, funds(dealingFund(), otherFund()));

    await title();
    expect(screen.getByRole("combobox", { name: "Fund" })).not.toHaveTextContent(fundName);
    expect(screen.queryByText(/Last published price/)).not.toBeInTheDocument();
    enter();
    expect(await screen.findByText("Choose a fund.")).toBeInTheDocument();
  });

  it("chooses the fund of the address", async () => {
    renderDealing(`${path}?fund=${fundId}`, funds(dealingFund(), otherFund()));

    await title();
    expect(screen.getByRole("combobox", { name: "Fund" })).toHaveTextContent(fundName);
  });

  it("says that no fund is in the currency of the account", async () => {
    renderDealing(path, funds(otherFund({ baseCurrency: "USD" })));

    expect(await screen.findByText("No managed fund of your firm has units in NZD.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Enter application" })).not.toBeInTheDocument();
  });

  it("says about the fund what an application entered now would get (UD5)", async () => {
    renderDealing(path, funds(dealingFund({ minimumApplicationAmount: 500, heldDate: "2026-12-25" })));

    expect(await screen.findByText("Last published price: 1.0432 NZD for 2026-12-24")).toBeInTheDocument();
    expect(
      screen.getByText(`An application entered now gets the price of 2026-12-29. It can be cancelled until ${formatInstant("2026-12-29T02:00:00Z")}.`),
    ).toBeInTheDocument();
    expect(screen.getByText("Least application: 500.00 NZD")).toBeInTheDocument();
    expect(screen.getByText(
      "The price of 2026-12-25 of this fund is held. An application waits until it is settled, and its money stays reserved.",
    )).toHaveClass("text-status-attention-foreground");
  });

  it("says so when no price is published yet, and shows no estimate, no least amount and no held price", async () => {
    renderDealing(path, funds(dealingFund({ lastPrice: null })));

    expect(await screen.findByText("No price is published yet. The launch price applies while no unit is on issue.")).toBeInTheDocument();
    type("Amount (NZD)", "1000");
    expect(screen.queryByText(/^About/)).not.toBeInTheDocument();
    expect(screen.queryByText(/Least application/)).not.toBeInTheDocument();
    expect(screen.queryByText(/is held/)).not.toBeInTheDocument();
  });

  it.each([
    ["0", "Amount must be greater than 0."],
    ["a lot", "Amount must be greater than 0."],
    ["499.99", `The least application for ${fundName} is 500.00 NZD.`],
    ["2500.01", "The account's withdrawable cash is 2,500.00 NZD. 120.00 NZD is from sales that have not settled. An advisory fee of 30.00 NZD is unpaid."],
  ])("refuses the amount %s before it sends (UD6)", async (amount, message) => {
    const { requests } = renderDealing(path, {
      ...funds(dealingFund({ minimumApplicationAmount: 500 })),
      [A]: dealingAccount({ unsettledCash: 120, unpaidAdvisoryFee: 30 }),
    });

    await title();
    expect(screen.getByText("Withdrawable cash: 2,500.00 NZD")).toBeInTheDocument();
    type("Amount (NZD)", amount);
    enter();

    expect(await within(amountPart()).findByText(message)).toBeInTheDocument();
    expect(requestsOf(requests, "POST", "/dealing-instructions")).toHaveLength(0);
  });

  it("estimates the units, cut to the decimals of the fund (UD7)", async () => {
    renderDealing(path);

    await title();
    type("Amount (NZD)", "1000");
    expect(screen.getByText(
      "About 958.5889 units at the last published price. An estimate only: the price of 2026-12-29 is worked out after that day and is not known now.",
    )).toBeInTheDocument();
    expect(screen.getByText(
      "The amount is reserved in the account until the application is dealt. It is dealt two days after its pricing day at the earliest.",
    )).toBeInTheDocument();
  });

  it("sends the five fields, with one Idempotency-Key for a second press, and opens the page of the instruction (UD8)", async () => {
    let calls = 0;
    const { requests, router } = renderDealing(path, {
      "POST /dealing-instructions": () => (++calls === 1 ? problem(503, {}) : json({ id: instructionId }, 201)),
    });

    await title();
    type("Amount (NZD)", "1000.50");
    type("Memo (optional)", " First application ");
    enter();
    await waitFor(() => expect(calls).toBe(1));
    await waitFor(() => expect(screen.getByRole("button", { name: "Enter application" })).toBeEnabled());
    enter();

    await waitFor(() => expect(router.state.location.pathname).toBe(`/dealing-instructions/${instructionId}`));
    const sent = requestsOf(requests, "POST", "/dealing-instructions");
    expect(await sent[1].clone().json()).toEqual({ kind: "Application", managedFundId: fundId, accountId, amount: 1000.5, memo: "First application" });
    const keys = sent.map((request) => request.headers.get("Idempotency-Key"));
    expect(keys[0]).toMatch(/^[0-9a-f-]{36}$/);
    expect(keys[1]).toBe(keys[0]);
  });

  it.each([
    ["at its field", { errors: { Amount: ["Amount can have at most 2 decimal places."] } }, "Amount can have at most 2 decimal places.", true],
    ["over the button", { errors: { "": ["The account is closed."] } }, "The account is closed.", false],
    ["by its detail", { code: "customer_restricted", detail: "The customer is restricted." }, "The customer is restricted.", false],
  ])("shows a 400 %s (UD8)", async (_where, body, message, atField) => {
    const { requests } = renderDealing(path, { "POST /dealing-instructions": () => problem(400, body) });

    await title();
    type("Amount (NZD)", "1000");
    enter();

    const shown = await screen.findByText(message);
    expect(amountPart().contains(shown)).toBe(atField);
    expect(await sentTo(requests, "POST", "/dealing-instructions")).toMatchObject({ memo: null });
  });

  it.each([
    ["an External account", dealingAccount({ custodyMode: "External" })],
    ["a Closed account", dealingAccount({ status: "Closed", isActive: false })],
    ["an account of a fund", fundAccount({ id: accountId })],
  ])("is not for %s", async (_case, account) => {
    renderDealing(path, { [A]: account });

    expect(await screen.findByText("Units are applied for and redeemed on an Open Custodial account of a customer.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Enter application" })).not.toBeInTheDocument();
  });

  it("is forbidden for a ComplianceOfficer (UD26)", async () => {
    renderDealing(path, {}, officer());

    expect(await screen.findByText("Forbidden page")).toBeInTheDocument();
  });
});

describe("The latest fund update on the form (adviser-portal-fund-update UP35)", () => {
  afterEach(() => vi.restoreAllMocks());
  const call = `/dealing-funds/${fundId}/fund-updates/2026-12-31/download`;
  const released = { "/dealing-funds": page([dealingFund({ latestFundUpdate: "2026-12-31" })]) };

  it("is a download of it, beside the link to all of them", async () => {
    const saved = savedFiles();
    renderDealing(path, { ...released, [call]: pdf });

    await title();
    expect(screen.getByRole("link", { name: "All fund updates" })).toHaveAttribute("href", `/fund-updates/${fundId}`);
    fireEvent.click(screen.getByRole("button", { name: "Fund update of the quarter to 2026-12-31" }));
    await waitFor(() => expect(saved).toEqual(["fund-update-EXBF-2026-12-31.pdf"]));
  });

  it("says when it is not available", async () => {
    renderDealing(path, { ...released, [call]: () => new Response("", { status: 404 }) });

    await title();
    fireEvent.click(screen.getByRole("button", { name: "Fund update of the quarter to 2026-12-31" }));
    expect(await screen.findByText("Download not available.")).toBeInTheDocument();
  });

  it("is not there while none is released", async () => {
    renderDealing(path);

    await title();
    expect(screen.getByText(/^Last published price/)).toBeInTheDocument();
    expect(screen.queryByText(/fund update/i)).not.toBeInTheDocument();
  });
});
