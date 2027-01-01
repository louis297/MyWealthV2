import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { InvestorRateSection } from "@/features/interest/InvestorRateSection";
import { managedFundRoutes } from "@/features/managedFunds/managedFundRoutes";
import type { CurrentUser } from "@/features/session/sessionSlice";
import { chooseOption, optionsOf } from "@/test/chooseOption";
import { adviser, feeUser, json, problem, renderFees, stubBrowser } from "@/test/fees";
import { attributedReads, holderC, holdersCall, investorProfile, rateNotice, T, unitHolder } from "@/test/fundTax";
import { fundReads, page, queriesTo, requestsOf, sentTo, tableRows } from "@/test/managedFunds";
import { utcDate } from "@/shared/time/days";
import { formatInstant } from "@/shared/time/instant";

const { customerId } = holderC;
const profileCall = `/users/customers/${customerId}/tax-profile`;
const noticesCall = `${profileCall}/investor-rate-notices`;
const at = `/customers/${customerId}/tax`;
const created = () => json({ id: "n-9" }, 201);
const route = { path: at, element: <InvestorRateSection customerId={customerId} /> };
const render = (answers: Record<string, unknown> = {}, me: CurrentUser = feeUser()) =>
  renderFees(me, [route], at, fundReads({ [profileCall]: investorProfile(), [noticesCall]: page([rateNotice()]), ...answers }));
const section = async () => (await screen.findByRole("heading", { level: 2, name: "Investor rate for managed funds" })).closest("section") as HTMLElement;
const button = () => screen.queryByRole("button", { name: "Record a notice" });

beforeEach(() => stubBrowser(at));

describe("The investor rate of a Customer (adviser-portal-fund-tax FT26)", () => {
  it.each([["a TenantAdmin", feeUser()], ["an Adviser", adviser()]])("shows %s the rate a quarter uses, why, and the last notice", async (_who, me) => {
    render({}, me);

    const block = await section();
    expect(within(block).getByText("Rate for the income of a managed fund: 10.5 % (the rate the customer notified)")).toBeInTheDocument();
    expect(within(block).getByText("Last notified: 10.5 % on 2027-12-30")).toBeInTheDocument();
    expect(within(block).getByText(
      "This is the rate a managed fund of your firm uses for the tax of a quarter. It is not the RWT rate above, which is for interest and dividends paid to the customer. The platform checks no rate against the customer's income.",
    )).toBeInTheDocument();
    expect(button()).toBeInTheDocument();
  });

  it.each([["NotNotified", "no rate notified"], ["NoIrdNumber", "no IRD number held"], ["NonResident", "overseas resident"]])(
    "says with the basis %s why it is 28 %%", async (basis, words) => {
      render({ [profileCall]: investorProfile({ investorRate: null, fundTaxRate: { ratePercent: 28, basis } }), [noticesCall]: page([]) });

      const block = await section();
      expect(within(block).getByText(`Rate for the income of a managed fund: 28 % (${words})`)).toBeInTheDocument();
      // The line, and the place of the list.
      await waitFor(() => expect(within(block).getAllByText("No rate has been notified.")).toHaveLength(2));
      expect(within(block).queryByText(/^Last notified/)).not.toBeInTheDocument();
    });
});

describe("Record a notice (adviser-portal-fund-tax FT27)", () => {
  it("offers the rates of the read and no other, starts with today and says what a notice is", async () => {
    render();

    await section();
    fireEvent.click(button()!);
    expect(await optionsOf("Rate")).toEqual(["10.5 %", "17.5 %", "28 %"]);
    fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });
    expect(screen.getByLabelText("Notified on")).toHaveValue(utcDate());
    expect(screen.getByText("The day the customer told your firm.")).toBeInTheDocument();
    expect(screen.getByText(
      "A notice is kept as it is recorded. It cannot be changed or removed: to correct one, record another. The rate holds for the whole quarter in which the customer notified it. A quarter that is already worked out does not change.",
    )).toBeInTheDocument();
    expect(button()).not.toBeInTheDocument();
  });

  it("sends the rate and the day and nothing more, and reads the profile and the notices again", async () => {
    let recorded = false;
    const { requests } = render({
      [profileCall]: () => json(investorProfile(recorded ? { investorRate: { ratePercent: 17.5, notifiedOn: "2028-01-04" }, fundTaxRate: { ratePercent: 17.5, basis: "Notified" } } : {})),
      [`POST ${noticesCall}`]: () => {
        recorded = true;
        return created();
      },
    });

    await section();
    fireEvent.click(button()!);
    await chooseOption("Rate", "17.5 %");
    fireEvent.change(screen.getByLabelText("Notified on"), { target: { value: "2028-01-04" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText("Last notified: 17.5 % on 2028-01-04")).toBeInTheDocument();
    expect(await sentTo(requests, "POST", noticesCall)).toEqual({ ratePercent: 17.5, notifiedOn: "2028-01-04" });
    await waitFor(() => expect(requestsOf(requests, "GET", noticesCall)).toHaveLength(2));
    expect(button()).toBeInTheDocument();
  });

  it("shows a 400 at its field", async () => {
    const errors = { RatePercent: ["RatePercent is required."], NotifiedOn: ["NotifiedOn cannot be after today (UTC)."] };
    const { requests } = render({ [`POST ${noticesCall}`]: () => problem(400, { errors }) });

    await section();
    fireEvent.click(button()!);
    fireEvent.change(screen.getByLabelText("Notified on"), { target: { value: "" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    const part = async (words: string) => (await screen.findByText(words)).closest("[data-slot=form-part]");
    expect(await part(errors.RatePercent[0])).toContainElement(screen.getByLabelText("Rate"));
    expect(await part(errors.NotifiedOn[0])).toContainElement(screen.getByLabelText("Notified on"));
    // What is not stated is sent as null, for the server to refuse.
    expect(await sentTo(requests, "POST", noticesCall)).toEqual({ ratePercent: null, notifiedOn: null });
  });

  it("closes with Cancel and sends nothing", async () => {
    const { requests } = render();

    await section();
    fireEvent.click(button()!);
    fireEvent.click(screen.getByRole("button", { name: "Cancel" }));
    expect(button()).toBeInTheDocument();
    expect(requestsOf(requests, "POST", noticesCall)).toHaveLength(0);
  });

  it("moves the rate on the list of the unit holders of a fund", async () => {
    const { requests, router } = renderFees(feeUser(), [managedFundRoutes, route], `${T}/unit-holders`, fundReads({
      ...attributedReads, [holdersCall]: page([unitHolder()]), [profileCall]: investorProfile(), [noticesCall]: page([rateNotice()]), [`POST ${noticesCall}`]: created,
    }));

    fireEvent.click(await screen.findByRole("link", { name: "Tax details" }));
    await section();
    fireEvent.click(button()!);
    await chooseOption("Rate", "28 %");
    fireEvent.click(screen.getByRole("button", { name: "Save" }));
    await waitFor(() => expect(button()).toBeInTheDocument());
    await router.navigate(-1);
    await screen.findByRole("table", { name: "Unit holders" });
    await waitFor(() => expect(requestsOf(requests, "GET", holdersCall)).toHaveLength(2));
  });
});

describe("A profile that takes no notice (adviser-portal-fund-tax FT28)", () => {
  const overseas = "A rate is notified by a customer in New Zealand. A quarter uses 28 % for an overseas customer.";
  const notHeld = "A rate can be notified only when the IRD number is held.";

  it.each([
    ["overseas", { taxResidency: "Overseas" }, overseas],
    ["overseas with no IRD number held", { taxResidency: "Overseas", irdNumberHeld: false }, overseas],
    ["with no IRD number held", { irdNumberHeld: false }, notHeld],
  ])("says why in the place of the button, for a customer %s", async (_case, overrides, words) => {
    render({ [profileCall]: investorProfile(overrides) });

    expect(within(await section()).getByText(words)).toBeInTheDocument();
    expect(button()).not.toBeInTheDocument();
    expect([overseas, notHeld].filter((sentence) => screen.queryByText(sentence))).toEqual([words]);
  });
});

describe("The notices of a Customer (adviser-portal-fund-tax FT29)", () => {
  it("are listed in the order of the read, with a pager and no action on a row", async () => {
    const { requests } = render({
      [noticesCall]: page([rateNotice(), rateNotice({ id: "n-0", ratePercent: 28, notifiedOn: "2027-10-01", recordedBy: { id: "u-1", name: "Alex Admin" } })], 41),
    });

    const table = await screen.findByRole("table", { name: "Notices" });
    const recorded = formatInstant("2027-12-30T02:15:00Z");
    expect(tableRows(table)).toEqual([
      ["Notified on", "Rate", "Recorded by", "Recorded"],
      ["2027-12-30", "10.5 %", "Sam Reed", recorded],
      ["2027-10-01", "28 %", "Alex Admin", recorded],
    ]);
    expect(within(table).queryAllByRole("button")).toEqual([]);
    expect(within(table).queryAllByRole("link")).toEqual([]);
    expect(screen.getByText("The first row is the one that counts today.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(queriesTo(requests, noticesCall)).toEqual([{ page: "1", pageSize: "20" }, { page: "2", pageSize: "20" }]));
  });

  it("say that they could not be read", async () => {
    render({ [noticesCall]: () => problem(500, {}) });

    expect(await screen.findByText("The notices could not be read.")).toBeInTheDocument();
  });
});
