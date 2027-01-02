import { fireEvent, screen, waitFor } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { json, problem } from "@/test/fees";
import { F, noContent, page, renderFund, requestsOf, sentTo, settingsRow } from "@/test/managedFunds";

const rows = `${F}/unit-pricing-settings`;
const fresh = `${F}/settings/pricing/new`;
const edit = `${F}/settings/pricing/s-2/edit`;
const pending = settingsRow({ id: "s-2", effectiveFrom: "2027-02-01", state: "Pending", cutOffTime: "03:00", rowVersion: "AAA2" });
/** The row in effect is the later one of the two. */
const inEffect = settingsRow({ id: "s-1", effectiveFrom: "2026-10-01", pricingWeekdays: ["Monday", "Thursday"], priceMoveLimitPercent: 7.5, minimumHoldingUnits: 100, pricingErrorThresholdPercent: 0.25, minimumCompensationAmount: 5 });
const type = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });
const save = () => fireEvent.click(screen.getByRole("button", { name: "Save" }));
const over =
  "A row takes effect on its day and cannot be changed from then on. A change is made by a new row from a later day. None of these values is a rule of law: set them to your firm's governing document.";

describe("The form of a row of pricing settings (adviser-portal-managed-funds FU29)", () => {
  it("starts a new row from the row in effect today, and sends the nine fields and the day", async () => {
    const { requests, router } = renderFund(fresh, {
      [rows]: page([settingsRow(), inEffect, pending]),
      [`POST ${rows}`]: () => json({ id: "s-9" }, 201),
    });

    await waitFor(() => expect(screen.getByLabelText("Price move limit (%)")).toHaveValue("7.5"));
    expect(screen.getByRole("heading", { level: 2, name: "New settings from a day" })).toBeInTheDocument();
    expect(screen.getByText(over)).toBeInTheDocument();
    expect(screen.getByLabelText("From")).toHaveValue("");
    type("From", "2027-03-01");
    type("Cut-off time (UTC)", "04:15");
    save();

    await waitFor(() => expect(router.state.location.pathname).toBe(`${F}/settings`));
    expect(await sentTo(requests, "POST", rows)).toEqual({
      effectiveFrom: "2027-03-01", pricingWeekdays: ["Monday", "Thursday"], priceDecimals: 4, unitDecimals: 4, priceMoveLimitPercent: 7.5,
      cutOffTime: "04:15", minimumApplicationAmount: 0, minimumHoldingUnits: 100, pricingErrorThresholdPercent: 0.25, minimumCompensationAmount: 5,
    });
  });

  it("changes a pending row whole, with its rowVersion", async () => {
    const { requests, router } = renderFund(edit, { [`${rows}/s-2`]: pending, [`PUT ${rows}/s-2`]: noContent });

    await waitFor(() => expect(screen.getByLabelText("From")).toHaveValue("2027-02-01"));
    expect(screen.getByRole("heading", { level: 2, name: "Edit the settings from 2027-02-01" })).toBeInTheDocument();
    type("Least application (NZD)", "2500");
    save();

    await waitFor(() => expect(router.state.location.pathname).toBe(`${F}/settings`));
    expect(await sentTo(requests, "PUT", `${rows}/s-2`)).toEqual({
      effectiveFrom: "2027-02-01", pricingWeekdays: ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday"], priceDecimals: 4, unitDecimals: 4,
      priceMoveLimitPercent: 5, cutOffTime: "03:00", minimumApplicationAmount: 2500, minimumHoldingUnits: 0, pricingErrorThresholdPercent: 0.3,
      minimumCompensationAmount: 0, rowVersion: "AAA2",
    });
  });

  it("changes the threshold and the least compensation, and says what they do (adviser-portal-fund-pricing-errors PE28)", async () => {
    const { requests } = renderFund(edit, {
      [`${rows}/s-2`]: { ...pending, pricingErrorThresholdPercent: 0.25, minimumCompensationAmount: 5 }, [`PUT ${rows}/s-2`]: noContent,
    });

    await waitFor(() => expect(screen.getByLabelText("Materiality threshold (%)")).toHaveValue("0.25"));
    expect(screen.getByLabelText("Least compensation (NZD)")).toHaveValue("5");
    expect(
      screen.getByText(
        "A day of a pricing error is shown as at or above the threshold when its published price differs from the correct price by this much or more. Your firm still says whether an error is material.",
      ),
    ).toBeInTheDocument();
    expect(screen.getByText("An account whose difference is below this amount is issued and paid nothing, and is told so. 0 is no minimum.")).toBeInTheDocument();
    type("Materiality threshold (%)", "0.5");
    type("Least compensation (NZD)", "7.5");
    save();

    await waitFor(() => expect(requestsOf(requests, "PUT", `${rows}/s-2`)).toHaveLength(1));
    expect(await sentTo(requests, "PUT", `${rows}/s-2`)).toMatchObject({ pricingErrorThresholdPercent: 0.5, minimumCompensationAmount: 7.5 });
  });

  it("shows a 400 at the threshold and at the least compensation (adviser-portal-fund-pricing-errors PE28)", async () => {
    renderFund(fresh, {
      [rows]: page([settingsRow()]),
      [`POST ${rows}`]: () => problem(400, { errors: { PricingErrorThresholdPercent: ["At most 100."], MinimumCompensationAmount: ["Not below 0."] } }),
    });

    await screen.findByLabelText("From");
    save();

    const part = async (message: string) => (await screen.findByText(message)).closest("[data-slot=form-part]");
    expect(await part("At most 100.")).toContainElement(screen.getByLabelText("Materiality threshold (%)"));
    expect(await part("Not below 0.")).toContainElement(screen.getByLabelText("Least compensation (NZD)"));
  });

  it("shows a 400 at its field", async () => {
    renderFund(fresh, {
      [rows]: page([settingsRow()]),
      [`POST ${rows}`]: () => problem(400, { errors: { EffectiveFrom: ["Choose a day after today."], PriceDecimals: ["At most 8."] } }),
    });

    await screen.findByLabelText("From");
    save();

    expect((await screen.findByText("Choose a day after today.")).closest("[data-slot=form-part]")).toContainElement(screen.getByLabelText("From"));
    expect(screen.getByText("At most 8.").closest("[data-slot=form-part]")).toContainElement(screen.getByLabelText("Price decimals"));
  });

  const forms = [
    { form: "a new row", path: fresh, reads: { [rows]: page([settingsRow()]) }, method: "POST", to: rows },
    { form: "a pending row", path: edit, reads: { [`${rows}/s-2`]: pending }, method: "PUT", to: `${rows}/s-2` },
  ];

  it.each(forms)("refuses a number field that is empty on the form of $form, and sends nothing", async ({ path, reads, method, to }) => {
    const { requests } = renderFund(path, { ...reads, [`${method} ${to}`]: noContent });

    await screen.findByLabelText("From");
    type("Price move limit (%)", "");
    type("Least compensation (NZD)", " ");
    save();

    for (const label of ["Price move limit (%)", "Least compensation (NZD)"]) {
      expect(screen.getByLabelText(label).closest("[data-slot=form-part]")).toHaveTextContent("Enter a number, with no comma and no % sign.");
    }
    expect(requestsOf(requests, method, to)).toEqual([]);
  });

  it.each(forms)("refuses what is not a number at its field on the form of $form, and sends nothing until it is corrected", async ({ path, reads, method, to }) => {
    const { requests } = renderFund(path, { ...reads, [`${method} ${to}`]: noContent });
    const refused = "Enter a number, with no comma and no % sign.";

    await screen.findByLabelText("From");
    type("Materiality threshold (%)", "0.5%");
    type("Least compensation (NZD)", "1,000");
    save();

    await waitFor(() => expect(screen.queryAllByText(refused)).toHaveLength(2));
    for (const label of ["Materiality threshold (%)", "Least compensation (NZD)"]) {
      expect(screen.getByLabelText(label).closest("[data-slot=form-part]")).toHaveTextContent(refused);
    }
    expect(requestsOf(requests, method, to)).toEqual([]);

    type("Materiality threshold (%)", "0.5");
    type("Least compensation (NZD)", "1000");
    save();

    await waitFor(() => expect(requestsOf(requests, method, to)).toHaveLength(1));
    expect(await sentTo(requests, method, to)).toMatchObject({ pricingErrorThresholdPercent: 0.5, minimumCompensationAmount: 1000 });
  });

  it("says that the row took effect in the meantime, and reads it again", async () => {
    const detail = "The pricing settings row has reached its first day, so it cannot be changed or deleted. Add a new row from a later date instead.";
    const { requests } = renderFund(edit, {
      [`${rows}/s-2`]: pending,
      [`PUT ${rows}/s-2`]: () => problem(409, { code: "unit_pricing_settings_in_effect", detail }),
    });

    await screen.findByLabelText("From");
    save();

    expect(await screen.findByText(detail)).toBeInTheDocument();
    await waitFor(() => expect(requestsOf(requests, "GET", `${rows}/s-2`)).toHaveLength(2));
  });

  it("opens the tab for a row that is in effect", async () => {
    const { router } = renderFund(`${F}/settings/pricing/s-1/edit`, { [`${rows}/s-1`]: inEffect, [rows]: page([inEffect]) });

    await waitFor(() => expect(router.state.location.pathname).toBe(`${F}/settings`));
  });
});
