import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { formatInstant } from "@/shared/time/instant";
import { officer } from "@/test/complianceOfficer";
import { feeUser, json, problem } from "@/test/fees";
import { F, fund, noContent, queriesTo, renderFund, requestsOf, sentTo, unit, unitPriceRecord } from "@/test/managedFunds";

const day = "2026-12-23";
const path = `${F}/unit-prices/${day}`;
const heldFund = () => fund({ unit: { ...unit, heldDate: day } });
const held = (overrides: Record<string, unknown> = {}) =>
  unitPriceRecord({
    status: "Held", price: null, publishedAt: null, workedOutPrice: 1.1, movePercent: 5.77, holdReasons: ["PriceMove"],
    allowed: ["Release", "StateValue", "PassOver"], ...overrides,
  });
const ann = { id: "a0a0a0a0-0000-0000-0000-000000000001", name: "Ann Other" };
const stated = (statedBy: { id: string; name: string } = ann) => ({
  netAssetValue: 1300000, price: 1.04, movePercent: -0.12, reason: "The custodian confirmed the value.", statedBy, statedAt: "2026-12-25T20:00:00Z",
});
const serve = (record: unknown, more: Record<string, unknown> = {}) => ({ [F]: heldFund(), [path]: record, ...more });
const heading = () => screen.findByRole("heading", { level: 2, name: new RegExp(`Unit price of ${day}`) });
const grid = () => Object.fromEntries([...document.querySelectorAll("dt")].map((label) => [label.textContent, label.nextElementSibling?.textContent]));
const actions = ["Release at 1.10000", "Release at the launch price", "State a value", "Approve the stated value", "Withdraw the stated value", "Pass the day over"];
const shownActions = () => actions.filter((name) => screen.queryByRole("button", { name }));
const inDialog = () => within(screen.getByRole("dialog"));
const press = (name: string) => fireEvent.click(screen.getByRole("button", { name }));
const confirm = (name: string) => fireEvent.click(inDialog().getByRole("button", { name }));
const settled = "Settled. The next valuation run takes the fund up from here; it runs every day at 13:00 UTC.";

describe("The unit price of a day (adviser-portal-managed-funds FU19)", () => {
  it("shows the figures of a Published record", async () => {
    renderFund(path, { [path]: unitPriceRecord() });

    expect(await heading()).toHaveTextContent("Published");
    expect(grid()).toEqual({
      Price: "1.04320 NZD",
      Basis: "From the net asset value",
      "Net asset value": "1,304,000.52 NZD",
      "Units on issue at the end of the day before": "1,250,000.5000",
      "Price worked out": "1.04320 NZD",
      "Last published price": "1.04000 NZDfor 2026-12-22",
      Move: "+0.31%Limit 5%",
      "Worked out": formatInstant("2026-12-25T13:03:00Z"),
      Published: formatInstant("2026-12-25T13:03:01Z"),
    });
    expect(screen.getByRole("link", { name: "1,304,000.52 NZD" })).toHaveAttribute("href", `${F}/valuations/${day}`);
    expect(screen.queryByText("This price is held")).not.toBeInTheDocument();
    expect(shownActions()).toEqual([]);
  });

  it.each([
    ["Launch", "The launch price: no unit was on issue"],
    ["StatedValue", "From a value stated by a person"],
  ])("says the basis %s in words, and what a first record lacks", async (basis, words) => {
    renderFund(path, { [path]: unitPriceRecord({ basis, previous: null, movePercent: null, valuationComplete: false }) });

    await heading();
    expect(grid()).toMatchObject({ Basis: words, "Last published price": "None", Move: "None", "Net asset value": "1,304,000.52 NZDIncomplete" });
  });

  it.each([
    ["IncompleteValuation", "The net asset value of this day leaves something out."],
    ["NoValue", "No price above 0 was worked out."],
    ["PriceMove", "The price moved by 5.77% from the last published price, more than the limit of 5%."],
    ["RegisterDiffers", "The unit register and the holdings of the accounts do not agree. Open the ledger check"],
    ["ValueWithoutUnits", "No unit is on issue, the fund has a value, and an application waits for this day. At the launch price the applicants of this day would own that value."],
  ])("says why a price is held: %s", async (reason, sentence) => {
    renderFund(path, serve(held({ holdReasons: [reason], workedOutPrice: reason === "NoValue" ? null : 1.1 })));

    await heading();
    const notice = screen.getByText("This price is held").closest("[data-slot=held-price]") as HTMLElement;
    expect(within(notice).getAllByRole("listitem").map((item) => item.textContent)).toEqual([sentence]);
    expect(notice).toHaveTextContent(
      "While it is held the fund is not valued after this day, no application or redemption is dealt, and the accounts that hold units are not valued.",
    );
    expect(grid()).toMatchObject({ Price: "None", "Price worked out": reason === "NoValue" ? "None" : "1.10000 NZD" });
    expect(grid()).not.toHaveProperty("Published");
  });

  it("links the hold reason of the register to the ledger check", async () => {
    renderFund(path, serve(held({ holdReasons: ["RegisterDiffers"] })));

    expect(await screen.findByRole("link", { name: "Open the ledger check" })).toHaveAttribute("href", "/ledger-check");
  });

  it("says that a day has no record, with the way back to the tab", async () => {
    renderFund(path, { [path]: () => problem(404, {}) });

    expect(await screen.findByText("No unit price was worked out for this day: it is not a pricing day, or it is not priced yet.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "All unit prices" })).toHaveAttribute("href", `${F}/unit-prices`);
  });
});

describe("The actions on a held price (adviser-portal-managed-funds FU20)", () => {
  it.each([
    ["all three ways out", held(), feeUser(), ["Release at 1.10000", "State a value", "Pass the day over"]],
    ["the launch price", held({ basis: "Launch" }), feeUser(), ["Release at the launch price", "State a value", "Pass the day over"]],
    ["no release", held({ allowed: ["StateValue", "PassOver"] }), feeUser(), ["State a value", "Pass the day over"]],
    ["a stated value", held({ statedValue: stated() }), feeUser(), ["Release at 1.10000", "State a value", "Approve the stated value", "Withdraw the stated value", "Pass the day over"]],
    ["a ComplianceOfficer", held({ statedValue: stated() }), officer(), []],
    ["a Published record", unitPriceRecord({ allowed: ["Release", "StateValue"] }), feeUser(), []],
  ])("are those the server allows: %s", async (_case, record, me, names) => {
    renderFund(path, serve(record), me);

    await heading();
    expect(shownActions()).toEqual(names);
  });

  it("says what is left where the price cannot be released", async () => {
    renderFund(path, serve(held({ holdReasons: ["NoValue"], workedOutPrice: null, allowed: ["StateValue", "PassOver"] })));

    expect(await screen.findByText("State a value or pass the day over.")).toBeInTheDocument();
  });
});

describe("Release and Pass the day over (adviser-portal-managed-funds FU21, FU24)", () => {
  it.each([
    ["Release at 1.10000", "release", "The price is published as it was worked out and cannot be changed afterwards. Instructions that wait for this day are dealt at it.", "Published"],
    ["Pass the day over", "pass", "This day gets no price, now or later. Instructions that wait for it get the price of the next pricing day.", "NotPriced"],
  ])("%s needs a reason, sends it with the rowVersion and reads the record and the fund again", async (name, call, sentence, status) => {
    let decided = false;
    const { requests } = renderFund(path, {
      [F]: () => json(decided ? fund() : heldFund()),
      [path]: () => json(decided ? unitPriceRecord({ status }) : held()),
      [`POST ${path}/${call}`]: () => {
        decided = true;
        return noContent();
      },
    });

    await heading();
    expect(screen.getByText(/^The unit price of 2026-12-23 is held\./)).toBeInTheDocument();
    press(name);
    expect(screen.getByRole("dialog")).toHaveTextContent(sentence);
    confirm(name);
    expect(await inDialog().findByText("Enter a reason.")).toBeInTheDocument();
    expect(requestsOf(requests, "POST", `${path}/${call}`)).toHaveLength(0);
    fireEvent.change(inDialog().getByLabelText("Reason"), { target: { value: " Checked with the custodian. " } });
    confirm(name);

    expect(await screen.findByText(settled)).toBeInTheDocument();
    expect(await sentTo(requests, "POST", `${path}/${call}`)).toEqual({ reason: "Checked with the custodian.", rowVersion: "AAAP" });
    await waitFor(() => expect(screen.queryByText(/^The unit price of 2026-12-23 is held\./)).not.toBeInTheDocument());
    expect(shownActions()).toEqual([]);
    expect(queriesTo(requests, F)).toHaveLength(2);
  });

  it("shows a 400 in the dialog", async () => {
    renderFund(path, serve(held(), { [`POST ${path}/release`]: () => problem(400, { errors: { "": ["The price cannot be released."] } }) }));

    await heading();
    press("Release at 1.10000");
    fireEvent.change(inDialog().getByLabelText("Reason"), { target: { value: "Checked" } });
    confirm("Release at 1.10000");

    expect(await inDialog().findByText("The price cannot be released.")).toBeInTheDocument();
  });

  it("reads the record again after a 409 and says that another person changed it", async () => {
    const { requests } = renderFund(path, serve(held(), { [`POST ${path}/pass`]: () => problem(409, { code: "stale_row_version" }) }));

    await heading();
    press("Pass the day over");
    fireEvent.change(inDialog().getByLabelText("Reason"), { target: { value: "Checked" } });
    confirm("Pass the day over");

    expect(await screen.findByText("Another person changed this price. It is shown as it is now.")).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    await waitFor(() => expect(queriesTo(requests, path)).toHaveLength(2));
  });
});

describe("A stated value (adviser-portal-managed-funds FU22, FU23, FU25)", () => {
  it("sends the figure, the reason and the rowVersion, and shows the price and the move of the server", async () => {
    let done = false;
    const { requests } = renderFund(path, serve(() => json(held(done ? { statedValue: stated() } : {})), {
      [`POST ${path}/stated-value`]: () => {
        done = true;
        return noContent();
      },
    }));

    await heading();
    press("State a value");
    expect(screen.getByRole("dialog")).toHaveTextContent(
      "Another TenantAdmin must approve it before the price is published. The fund valuation of the day keeps the figure the platform worked out.",
    );
    fireEvent.change(inDialog().getByLabelText("Net asset value of this day, in NZD"), { target: { value: "1300000" } });
    fireEvent.change(inDialog().getByLabelText("Reason"), { target: { value: "The custodian confirmed the value." } });
    confirm("State a value");

    expect(await screen.findByText("Stated net asset value 1,300,000.00 NZD, which gives a price of 1.04000 NZD (-0.12%)")).toBeInTheDocument();
    expect(await sentTo(requests, "POST", `${path}/stated-value`)).toEqual({
      netAssetValue: 1300000, reason: "The custodian confirmed the value.", rowVersion: "AAAP",
    });
    expect(screen.getByText("The custodian confirmed the value.")).toBeInTheDocument();
    expect(screen.getByText(`Ann Other, ${formatInstant("2026-12-25T20:00:00Z")}`)).toBeInTheDocument();
    expect(screen.getByText("It waits for a second person.")).toBeInTheDocument();
    expect(screen.queryByText(settled)).not.toBeInTheDocument();
  });

  it("needs a number", async () => {
    const { requests } = renderFund(path, serve(held()));

    await heading();
    press("State a value");
    fireEvent.change(inDialog().getByLabelText("Net asset value of this day, in NZD"), { target: { value: "a lot" } });
    confirm("State a value");

    expect(await inDialog().findByText("Enter the net asset value.")).toBeInTheDocument();
    expect(requests.some((request) => request.method === "POST")).toBe(false);
  });

  it("is approved by a second person, who sees the figures once more; a refusal stays in the dialog", async () => {
    const { requests } = renderFund(path, serve(held({ statedValue: stated() }), {
      [`POST ${path}/stated-value/approve`]: () => problem(400, { errors: { "": ["The person who stated the value cannot approve it."] } }),
    }));

    await heading();
    press("Approve the stated value");
    expect(screen.getByRole("dialog")).toHaveTextContent("Stated net asset value 1,300,000.00 NZD, which gives a price of 1.04000 NZD (-0.12%)");
    expect(screen.getByRole("dialog")).toHaveTextContent("The price is published at 1.04000 and cannot be changed afterwards.");
    confirm("Approve the stated value");

    expect(await inDialog().findByText("The person who stated the value cannot approve it.")).toBeInTheDocument();
    expect(await sentTo(requests, "POST", `${path}/stated-value/approve`)).toEqual({ rowVersion: "AAAP" });
  });

  it("is not approved by the person who stated it, who may withdraw it", async () => {
    const me = feeUser();
    const { requests } = renderFund(path, serve(held({ statedValue: stated({ id: me.id, name: me.name }) }), {
      [`POST ${path}/stated-value/withdraw`]: noContent,
    }), me);

    await heading();
    expect(screen.getByText("A second person approves a value you stated.")).toBeInTheDocument();
    expect(shownActions()).not.toContain("Approve the stated value");
    press("Withdraw the stated value");
    confirm("Withdraw the stated value");
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(await sentTo(requests, "POST", `${path}/stated-value/withdraw`)).toEqual({ rowVersion: "AAAP" });
  });

  it("stays on a Published record with its two people and its decision, and no action", async () => {
    renderFund(path, {
      [path]: unitPriceRecord({
        basis: "StatedValue", statedValue: stated(),
        decision: { kind: "StatedValueApproved", reason: "The custodian confirmed the value.", decidedBy: { id: "b", name: "Bo Second" }, decidedAt: "2026-12-26T01:00:00Z" },
      }),
    });

    await heading();
    expect(screen.getByText("Published from a stated value")).toBeInTheDocument();
    expect(screen.getByText(`Bo Second, ${formatInstant("2026-12-26T01:00:00Z")}`)).toBeInTheDocument();
    expect(screen.getByText(`Ann Other, ${formatInstant("2026-12-25T20:00:00Z")}`)).toBeInTheDocument();
    expect(screen.queryByText("It waits for a second person.")).not.toBeInTheDocument();
    expect(shownActions()).toEqual([]);
  });

  it.each([
    ["Released", "Released as worked out"],
    ["PassedOver", "Passed over"],
  ])("shows the decision %s in words", async (kind, words) => {
    renderFund(path, { [path]: unitPriceRecord({ decision: { kind, reason: "Checked", decidedBy: ann, decidedAt: "2026-12-26T01:00:00Z" } }) });

    expect(await screen.findByText(words)).toBeInTheDocument();
    expect(screen.getByText("Checked")).toBeInTheDocument();
  });
});

describe("A pricing error on a unit price (adviser-portal-fund-pricing-errors PE25)", () => {
  const error = { id: "e-1", status: "Applied", correctPrice: 1.0382, errorPercent: 0.48 };
  const check = () => screen.queryByRole("link", { name: "Check this day" })?.getAttribute("href") ?? null;
  const record = () => screen.queryByRole("link", { name: "Record a pricing error for this day" })?.getAttribute("href") ?? null;
  const form = `${F}/pricing-errors/new?days=${day}`;

  it("says what the firm states the price should have been, and links to the error", async () => {
    renderFund(path, { [path]: unitPriceRecord({ pricingError: error }) });

    await heading();
    expect(screen.getByRole("heading", { name: "Pricing error" })).toBeInTheDocument();
    expect(
      screen.getByText(
        "A pricing error names this day: Applied. The price your firm states the day should have had is 1.03820 NZD; the published price differs from it by +0.48%. The published price stays as it is.",
      ),
    ).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Open the pricing error" })).toHaveAttribute("href", `${F}/pricing-errors/e-1`);
    expect([check(), record()]).toEqual([`${F}/price-checks/${day}`, null]);
  });

  it.each([
    ["a TenantAdmin, on a published and dealt day", feeUser(), {}, {}, true, true],
    ["a TenantAdmin, on a day priced from a stated value", feeUser(), { basis: "StatedValue" }, {}, true, true],
    ["a TenantAdmin, on a day with the launch price", feeUser(), { basis: "Launch" }, {}, false, false],
    ["a TenantAdmin, on a day with no price", feeUser(), { status: "NotPriced", price: null }, {}, false, false],
    ["a TenantAdmin, on a day that is not dealt yet", feeUser(), {}, { unit: { ...unit, dealtThrough: "2026-12-22" } }, true, false],
    ["a TenantAdmin, of a Closed fund", feeUser(), {}, { status: "Closed", isActive: false }, true, false],
    ["a ComplianceOfficer", officer(), {}, {}, true, false],
  ])("offers the check and the record of an error by the rule: %s", async (_who, me, ofPrice, ofFund, checks, records) => {
    renderFund(path, { [F]: fund(ofFund), [path]: unitPriceRecord(ofPrice) }, me);

    await heading();
    expect([check(), record()]).toEqual([checks ? `${F}/price-checks/${day}` : null, records ? form : null]);
    expect(screen.queryByRole("heading", { name: "Pricing error" })).not.toBeInTheDocument();
  });
});
