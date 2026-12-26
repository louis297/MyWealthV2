import { fireEvent, screen, waitFor } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { json, problem } from "@/test/fees";
import { F, noContent, page, renderFund, requestsOf, sentTo, settingsRow } from "@/test/managedFunds";

const rows = `${F}/unit-pricing-settings`;
const fresh = `${F}/settings/pricing/new`;
const edit = `${F}/settings/pricing/s-2/edit`;
const pending = settingsRow({ id: "s-2", effectiveFrom: "2027-02-01", state: "Pending", cutOffTime: "03:00", rowVersion: "AAA2" });
/** The row in effect is the later one of the two. */
const inEffect = settingsRow({ id: "s-1", effectiveFrom: "2026-10-01", pricingWeekdays: ["Monday", "Thursday"], priceMoveLimitPercent: 7.5, minimumHoldingUnits: 100 });
const type = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });
const save = () => fireEvent.click(screen.getByRole("button", { name: "Save" }));
const over =
  "A row takes effect on its day and cannot be changed from then on. A change is made by a new row from a later day. None of these values is a rule of law: set them to your firm's governing document.";

describe("The form of a row of pricing settings (adviser-portal-managed-funds FU29)", () => {
  it("starts a new row from the row in effect today, and sends the seven fields and the day", async () => {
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
      cutOffTime: "04:15", minimumApplicationAmount: 0, minimumHoldingUnits: 100,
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
      priceMoveLimitPercent: 5, cutOffTime: "03:00", minimumApplicationAmount: 2500, minimumHoldingUnits: 0, rowVersion: "AAA2",
    });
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
