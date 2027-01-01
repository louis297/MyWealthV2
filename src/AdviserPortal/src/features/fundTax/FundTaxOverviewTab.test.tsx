import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser, json, problem } from "@/test/fees";
import { attributedFund, attributedReads, notApplied, quartersCall, quarterSummary, renderTax, settingsCall, T, taxedFund, taxSettings } from "@/test/fundTax";
import { F, noContent, page, queriesTo, requestsOf } from "@/test/managedFunds";

const untaxed = (overrides: Record<string, unknown> = {}) => taxedFund({ multiRatePieFrom: null, incomeThrough: null, ...overrides });
const pending = {
  [F]: taxedFund({ multiRatePieFrom: "2027-11-01", incomeThrough: null }),
  [settingsCall]: taxSettings({ multiRatePieFrom: "2027-11-01", state: "Pending", incomeThrough: null }),
};
const section = async () => (await screen.findByRole("heading", { level: 2, name: "Tax settings" })).closest("section") as HTMLElement;
const none = "This fund has no tax settings. The platform works out no income for it.";
const nzdOnly = "The income of a fund is worked out for a fund in NZD only.";
const inEffect = "Settings in effect cannot be changed or removed.";
const closed = { status: "Closed", isActive: false };

/** The grid as pairs of label and value. */
const grid = (root: HTMLElement) =>
  Object.fromEntries([...root.querySelectorAll("dt")].map((label) => [label.textContent, label.nextElementSibling?.textContent]));

/** The links and the buttons of the section. */
const actions = (root: HTMLElement) =>
  [...within(root).queryAllByRole("link"), ...within(root).queryAllByRole("button")].map((item) => item.textContent);

describe("Overview of a fund with no tax settings (adviser-portal-fund-income FI11)", () => {
  it("says so and offers a TenantAdmin of an Open fund in NZD the form", async () => {
    renderTax(T, { [F]: untaxed() });

    const root = await section();
    expect(root).toHaveTextContent(none);
    expect(within(root).getByRole("link", { name: "State the tax settings" })).toHaveAttribute("href", `${T}/settings/new`);
    expect(root).not.toHaveTextContent(nzdOnly);
    expect(root.querySelector("dl")).toBeNull();
  });

  it.each([
    ["a TenantAdmin of a Closed fund", feeUser(), closed],
    ["a ComplianceOfficer", officer(), {}],
  ])("offers %s nothing", async (_who, me, overrides) => {
    renderTax(T, { [F]: untaxed(overrides) }, me);

    const root = await section();
    expect(root).toHaveTextContent(none);
    expect(actions(root)).toEqual([]);
  });

  it("says in the place of the button why a fund in another currency has none", async () => {
    renderTax(T, { [F]: untaxed({ baseCurrency: "USD" }) });

    const root = await section();
    expect(root).toHaveTextContent(none);
    expect(within(root).getByText(nzdOnly)).toBeInTheDocument();
    expect(actions(root)).toEqual([]);
  });

  it("reads a 404 of the settings as none, when another person has removed them", async () => {
    renderTax(T, { [settingsCall]: () => problem(404, {}) });

    expect(await section()).toHaveTextContent(none);
  });
});

describe("Overview of a fund with tax settings (adviser-portal-fund-income FI12)", () => {
  it("shows the grid, who stated the settings and when, and the three sentences", async () => {
    renderTax(T, { [F]: taxedFund({ valuedThrough: "2027-10-07" }) });

    const root = await section();
    expect(grid(root)).toEqual({
      "Your firm states that the fund is a multi-rate PIE from": "2027-10-01",
      State: "In effect",
      "Attribution period": "A day",
      "Tax is worked out": "Each quarter",
      "Income worked out through": "2027-10-07",
      "Attributed through": "Not yet",
      "Valued through": "2027-10-07",
      "Stated by": "Alex Admin, 2027-09-20 15:14",
    });
    for (const sentence of [
      "This is your firm's statement. The platform works out the income of the fund from that day and checks the statement against nothing.",
      "The attribution period and the way the tax is worked out are the same for every fund and cannot be set.",
      "The income of a day is worked out two days after it, when the fund valuation of that day is stored.",
    ]) {
      expect(within(root).getByText(sentence)).toBeInTheDocument();
    }
    expect(root).not.toHaveTextContent(none);
  });

  it("says what is not worked out and not valued yet, and shows a word it does not know as the server sent it", async () => {
    renderTax(T, {
      [F]: taxedFund({ multiRatePieFrom: "2027-11-01", incomeThrough: null, valuedThrough: null }),
      [settingsCall]: taxSettings({ multiRatePieFrom: "2027-11-01", state: "Pending", incomeThrough: null, attributionPeriod: "Week", calculationOption: "Provisional" }),
    });

    expect(grid(await section())).toMatchObject({
      State: "Not yet in effect",
      "Attribution period": "Week",
      "Tax is worked out": "Provisional",
      "Income worked out through": "Not worked out yet",
      "Valued through": "Not valued yet",
    });
  });
});

describe("The actions on tax settings (adviser-portal-fund-income FI13)", () => {
  it("are to change the day and to remove settings that are not in effect, for a TenantAdmin of an Open fund", async () => {
    renderTax(T, pending);

    const root = await section();
    expect(actions(root)).toEqual(["Change the day", "Remove"]);
    expect(within(root).getByRole("link", { name: "Change the day" })).toHaveAttribute("href", `${T}/settings/edit`);
    expect(root).not.toHaveTextContent(inEffect);
  });

  it.each([
    ["a TenantAdmin of a Closed fund", feeUser(), { ...pending, [F]: { ...pending[F], ...closed } }],
    ["a ComplianceOfficer", officer(), pending],
  ])("are none for %s", async (_who, me, answers) => {
    renderTax(T, answers, me);

    const root = await section();
    expect(actions(root)).toEqual([]);
    expect(root).not.toHaveTextContent(inEffect);
  });

  it.each([["a TenantAdmin", feeUser(), true], ["a ComplianceOfficer", officer(), false]])("are none for %s on settings in effect", async (_who, me, says) => {
    renderTax(T, {}, me);

    const root = await section();
    expect(actions(root)).toEqual([]);
    expect(within(root).queryAllByText(inEffect)).toHaveLength(says ? 1 : 0);
  });
});

describe("Remove (adviser-portal-fund-income FI7, FI14)", () => {
  const openDialog = async () => {
    fireEvent.click(within(await section()).getByRole("button", { name: "Remove" }));
    return screen.findByRole("dialog", { name: "Remove the tax settings?" });
  };

  it("asks once, sends the delete with no body, and reads the fund and the settings again", async () => {
    let removed = false;
    const { requests } = renderTax(T, {
      [F]: () => json(removed ? untaxed() : pending[F]),
      [settingsCall]: () => (removed ? problem(404, {}) : json(pending[settingsCall])),
      [`DELETE ${settingsCall}`]: () => {
        removed = true;
        return noContent();
      },
    });

    const dialog = await openDialog();
    expect(dialog).toHaveTextContent("The fund then has no tax settings, and no income is worked out for it. They can be stated again.");
    expect(requestsOf(requests, "DELETE", settingsCall)).toHaveLength(0);
    fireEvent.click(within(dialog).getByRole("button", { name: "Remove" }));

    expect(await screen.findByText(none)).toBeInTheDocument();
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    const sent = requestsOf(requests, "DELETE", settingsCall);
    expect(sent).toHaveLength(1);
    expect(await sent[0].text()).toBe("");
    expect(requestsOf(requests, "GET", F)).toHaveLength(2);
    expect(requestsOf(requests, "GET", settingsCall)).toHaveLength(2);
  });

  // adviser-portal-fund-limits FL31.
  it.each([["with", "2028-03-31", 1], ["with no", null, 0]])("says that the last PIE day goes too, for settings %s such a day", async (_case, multiRatePieTo, says) => {
    renderTax(T, { ...pending, [settingsCall]: { ...pending[settingsCall], multiRatePieTo } });

    expect(within(await openDialog()).queryAllByText("The last PIE day goes with them.")).toHaveLength(says);
  });

  it("sends nothing when it is cancelled", async () => {
    const { requests } = renderTax(T, pending);

    fireEvent.click(within(await openDialog()).getByRole("button", { name: "Cancel" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(requestsOf(requests, "DELETE", settingsCall)).toHaveLength(0);
  });

  it.each([
    ["the settings have come into effect", 409, "fund_tax_settings_in_effect", { [F]: taxedFund(), [settingsCall]: () => json(taxSettings()) }, inEffect],
    ["another person has removed them", 404, undefined, { [F]: untaxed(), [settingsCall]: () => problem(404, {}) }, none],
  ])("keeps a refusal in the dialog when %s, and reads the fund and the settings again", async (_case, status, code, now, shown) => {
    let refused = false;
    const { requests } = renderTax(T, {
      [F]: () => json(refused ? now[F] : pending[F]),
      [settingsCall]: () => (refused ? now[settingsCall]() : json(pending[settingsCall])),
      [`DELETE ${settingsCall}`]: () => {
        refused = true;
        return problem(status, { code, detail: "The settings cannot be deleted any more." });
      },
    });

    const dialog = await openDialog();
    fireEvent.click(within(dialog).getByRole("button", { name: "Remove" }));

    expect(await within(dialog).findByText("The settings cannot be deleted any more.")).toBeInTheDocument();
    expect(await screen.findByText(shown)).toBeInTheDocument();
    expect(screen.getByRole("dialog")).toBeInTheDocument();
    expect(requestsOf(requests, "GET", F)).toHaveLength(2);
    expect(requestsOf(requests, "GET", settingsCall)).toHaveLength(2);
  });
});

describe("What the tax of a fund has come to, on Overview (adviser-portal-fund-tax FT22)", () => {
  const openQuarters = async () => (await screen.findByRole("heading", { level: 2, name: "Open quarters" })).closest("section") as HTMLElement;
  const waits = "text-status-attention-foreground";

  it("shows the day the fund is attributed through", async () => {
    renderTax(T, attributedReads);

    expect(grid(await section())["Attributed through"]).toBe("2027-12-31");
  });

  it("names each open quarter and what it waits for, from one call", async () => {
    const { requests } = renderTax(T, {
      ...attributedReads, [F]: attributedFund({ openFundTaxQuarters: 4 }),
      [quartersCall]: page([
        quarterSummary({ id: "q-4", quarter: 4, ...notApplied, status: "Held", complete: false }),
        quarterSummary({ id: "q-3", quarter: 3, ...notApplied, status: "Ready" }),
        quarterSummary({ id: "q-2", quarter: 2, paymentStatus: "Due" }),
        quarterSummary({ id: "q-1", quarter: 1, paymentStatus: "Due", taxPayable: -42 }),
      ]),
    });

    const block = await openQuarters();
    await waitFor(() => expect(within(block).getAllByRole("listitem").map((item) => [item.textContent, item.classList.contains(waits)])).toEqual([
      ["Quarter 4 of tax year 2028 is held: a person releases it.", true],
      ["Quarter 3 of tax year 2028 is ready: the next valuation run applies it.", false],
      ["Quarter 2 of tax year 2028: 120.53 NZD to pay to Inland Revenue is not recorded as paid.", true],
      ["Quarter 1 of tax year 2028: a refund from Inland Revenue is not recorded as received.", true],
    ]));
    expect(within(block).getAllByRole("link").map((link) => link.getAttribute("href"))).toEqual(
      ["q-4", "q-3", "q-2", "q-1"].map((id) => `${T}/quarters/${id}`),
    );
    expect(queriesTo(requests, quartersCall)).toEqual([{ open: "true", pageSize: "20" }]);
  });

  it("has no part for the open quarters, and sends no call, with a count of 0", async () => {
    const { requests } = renderTax(T, attributedReads);

    await section();
    expect(screen.queryByRole("heading", { name: "Open quarters" })).not.toBeInTheDocument();
    expect(requestsOf(requests, "GET", quartersCall)).toHaveLength(0);
  });

  it("says that the open quarters could not be read", async () => {
    renderTax(T, { ...attributedReads, [F]: attributedFund({ openFundTaxQuarters: 1 }), [quartersCall]: () => problem(500, {}) });

    await waitFor(async () => expect(await openQuarters()).toHaveTextContent("The open quarters could not be read."));
  });
});
