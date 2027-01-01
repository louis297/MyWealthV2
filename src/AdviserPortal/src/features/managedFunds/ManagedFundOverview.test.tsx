import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { chooseOption, openSelect } from "@/test/chooseOption";
import { officer } from "@/test/complianceOfficer";
import { feeUser, json, problem } from "@/test/fees";
import { F, fund, fundAccountId, page, queriesTo, renderFund, requestsOf, sentTo, tableRows, unit, valuation } from "@/test/managedFunds";

const bank = (currency: string, isActive = true) => ({
  id: `b-${currency}`, currency, bankName: "Simulator Bank", accountName: "Example", accountNumber: `SIM-${currency}`, isActive,
});
const account = (currency: string) => ({ id: `a-${currency}`, currency, name: `Example ${currency}`, status: "Open" });
const section = async (name: string) => (await screen.findByRole("heading", { level: 2, name })).closest("section")!;
/** The grid as pairs of label and value. */
const grid = (root: HTMLElement) =>
  Object.fromEntries([...root.querySelectorAll("dt")].map((label) => [label.textContent, label.nextElementSibling?.textContent]));

const next = {
  bank: "No bank account of this fund is recorded yet. The platform team records the bank accounts and the accounts at the custodian of a fund. Until then no account of the fund can be opened.",
  account: "Open an account of the fund in each currency it holds.",
  unit: "Set up the units of the fund, so that it has a price.",
};

describe("The tab Overview of a fund (adviser-portal-managed-funds FU8)", () => {
  it("shows what the fund is and where it stands", async () => {
    const { requests } = renderFund(F, { [`${F}/valuations`]: page([valuation({ complete: false, incompleteLines: 1 })]) });

    const root = await section("The fund");
    await waitFor(() => expect(grid(root)["Net asset value"]).toContain("1,304,000.52"));
    expect(grid(root)).toEqual({
      Supervisor: "Example Supervisors Limited",
      Custodian: "Example Custody Nominees Limited",
      "Valued through": "2026-12-24",
      "Net asset value": "1,304,000.52 NZDIncompletefor 2026-12-24",
      "Management fee": "1% a year",
      Unit: "EXBF",
      "Launch price": "1.0000 NZD",
      "Last unit price": "1.0432 NZDfor 2026-12-24",
      "Units on issue": "1,250,000.5000",
      "Priced through": "2026-12-24",
      "Dealt through": "2026-12-24",
    });
    expect(within(root).getByRole("link", { name: "2026-12-24" })).toHaveAttribute("href", `${F}/valuations/2026-12-24`);
    expect(root).toHaveTextContent(
      "The value and the price of a day are worked out two days after it, when its prices and exchange rates no longer change.",
    );
    expect(queriesTo(requests, `${F}/valuations`)).toEqual([{ pageSize: "1" }]);
  });

  it("shows no line of a unit for a fund with none, and says what is not there yet", async () => {
    const { requests } = renderFund(F, { [F]: fund({ unit: null, valuedThrough: null, supervisorName: null, custodianName: null, managementFee: null }) });

    const root = await section("The fund");
    expect(grid(root)).toEqual({ Supervisor: "—", Custodian: "—", "Valued through": "Not valued yet", "Net asset value": "Not valued yet", "Management fee": "None" });
    expect(requestsOf(requests, "GET", `${F}/valuations`)).toHaveLength(0);
  });

  it.each([
    ["has nothing yet", { bankAccounts: [], accounts: [], unit: null }, [next.bank, next.unit]],
    ["has only an inactive bank account", { bankAccounts: [bank("NZD", false)], accounts: [] }, [next.bank]],
    ["has a bank account and no account", { bankAccounts: [bank("NZD")], accounts: [] }, [next.account]],
    ["has accounts and no unit", { unit: null }, [next.unit]],
    ["has all three", {}, null],
    ["is Closed", { status: "Closed", bankAccounts: [], accounts: [], unit: null }, null],
  ])("says what comes next for a fund that %s", async (_fund, overrides, sentences) => {
    renderFund(F, { [F]: fund(overrides) });

    await section("The fund");
    if (sentences === null) {
      expect(screen.queryByRole("heading", { name: "What comes next" })).not.toBeInTheDocument();
      return;
    }
    const root = await section("What comes next");
    expect(within(root).getAllByRole("listitem").map((item) => item.textContent)).toEqual(
      sentences.map((sentence) => (sentence === next.unit ? `${sentence} Set up the units` : sentence)),
    );
  });

  it("says nothing of what comes next to a ComplianceOfficer", async () => {
    renderFund(F, { [F]: fund({ bankAccounts: [], accounts: [], unit: null }) }, officer());

    await section("The fund");
    expect(screen.queryByRole("heading", { name: "What comes next" })).not.toBeInTheDocument();
  });

  it("links to the form of the units", async () => {
    renderFund(F, { [F]: fund({ unit: null }) });

    expect(within(await section("What comes next")).getByRole("link", { name: "Set up the units" })).toHaveAttribute("href", `${F}/unit/new`);
  });
});

describe("The charges of a fund on Overview (adviser-portal-fund-charges FC15)", () => {
  const paymentsWait = "2 payment(s) of fund charges are not paid.";
  const expensesWait = "3 expense(s) wait for a second person.";

  it.each([
    ["both", 2, 3, [paymentsWait, expensesWait]],
    ["the payments only", 2, 0, [paymentsWait]],
    ["the expenses only", 0, 3, [expensesWait]],
    ["neither", 0, 0, []],
  ])("says what waits for a person, each with its number: %s", async (_case, openFundChargePayments, waiting, sentences) => {
    const { requests } = renderFund(F, { [F]: fund({ openFundChargePayments }), [`${F}/expenses`]: page([], waiting) });

    const root = await section("The fund");
    for (const sentence of sentences) {
      expect(await within(root).findByRole("link", { name: sentence })).toHaveAttribute("href", `${F}/charges`);
    }
    await waitFor(() => expect(queriesTo(requests, `${F}/expenses`)).toEqual([{ status: "Proposed", pageSize: "1" }]));
    expect(within(root).queryAllByRole("link", { name: /^\d+ (payment|expense)\(s\)/ })).toHaveLength(sentences.length);
  });
});

describe("The pricing errors of a fund on Overview (adviser-portal-fund-pricing-errors PE26)", () => {
  it.each([
    ["a fund with open ones", { unit: { ...unit, openPricingErrors: 2 } }, ["2 pricing error(s) are open."]],
    ["a fund with none", {}, []],
    ["a fund with no unit", { unit: null }, []],
  ])("says how many are open, as a link to them: %s", async (_case, ofFund, sentences) => {
    renderFund(F, { [F]: fund(ofFund) });

    const root = await section("The fund");
    const links = within(root).queryAllByRole("link", { name: /pricing error/ });
    expect(links.map((link) => link.textContent)).toEqual(sentences);
    expect(links.map((link) => link.getAttribute("href"))).toEqual(sentences.map(() => `${F}/pricing-errors?open=true`));
    expect(links.every((link) => link.closest("p")!.classList.contains("text-status-attention-foreground"))).toBe(true);
  });
});

describe("The tax of a fund on Overview (adviser-portal-fund-income FI30)", () => {
  const behind = "The income is behind the valuation of the fund.";
  const taxed = (overrides: Record<string, unknown> = {}) => fund({ multiRatePieFrom: "2026-11-01", incomeThrough: "2026-12-24", ...overrides });
  const title = "Tax, fund update and limits";

  it.each([
    ["with an income", {}, "Tax settings from 2026-11-01. Income worked out through 2026-12-24.", false],
    ["whose income is behind", { incomeThrough: "2026-12-20" }, "Tax settings from 2026-11-01. Income worked out through 2026-12-20.", true],
    ["with no income yet", { multiRatePieFrom: "2027-01-01", incomeThrough: null }, "Tax settings from 2027-01-01. No income is worked out yet.", false],
    ["with no tax settings", { multiRatePieFrom: null, incomeThrough: null }, "No tax settings.", false],
    // adviser-portal-fund-tax "The tax page, the page Fund tax and the count".
    ["with open quarters", { openFundTaxQuarters: 2 }, "Tax settings from 2026-11-01. Income worked out through 2026-12-24. 2 quarter(s) open.", false],
  ])("is one line with the link to its page, for a fund %s", async (_case, overrides, line, isBehind) => {
    const { requests } = renderFund(F, { [F]: taxed(overrides) });

    const root = await section(title);
    const row = within(root).getByText("Tax").parentElement as HTMLElement;
    expect(within(row).getByText(line)).toBeInTheDocument();
    expect(within(row).getByRole("link", { name: "Tax of the fund" })).toHaveAttribute("href", `${F}/tax`);
    const words = within(row).queryByText(behind);
    expect(words !== null).toBe(isBehind);
    expect(words === null || words.classList.contains("text-status-attention-foreground")).toBe(true);
    expect(requests.filter((request) => /tax-settings|\/income/.test(request.url))).toEqual([]);
  });

  it.each([["a TenantAdmin", feeUser()], ["a ComplianceOfficer", officer()]])("stands for %s after what comes next and before the accounts", async (_who, me) => {
    renderFund(F, { [F]: fund({ unit: null }) }, me);

    await section(title);
    const titles = screen.getAllByRole("heading", { level: 2 }).map((heading) => heading.textContent);
    expect(titles.filter((name) => name !== "What comes next")).toEqual(["The fund", title, "Accounts", "Where the assets are held"]);
    expect(titles.indexOf("What comes next")).toBe(me.role === "tenantAdmin" ? 1 : -1);
  });
});

describe("The fund updates of a fund on Overview (adviser-portal-fund-update UP33)", () => {
  const noMix = "No target investment mix is stated.";

  it.each([
    ["a TenantAdmin, with a released one and a target mix", feeUser(),
      { latestFundUpdate: "2026-12-31", targetInvestmentMix: [{ category: "Other", percent: 100, min: null, max: null }] }, "Latest released fund update: 2026-12-31.", false],
    ["a ComplianceOfficer, with none of them", officer(), {}, "No fund update is released.", true],
  ])("is a row after Tax for %s, with the link to their page", async (_who, me, overrides, line, lacksMix) => {
    const { requests } = renderFund(F, { [F]: fund(overrides) }, me);

    const root = await section("Tax, fund update and limits");
    expect([...root.querySelectorAll("dt")].slice(0, 2).map((label) => label.textContent)).toEqual(["Tax", "Fund updates"]);
    const row = within(root).getByText("Fund updates").parentElement as HTMLElement;
    expect(within(row).getByText(line)).toBeInTheDocument();
    expect(within(row).queryAllByText(noMix)).toHaveLength(lacksMix ? 1 : 0);
    expect(row.querySelector(".text-status-attention-foreground")).toBeNull();
    expect(within(row).getByRole("link", { name: "Fund updates of the fund" })).toHaveAttribute("href", `${F}/fund-updates`);
    expect(requests.filter((request) => /fund-updates|target-investment-mixes/.test(request.url))).toEqual([]);
  });
});

describe("The limits of a fund on Overview (adviser-portal-fund-limits FL30)", () => {
  const checked = { limitsCheckedThrough: "2026-12-24" };

  it.each([
    ["with breaches to assess", feeUser(), { ...checked, openLimitBreaches: 3, unassessedLimitBreaches: 2 }, "Checked through 2026-12-24. 3 breach(es) open, 2 not assessed.", "2 not assessed."],
    ["with breaches that are assessed, to a ComplianceOfficer", officer(), { ...checked, openLimitBreaches: 1, unassessedLimitBreaches: 0 },
      "Checked through 2026-12-24. 1 breach(es) open, 0 not assessed.", null],
    ["that is not checked yet", feeUser(), { limitsCheckedThrough: null }, "Not checked yet.", null],
    ["with no unit", feeUser(), { unit: null, limitsCheckedThrough: null }, "Not checked: this fund has no unit.", null],
  ])("are the third row, for a fund %s, with the link to their page", async (_case, me, overrides, line, waits) => {
    const { requests } = renderFund(F, { [F]: fund({ pieRequirements: { quarterEnd: "2026-09-30", state: "NotRemedied" }, ...overrides }) }, me);

    const root = await section("Tax, fund update and limits");
    expect([...root.querySelectorAll("dt")].map((label) => label.textContent)).toEqual(["Tax", "Fund updates", "Limits"]);
    const row = within(root).getByText("Limits", { selector: "dt" }).parentElement as HTMLElement;
    expect(row.querySelector("dd")).toHaveTextContent(`${line}Limits`);
    expect(row.querySelector(".text-status-attention-foreground")?.textContent ?? null).toBe(waits);
    expect(within(row).getByRole("link", { name: "Limits" })).toHaveAttribute("href", `${F}/limits`);
    // The state of a quarter end is in the header of the page of the limits.
    expect(root).not.toHaveTextContent(/2026-09-30|Failed|PIE/);
    expect(requests.filter((request) => /limit-breaches|limit-checks|pie-requirements/.test(request.url))).toEqual([]);
  });
});

describe("The accounts of a fund (adviser-portal-managed-funds FU9)", () => {
  it("lists them, each as a link", async () => {
    renderFund(F);

    const table = within(await section("Accounts")).getByRole("table", { name: "Accounts" });
    expect(tableRows(table)).toEqual([
      ["Currency", "Name", "Status"],
      ["NZD", "Example Balanced Fund NZD", "Open"],
      ["USD", "Example Balanced Fund USD", "Open"],
    ]);
    expect(within(table).getByRole("link", { name: "Example Balanced Fund NZD" })).toHaveAttribute("href", `/accounts/${fundAccountId}`);
  });

  const oneOpen = { bankAccounts: [bank("NZD"), bank("USD"), bank("AUD", false)], accounts: [account("NZD")] };

  it("opens one in a currency with an active bank account and no account, and reads the fund again", async () => {
    let opened = false;
    const { requests } = renderFund(F, {
      [F]: () => json(fund(opened ? { ...oneOpen, accounts: [account("NZD"), account("USD")] } : oneOpen)),
      [`POST ${F}/accounts`]: () => {
        opened = true;
        return json({ id: "a-USD" }, 201);
      },
    });

    const root = await section("Accounts");
    await openSelect("Currency", within(root));
    expect(screen.getAllByRole("option").map((option) => option.textContent)).toEqual(["USD"]);
    fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });
    await chooseOption("Currency", "USD", within(root));
    fireEvent.click(within(root).getByRole("button", { name: "Open an account" }));

    expect(await within(root).findByRole("link", { name: "Example USD" })).toBeInTheDocument();
    expect(await sentTo(requests, "POST", `${F}/accounts`)).toEqual({ currency: "USD" });
    expect(within(root).queryByRole("button", { name: "Open an account" })).not.toBeInTheDocument();
  });

  it("sends a name that was typed, and shows a 400 in the form", async () => {
    const { requests } = renderFund(F, {
      [F]: fund(oneOpen),
      [`POST ${F}/accounts`]: () => problem(400, { errors: { Currency: ["The fund has no bank account in USD."], "": ["The firm is suspended."] } }),
    });

    const root = await section("Accounts");
    await chooseOption("Currency", "USD", within(root));
    fireEvent.change(within(root).getByLabelText("Name (optional)"), { target: { value: " Example dollars " } });
    fireEvent.click(within(root).getByRole("button", { name: "Open an account" }));

    expect(await within(root).findByText("The fund has no bank account in USD.")).toBeInTheDocument();
    expect(within(root).getByText("The firm is suspended.")).toBeInTheDocument();
    expect(await sentTo(requests, "POST", `${F}/accounts`)).toEqual({ currency: "USD", name: "Example dollars" });
  });

  it.each([
    ["a TenantAdmin, with an account in every currency", feeUser(), {}],
    ["a TenantAdmin, on a Closed fund", feeUser(), { ...oneOpen, status: "Closed" }],
    ["a ComplianceOfficer", officer(), oneOpen],
  ])("offers no form to %s", async (_who, me, overrides) => {
    renderFund(F, { [F]: fund(overrides) }, me);

    const root = await section("Accounts");
    expect(within(root).queryByRole("button", { name: "Open an account" })).not.toBeInTheDocument();
    expect(within(root).queryByLabelText("Currency")).not.toBeInTheDocument();
  });
});

describe("Where the assets of a fund are held (adviser-portal-managed-funds FU10)", () => {
  const sentence = "The platform team records these. They are not your firm's client money account or its safekeeping account.";

  it("shows the two tables read only", async () => {
    renderFund(F, { [F]: fund({ bankAccounts: [bank("NZD"), bank("USD", false)] }) });

    const root = await section("Where the assets are held");
    expect(root).toHaveTextContent(sentence);
    expect(tableRows(within(root).getByRole("table", { name: "Bank accounts" }))).toEqual([
      ["Currency", "Bank", "Account name", "Account number", "Active"],
      ["NZD", "Simulator Bank", "Example", "SIM-NZD", "Yes"],
      ["USD", "Simulator Bank", "Example", "SIM-USD", "No"],
    ]);
    expect(tableRows(within(root).getByRole("table", { name: "Accounts at the custodian" }))).toEqual([
      ["Currency", "Custodian", "Account name", "Account number", "Active"],
      ["NZD", "Simulator Custody", "Example Balanced Fund", "SIM-FUND-CUSTODY-NZD", "Yes"],
    ]);
    expect(within(root).queryAllByRole("button")).toEqual([]);
    expect(within(root).queryAllByRole("link")).toEqual([]);
  });

  it("says that none is recorded", async () => {
    renderFund(F, { [F]: fund({ bankAccounts: [], safekeepingAccounts: [] }) });

    const root = await section("Where the assets are held");
    expect(within(root).getByText("None recorded.")).toBeInTheDocument();
    expect(within(root).queryByRole("table")).not.toBeInTheDocument();
  });
});
