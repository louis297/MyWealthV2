import { fireEvent, screen, waitFor } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { json, problem } from "@/test/fees";
import { charges, noCharges, pendingRate, rate, rates } from "@/test/fundCharges";
import { F, fund, noContent, renderFund, requestsOf, sentTo } from "@/test/managedFunds";

const fresh = `${charges}/rates/new`;
const edit = `${charges}/rates/r-2/edit`;
const type = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });
const save = () => fireEvent.click(screen.getByRole("button", { name: "Save" }));

describe("The form of a management fee rate (adviser-portal-fund-charges FC4)", () => {
  it("sends the day and the rate, and opens the tab", async () => {
    const { requests, router } = renderFund(fresh, { ...noCharges, [`POST ${rates}`]: () => json({ id: "r-9" }, 201) });

    await screen.findByRole("heading", { level: 2, name: "New rate from a day" });
    expect(screen.getByText("A rate takes effect on its day and cannot be changed from then on. To stop charging, add a rate of 0.")).toBeInTheDocument();
    expect(screen.getByLabelText("From")).toHaveValue("");
    type("From", "2027-03-01");
    type("Rate (% a year)", "0.875");
    save();

    await waitFor(() => expect(router.state.location.pathname).toBe(charges));
    expect(await sentTo(requests, "POST", rates)).toEqual({ effectiveFrom: "2027-03-01", ratePercent: 0.875 });
  });

  it("changes a pending rate with its rowVersion", async () => {
    const { requests, router } = renderFund(edit, { ...noCharges, [`${rates}/r-2`]: pendingRate(), [`PUT ${rates}/r-2`]: noContent });

    await waitFor(() => expect(screen.getByLabelText("From")).toHaveValue("2027-02-01"));
    expect(screen.getByRole("heading", { level: 2, name: "Edit the rate from 2027-02-01" })).toBeInTheDocument();
    expect(screen.getByLabelText("Rate (% a year)")).toHaveValue("0.95");
    type("Rate (% a year)", "0");
    save();

    await waitFor(() => expect(router.state.location.pathname).toBe(charges));
    expect(await sentTo(requests, "PUT", `${rates}/r-2`)).toEqual({ effectiveFrom: "2027-02-01", ratePercent: 0, rowVersion: "AAR2" });
  });

  it("sends an empty field as null and shows a 400 at its field", async () => {
    const { requests } = renderFund(fresh, {
      ...noCharges,
      [`POST ${rates}`]: () => problem(400, { errors: { EffectiveFrom: ["'Effective From' must not be empty."], RatePercent: ["At most 100."] } }),
    });

    await screen.findByLabelText("From");
    save();

    expect((await screen.findByText("'Effective From' must not be empty.")).closest("[data-slot=form-part]")).toContainElement(screen.getByLabelText("From"));
    expect(screen.getByText("At most 100.").closest("[data-slot=form-part]")).toContainElement(screen.getByLabelText("Rate (% a year)"));
    expect(await sentTo(requests, "POST", rates)).toEqual({ effectiveFrom: null, ratePercent: null });
  });

  it.each([
    ["management_fee_rate_in_effect", "The rate has reached its first day.", "The rate has reached its first day."],
    ["stale_row_version", "x", "Another person changed this rate. It is below as it is now."],
  ])("says why a 409 %s refused the change, and reads the rate again", async (code, detail, sentence) => {
    const { requests } = renderFund(edit, {
      ...noCharges, [`${rates}/r-2`]: pendingRate(), [`PUT ${rates}/r-2`]: () => problem(409, { code, detail }),
    });

    await screen.findByLabelText("From");
    save();

    expect(await screen.findByText(sentence)).toBeInTheDocument();
    await waitFor(() => expect(requestsOf(requests, "GET", `${rates}/r-2`)).toHaveLength(2));
  });

  it.each([
    ["a rate that is in effect", `${charges}/rates/r-1/edit`, "Open"],
    ["a Closed fund", fresh, "Closed"],
  ])("opens the tab for %s", async (_case, path, status) => {
    const { router } = renderFund(path, { ...noCharges, [F]: fund({ status }), [`${rates}/r-1`]: rate() });

    await waitFor(() => expect(router.state.location.pathname).toBe(charges));
  });
});
