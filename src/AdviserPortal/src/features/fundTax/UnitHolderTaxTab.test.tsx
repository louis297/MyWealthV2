import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { chooseOption, optionsOf } from "@/test/chooseOption";
import { officer } from "@/test/complianceOfficer";
import { feeUser, problem } from "@/test/fees";
import { attributedFund, attributedReads, holderC, holderE, holdersCall, renderTax, T, unitHolder } from "@/test/fundTax";
import { F, page, queriesTo, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";

const path = `${T}/unit-holders`;
const first = { page: "1", pageSize: "20" };
const render = (at: string, list: unknown, answers: Record<string, unknown> = {}, me = feeUser()) =>
  renderTax(at, { ...attributedReads, [holdersCall]: list, ...answers }, me);
const table = () => screen.findByRole("table", { name: "Unit holders" });
const waits = "text-status-attention-foreground";
const notHeld = { irdNumberHeld: false, investorRate: null, fundTaxRate: { ratePercent: 28, basis: "NoIrdNumber" } };

describe("The tab Unit holders of the tax of a fund (adviser-portal-fund-tax FT20)", () => {
  it("shows who is taxed at which rate, and the four forms of the IRD number, in the order of the read", async () => {
    const { requests } = render(path, page([
      unitHolder(),
      unitHolder({ ...holderE, ...notHeld, kindOfHolder: "Company", irdNumberOverdue: true }),
      unitHolder({ accountId: "a-3", accountName: "F NZD", customerName: "Customer F", ...notHeld, kindOfHolder: "Trust", units: 20.5 }),
      unitHolder({
        accountId: "a-4", accountName: "G NZD", customerName: "Customer G", ...notHeld, kindOfHolder: null, taxResidency: "Overseas",
        fundTaxRate: { ratePercent: 28, basis: "NonResident" },
      }),
      unitHolder({ accountId: "a-5", accountName: "H NZD", customerName: "Customer H", investorRate: null, fundTaxRate: { ratePercent: 28, basis: "NotNotified" } }),
    ]));

    const holders = await table();
    const since = "2027-12-28";
    expect(tableRows(holders)).toEqual([
      ["Customer", "Account", "Kind of holder", "Units", "Tax residency", "IRD number", "Unit holder since", "Rate notified", "Rate of a quarter", ""],
      ["Customer C", "C NZD", "Individual", "120,000.0000", "New Zealand", "Held", since, "10.5 % on 2027-12-30", "10.5 %the rate the customer notified", "Tax details"],
      ["Customer E", "E NZD", "Company", "120,000.0000", "New Zealand", "Not held. Six weeks ended on 2028-02-08.", since, "None", "28 %no IRD number held", "Tax details"],
      ["Customer F", "F NZD", "Trust", "20.5000", "New Zealand", "Not held. Six weeks end on 2028-02-08.", since, "None", "28 %no IRD number held", "Tax details"],
      ["Customer G", "G NZD", "No due diligence record", "120,000.0000", "Overseas", "Not held", since, "None", "28 %overseas resident", "Tax details"],
      ["Customer H", "H NZD", "Individual", "120,000.0000", "New Zealand", "Held", since, "None", "28 %no rate notified", "Tax details"],
    ]);
    expect(numericColumns(holders)).toEqual(numericOnly(["Units"]));
    expect(within(holders).getByText("Not held. Six weeks ended on 2028-02-08.")).toHaveClass(waits);
    expect(within(holders).getByText("Not held. Six weeks end on 2028-02-08.")).not.toHaveClass(waits);
    expect(within(holders).getByRole("link", { name: "Customer E" })).toHaveAttribute("href", `/customers/${holderE.customerId}`);
    expect(within(holders).getByRole("link", { name: "E NZD" })).toHaveAttribute("href", `/accounts/${holderE.accountId}`);
    expect(queriesTo(requests, holdersCall)).toEqual([first]);
  });

  it("says what the rate is, and what the platform marks and does not stop", async () => {
    render(path, page([unitHolder()]));

    await table();
    expect(screen.getByText(
      "The rate shown is what a quarter that ended today would use. A quarter that is worked out keeps the rate it was worked out with.",
    )).toBeInTheDocument();
    expect(screen.getByText(
      "An account is a unit holder by itself: a customer with two accounts in the fund has two rows. The platform marks a unit holder in New Zealand whose IRD number is not held 42 days after the day they last became one. It closes no holding and refuses no application.",
    )).toBeInTheDocument();
  });

  it("sends its two filters, keeps them in the address, and goes back to the first page", async () => {
    const { requests, router } = render(`${path}?page=2`, page([unitHolder()], 60));

    await table();
    expect(await optionsOf("Basis of the rate")).toEqual(
      ["All", "The rate the customer notified", "No rate notified", "No IRD number held", "Overseas resident"],
    );
    fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });
    await chooseOption("Basis of the rate", "No IRD number held");
    fireEvent.click(screen.getByRole("checkbox", { name: "Only where six weeks have ended" }));
    const asked = { basis: "NoIrdNumber", irdNumberOverdue: "true" };
    await waitFor(() => expect(queriesTo(requests, holdersCall).at(-1)).toEqual({ ...asked, ...first }));
    expect(Object.fromEntries(new URLSearchParams(router.state.location.search))).toEqual(asked);
  });

  it("goes through its pages", async () => {
    const { requests } = render(path, page([unitHolder()], 41));

    await table();
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(queriesTo(requests, holdersCall)).toEqual([first, { page: "2", pageSize: "20" }]));
  });

  it("shows a 400 at the filter of the basis", async () => {
    render(`${path}?basis=Late`, () => problem(400, { errors: { Basis: ["Basis must be one or more of Notified, comma-separated."] } }));

    const words = await screen.findByText("Basis must be one or more of Notified, comma-separated.");
    expect(words.closest("[data-slot=form-part]")).toContainElement(screen.getByLabelText("Basis of the rate"));
  });

  it.each([
    ["nobody holds a unit", "", {}, "Nobody holds a unit of this fund."],
    ["the fund has no unit", "", { [F]: attributedFund({ unit: null }) }, "This fund has no unit, so nobody holds one."],
    ["a filter finds nobody", "?irdNumberOverdue=true", {}, "No unit holder matches these filters."],
  ])("says so when %s", async (_case, search, answers, words) => {
    render(`${path}${search}`, page([]), answers);

    expect(await screen.findByText(words)).toBeInTheDocument();
  });

  it("says that the unit holders could not be read", async () => {
    render(path, () => problem(500, {}));

    expect(await screen.findByText("The unit holders could not be read.")).toBeInTheDocument();
  });
});

describe("The link Tax details of a unit holder (adviser-portal-fund-tax FT21)", () => {
  it("opens the tab Tax details of the customer, for a TenantAdmin", async () => {
    render(path, page([unitHolder()]));

    expect(within(await table()).getByRole("link", { name: "Tax details" })).toHaveAttribute("href", `/customers/${holderC.customerId}/tax`);
  });

  it("is not there for a ComplianceOfficer, who has no such tab", async () => {
    render(path, page([unitHolder()]), {}, officer());

    expect(within(await table()).queryByRole("link", { name: "Tax details" })).not.toBeInTheDocument();
    expect(tableRows(await table())[1]).toHaveLength(9);
  });
});
