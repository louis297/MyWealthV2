import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { formatInstant } from "@/shared/time/instant";
import { optionsOf } from "@/test/chooseOption";
import { json } from "@/test/fees";
import { pdf, savedFiles } from "@/test/fundUpdates";
import { fundId, fundName, page, requestsOf, sentTo } from "@/test/managedFunds";
import { A, accountId, dealingAccount, dealingFund, instructionId, otherFund, renderDealing } from "@/test/unitDealing";

const path = `${A}/redeem`;
const title = () => screen.findByRole("heading", { level: 2, name: "Redeem units" });
const type = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });
const choose = (name: string) => fireEvent.click(screen.getByRole("radio", { name }));
const enter = () => fireEvent.click(screen.getByRole("button", { name: "Enter redemption" }));
const reserved = (units: number) => dealingAccount({ reservedUnits: [{ managedFundId: fundId, symbol: "EXBF", units }] });

describe("The form of a redemption (adviser-portal-fund-dealing UD9 to UD11)", () => {
  it("lists the funds whose units the account holds, with the units held and available (UD9)", async () => {
    renderDealing(path, {
      "/dealing-funds": page([dealingFund({ minimumHoldingUnits: 100, heldDate: "2026-12-25" }), otherFund()]),
      [A]: reserved(250.25),
    });

    await title();
    expect(await optionsOf("Fund")).toEqual([fundName]);
    expect(screen.getByText("Last published price: 1.0432 NZD for 2026-12-24")).toBeInTheDocument();
    expect(
      screen.getByText(`A redemption entered now gets the price of 2026-12-29. It can be cancelled until ${formatInstant("2026-12-29T02:00:00Z")}.`),
    ).toBeInTheDocument();
    expect(screen.getByText("Units held: 1,250.5000. Available to redeem: 1,000.2500.")).toBeInTheDocument();
    expect(screen.getByText("Least holding: 100.0000 units. A redemption that would leave fewer takes all the units.")).toBeInTheDocument();
    expect(screen.getByText(
      "The price of 2026-12-25 of this fund is held. A redemption waits until it is settled, and its units stay reserved.",
    )).toBeInTheDocument();
    expect(screen.getByText(
      "The units stay in the account until the redemption is dealt. The money can buy at once when it is dealt, and can be withdrawn once the fund has paid it into the client money account.",
    )).toBeInTheDocument();
  });

  it("says that the account holds no units", async () => {
    renderDealing(path, { [`${A}/holdings`]: { items: [] } });

    expect(await screen.findByText("This account holds no units of a managed fund.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Enter redemption" })).not.toBeInTheDocument();
  });

  it.each([
    ["A number of units", "Units", "500.5", { form: "Units", units: 500.5 }, "About 522.12 NZD at the last published price."],
    ["An amount of money", "Amount (NZD)", "1000", { form: "Amount", amount: 1000 }, "About 958.5889 units at the last published price."],
    ["All the units", null, "", { form: "All" }, "About 1,304.52 NZD at the last published price."],
  ])("sends only the field of the choice %s, with its estimate (UD10, UD11)", async (choice, label, value, fields, estimate) => {
    const { requests, router } = renderDealing(path, { "POST /dealing-instructions": () => json({ id: instructionId }, 201) });

    await title();
    choose(choice);
    expect([screen.queryByLabelText("Units"), screen.queryByLabelText("Amount (NZD)")].filter(Boolean)).toHaveLength(label ? 1 : 0);
    if (label) {
      type(label, value);
    }
    expect(screen.getByText(`${estimate} An estimate only: the price of 2026-12-29 is not known now.`)).toBeInTheDocument();
    enter();

    await waitFor(() => expect(router.state.location.pathname).toBe(`/dealing-instructions/${instructionId}`));
    expect(await sentTo(requests, "POST", "/dealing-instructions")).toEqual({
      kind: "Redemption", managedFundId: fundId, accountId, memo: null, ...fields,
    });
  });

  it.each([
    ["A number of units", "Units", "0", "Units must be greater than 0."],
    ["A number of units", "Units", "1000.2501", "The account has 1,000.25 EXBF available to redeem."],
    ["An amount of money", "Amount (NZD)", "", "Amount must be greater than 0."],
  ])("refuses before it sends: %s, %s %s (UD10)", async (choice, label, value, message) => {
    const { requests } = renderDealing(path, { [A]: reserved(250.25) });

    await title();
    choose(choice);
    type(label, value);
    enter();

    const part = screen.getByLabelText(label).closest("[data-slot=form-part]") as HTMLElement;
    expect(await within(part).findByText(message)).toBeInTheDocument();
    expect(requestsOf(requests, "POST", "/dealing-instructions")).toHaveLength(0);
  });

  it("shows no estimate with no last price", async () => {
    renderDealing(path, { "/dealing-funds": page([dealingFund({ lastPrice: null })]) });

    await title();
    choose("All the units");
    expect(screen.queryByText(/^About/)).not.toBeInTheDocument();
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
