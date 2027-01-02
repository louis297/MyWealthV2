import { screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser, problem } from "@/test/fees";
import { incomeCall, renderTax, settingsCall, T, taxedFund, taxSettings, uncounted, waiting } from "@/test/fundTax";
import { F, fundName, requestsOf } from "@/test/managedFunds";

const title = `Tax of ${fundName}`;
const header = async () => (await screen.findByRole("heading", { level: 1, name: title })).closest("[data-slot=fund-tax-header]") as HTMLElement;
const tabs = () => within(screen.getByRole("navigation", { name: "Fund tax pages" })).getAllByRole("link");
const noSettings = { [F]: taxedFund({ multiRatePieFrom: null, incomeThrough: null }) };
const notice = () => document.querySelector("[data-slot=income-notice]");
const routes = [T, `${T}/income`, `${T}/income/2027-10-01`];
/** adviser-portal-fund-tax FT1: the routes of the tabs of the unit holders, with the tab that is current on each. */
const holderRoutes = [
  [`${T}/attributions`, "Attribution"], [`${T}/attributions/2027-12-31`, "Attribution"], [`${T}/quarters`, "Quarters"], [`${T}/quarters/q-1`, "Quarters"],
  [`${T}/quarters/q-1/record-payment`, "Quarters"], [`${T}/unit-holders`, "Unit holders"],
  // adviser-portal-fund-tax-statements TS1.
  [`${T}/years`, "Tax years"], [`${T}/years/2028`, "Tax years"],
];

describe("The header of the tax of a fund (adviser-portal-fund-income FI6)", () => {
  it.each([...routes, ...holderRoutes.map(([path]) => path)])("shows the fund, the link to it and the sentence of the UTC date on %s, with no action", async (path) => {
    renderTax(path);

    const block = await header();
    expect(block).toHaveTextContent("Base currency NZD");
    expect(within(block).getByText("Open")).toHaveAttribute("data-tone", "done");
    expect(within(block).getByRole("link", { name: "The fund" })).toHaveAttribute("href", F);
    expect(screen.getAllByText("Every date on this page is a UTC date.")).toHaveLength(1);
    expect(within(block).queryAllByRole("button")).toEqual([]);
    expect(within(block).getAllByRole("link")).toHaveLength(1);
  });

  it("is not drawn under the header and the tabs of the page of the fund", async () => {
    renderTax(T);

    await header();
    expect(screen.getAllByRole("heading", { level: 1 })).toHaveLength(1);
    expect(screen.queryByRole("navigation", { name: "Fund pages" })).not.toBeInTheDocument();
    expect(document.querySelector("[data-slot=fund-header]")).toBeNull();
  });

  it("says Not found for an id that is no fund of the firm, and asks for no tax settings", async () => {
    const { requests } = renderTax(T, { [F]: () => problem(404, {}) });

    expect(await screen.findByText("Not found")).toBeInTheDocument();
    expect(requestsOf(requests, "GET", settingsCall)).toHaveLength(0);
  });
});

describe("The read of the tax settings (adviser-portal-fund-income FI7)", () => {
  it.each([...routes, ...holderRoutes.map(([path]) => path)])("is sent once on %s, by the header", async (path) => {
    const { requests } = renderTax(path);

    await header();
    await waitFor(() => expect(requestsOf(requests, "GET", settingsCall)).toHaveLength(1));
    // A tab that read them again would have sent its call by now: its own read, if it has one, comes after the settings.
    await screen.findByRole("navigation", { name: "Fund tax pages" });
    expect(requestsOf(requests, "GET", settingsCall)).toHaveLength(1);
    expect(requestsOf(requests, "GET", F)).toHaveLength(1);
  });

  it.each(routes)("is not sent on %s for a fund with none", async (path) => {
    const { requests } = renderTax(path, noSettings);

    await header();
    expect(requestsOf(requests, "GET", settingsCall)).toHaveLength(0);
  });

  it("says that the settings could not be read, in the place of the tab", async () => {
    renderTax(T, { [settingsCall]: () => problem(500, {}) });

    expect(await screen.findByText("The tax settings could not be read.")).toBeInTheDocument();
    expect(await header()).toBeInTheDocument();
  });
});

describe("The page tabs of the tax of a fund (adviser-portal-fund-income FI8; adviser-portal-fund-tax FT1; adviser-portal-fund-tax-statements TS1)", () => {
  it.each([
    ["with tax settings", {}],
    ["with no tax settings", noSettings],
    ["with no unit", { [F]: taxedFund({ unit: null }) }],
  ])("are Overview, at the address of the page, Income, Attribution, Quarters, Unit holders and Tax years, for a fund %s", async (_case, answers) => {
    renderTax(T, answers);

    await header();
    expect(tabs().map((tab) => [tab.textContent, tab.getAttribute("href")])).toEqual([
      ["Overview", T], ["Income", `${T}/income`], ["Attribution", `${T}/attributions`], ["Quarters", `${T}/quarters`], ["Unit holders", `${T}/unit-holders`],
      ["Tax years", `${T}/years`],
    ]);
  });

  it.each([[T, "Overview"], [`${T}/income`, "Income"], [`${T}/income/2027-10-01`, "Income"], ...holderRoutes])("have on %s the current tab %s", async (path, current) => {
    renderTax(path);

    await header();
    expect(tabs().filter((tab) => tab.getAttribute("aria-current") === "page").map((tab) => tab.textContent)).toEqual([current]);
  });
});

describe("The notice of an income that waits (adviser-portal-fund-income FI9)", () => {
  const waits = {
    [F]: taxedFund({ incomeThrough: "2027-10-07", valuedThrough: "2027-10-09" }),
    [settingsCall]: taxSettings({ waitingFor: waiting }),
  };

  it.each([
    ["a TenantAdmin", T, feeUser()],
    ["a TenantAdmin", `${T}/income`, feeUser()],
    ["a TenantAdmin", `${T}/income/2027-10-01`, feeUser()],
    ["a ComplianceOfficer", T, officer()],
    ["a ComplianceOfficer", `${T}/income`, officer()],
  ])("names to %s on %s the day, each Instrument and who classifies one", async (_who, path, me) => {
    renderTax(path, waits, me);

    await waitFor(() => expect(notice()).not.toBeNull());
    const block = notice() as HTMLElement;
    const first = within(block).getByText(
      "The income of this fund waits at 2027-10-08. Nobody has classified these Instruments for the tax year of that day:",
    );
    expect(first).toHaveClass("text-status-attention-foreground");
    expect(within(block).getAllByRole("listitem").map((item) => item.textContent)).toEqual(["NEWCO.SIM Newco Inc", "OTHER.SIM Other Limited"]);
    expect(block).toHaveTextContent(
      "Until each has a FIF treatment, no income is worked out for that day or for a later one. The fund is valued, priced and dealt in as usual.",
    );
    expect(block).toHaveTextContent(
      "The platform team classifies an Instrument, on its page in the Back Office. Ask them to record the FIF treatment of each. This portal has no page of an Instrument. The next valuation run then works out the days that waited; it runs every day at 13:00 UTC.",
    );
    expect(within(block).getByText(
      "An exemption of an Instrument stands for one tax year. From 1 April the income waits until a person has confirmed it for the new tax year.",
    )).toHaveClass("text-muted-foreground");
    expect(within(block).queryAllByRole("link")).toEqual([]);
    expect(block).not.toHaveTextContent("It waits for no classification.");
  });
});

describe("The notice of an income that is behind for another cause (adviser-portal-fund-income FI10)", () => {
  const rest = "It waits for no classification. The next valuation run takes it up; it runs every day at 13:00 UTC. If it stays behind, tell the platform team.";

  it.each([
    [T, "2027-10-05", "The income of this fund is worked out through 2027-10-05, and the fund is valued through 2027-10-07."],
    [`${T}/income`, "2027-10-05", "The income of this fund is worked out through 2027-10-05, and the fund is valued through 2027-10-07."],
    [T, null, "No income of this fund is worked out yet, and the fund is valued through 2027-10-07."],
  ])("shows on %s, with the income through %s, the two dates and what to do", async (path, incomeThrough, start) => {
    renderTax(path, { [F]: taxedFund({ incomeThrough }), [settingsCall]: taxSettings({ incomeThrough }) });

    await waitFor(() => expect(notice()).not.toBeNull());
    expect(notice()?.textContent).toBe(`${start} ${rest}`);
    expect(notice()).toHaveClass("text-status-attention-foreground");
  });

  it.each([
    ["the income is worked out through the day the fund is valued through", {}],
    ["the settings are not in effect yet", { [F]: taxedFund({ multiRatePieFrom: "2027-11-01", incomeThrough: null }), [settingsCall]: taxSettings({ multiRatePieFrom: "2027-11-01", state: "Pending", incomeThrough: null }) }],
    ["the fund has no tax settings", noSettings],
    // adviser-portal-fund-limits FL31.
    ["the income is worked out through the last PIE day, before the day the fund is valued through", {
      [F]: taxedFund({ incomeThrough: "2027-10-05", multiRatePieTo: "2027-10-05" }), [settingsCall]: taxSettings({ incomeThrough: "2027-10-05", multiRatePieTo: "2027-10-05", ended: true }),
    }],
  ])("shows none when %s", async (_case, answers) => {
    const { requests } = renderTax(`${T}/income`, { [incomeCall]: { items: [], page: 1, pageSize: 20, totalCount: 0 }, ...answers });

    await header();
    await waitFor(() => expect(requests.length).toBeGreaterThan(0));
    await waitFor(() => expect(screen.queryByText("Loading…")).not.toBeInTheDocument());
    expect(notice()).toBeNull();
  });
});

describe("The notice of dividends that no income counted (adviser-portal-fund-income FI33)", () => {
  const ended = { incomeThrough: "2027-10-05", multiRatePieTo: "2027-10-05" };
  const answers = { [F]: taxedFund(ended), [settingsCall]: taxSettings({ ...ended, ended: true, uncountedDividends: uncounted }) };

  it.each([
    ["a TenantAdmin", T, feeUser(), ["/corporate-actions/ca-1", "/corporate-actions/ca-2"]],
    ["a TenantAdmin", `${T}/quarters`, feeUser(), ["/corporate-actions/ca-1", "/corporate-actions/ca-2"]],
    ["a ComplianceOfficer", T, officer(), []],
  ])("names to %s on %s each dividend with its amounts, and what to do", async (_who, path, me, links) => {
    renderTax(path, answers, me);

    await waitFor(() => expect(notice()).not.toBeNull());
    const block = notice() as HTMLElement;
    expect(within(block).getByText(
      "These dividends went ex on or before the last day of income, 2027-10-05, and became known after the income of that day was worked out. No income and no tax of this fund counts them:",
    )).toHaveClass("text-status-attention-foreground");
    expect(within(block).getAllByRole("listitem").map((item) => item.textContent)).toEqual([
      "ACME.SIM Acme Corporation, ex 2027-10-04: 1,440.00 USD, foreign tax 216.00 USD",
      "KORU Koru Limited, ex 2027-10-05: 3,000.00 NZD, imputation credit 1,050.00 NZD",
    ]);
    expect(within(block).getByText("The platform changes no stored day and no tax quarter. Take them to the tax adviser of the fund."))
      .toHaveClass("text-muted-foreground");
    expect(within(block).queryAllByRole("link").map((link) => link.getAttribute("href"))).toEqual(links);
  });
});

describe("The line of a last PIE day (adviser-portal-fund-limits FL31)", () => {
  const line = "Your firm states this fund as a multi-rate PIE through 2028-03-31. No income is worked out for a later day.";

  it.each([...routes, ...holderRoutes.map(([path]) => path)])("stands under the header on %s", async (path) => {
    renderTax(path, { [F]: taxedFund({ multiRatePieTo: "2028-03-31" }), [settingsCall]: taxSettings({ multiRatePieTo: "2028-03-31" }) });

    const words = await screen.findByText(line);
    expect(words).not.toHaveClass("text-status-attention-foreground");
    expect((await header()).nextElementSibling).toBe(words);
  });

  it("is shown to a ComplianceOfficer, and for no fund without the day", async () => {
    const { unmount } = renderTax(T, { [F]: taxedFund({ multiRatePieTo: "2028-03-31" }) }, officer());
    expect(await screen.findByText(line)).toBeInTheDocument();
    unmount();

    renderTax(T);
    await header();
    expect(screen.queryByText(/^Your firm states this fund as a multi-rate PIE through/)).not.toBeInTheDocument();
  });
});
