import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { json, problem } from "@/test/fees";
import { renderTax, settingsCall, T, taxedFund, taxSettings } from "@/test/fundTax";
import { F, noContent, requestsOf, sentTo } from "@/test/managedFunds";

const fresh = `${T}/settings/new`;
const edit = `${T}/settings/edit`;
const untaxed = (overrides: Record<string, unknown> = {}) => taxedFund({ multiRatePieFrom: null, incomeThrough: null, ...overrides });
const pendingFund = taxedFund({ multiRatePieFrom: "2027-11-01", incomeThrough: null });
const pendingSettings = (overrides: Record<string, unknown> = {}) =>
  taxSettings({ multiRatePieFrom: "2027-11-01", state: "Pending", incomeThrough: null, ...overrides });
const pending = { [F]: pendingFund, [settingsCall]: pendingSettings() };
const over =
  "From this day the platform works out the income of the fund for every day. The settings cannot be changed or removed once the day has come. Whether the fund is a multi-rate PIE is your firm's to settle with its tax adviser: the platform takes the statement and checks nothing.";
const type = (value: string) => fireEvent.change(screen.getByLabelText("From"), { target: { value } });
const save = () => fireEvent.click(screen.getByRole("button", { name: "Save" }));
const overview = () => screen.findByRole("heading", { level: 2, name: "Tax settings" });

describe("The form of the tax settings (adviser-portal-fund-income FI7, FI15)", () => {
  it("states the day of a fund with none, and opens the tab Overview with the fund and the settings read again", async () => {
    let stated = false;
    const { requests, router } = renderTax(fresh, {
      [F]: () => json(stated ? pendingFund : untaxed()),
      [settingsCall]: () => (stated ? json(pendingSettings()) : problem(404, {})),
      [`POST ${settingsCall}`]: () => {
        stated = true;
        return json({ id: "s-1" }, 201);
      },
    });

    expect(await screen.findByLabelText("From")).toHaveValue("");
    expect(screen.getByRole("heading", { level: 2, name: "State the tax settings" })).toBeInTheDocument();
    expect(screen.getByText("A day after today (UTC), and not before the start day of the fund, 2027-07-01.")).toBeInTheDocument();
    expect(screen.getByText(over)).toBeInTheDocument();
    type("2027-11-01");
    save();

    await waitFor(() => expect(router.state.location.pathname).toBe(T));
    expect(await screen.findByRole("link", { name: "Change the day" })).toBeInTheDocument();
    expect(await sentTo(requests, "POST", settingsCall)).toEqual({ multiRatePieFrom: "2027-11-01" });
    expect(requestsOf(requests, "GET", F)).toHaveLength(2);
    expect(requestsOf(requests, "GET", settingsCall)).toHaveLength(1);
  });

  it("changes the day of pending settings with their rowVersion, from the day they have", async () => {
    const { requests, router } = renderTax(edit, { ...pending, [`PUT ${settingsCall}`]: noContent });

    expect(await screen.findByLabelText("From")).toHaveValue("2027-11-01");
    expect(screen.getByRole("heading", { level: 2, name: "Change the day of the tax settings" })).toBeInTheDocument();
    type("2027-12-01");
    save();

    await waitFor(() => expect(router.state.location.pathname).toBe(T));
    expect(await sentTo(requests, "PUT", settingsCall)).toEqual({ multiRatePieFrom: "2027-12-01", rowVersion: "AAAT" });
    await waitFor(() => expect(requestsOf(requests, "GET", settingsCall)).toHaveLength(2));
    expect(requestsOf(requests, "GET", F)).toHaveLength(2);
  });

  it("stands under the tab Overview, which Cancel opens with nothing sent", async () => {
    const { requests, router } = renderTax(edit, pending);

    await screen.findByLabelText("From");
    const tabs = screen.getByRole("navigation", { name: "Fund tax pages" });
    expect(within(tabs).getByRole("link", { name: "Overview" })).toHaveAttribute("aria-current", "page");
    fireEvent.click(screen.getByRole("link", { name: "Cancel" }));
    await waitFor(() => expect(router.state.location.pathname).toBe(T));
    expect(requests.every((request) => request.method === "GET")).toBe(true);
  });

  it("sends an empty day as null, for the server to refuse at the field", async () => {
    const { requests } = renderTax(fresh, {
      [F]: untaxed(), [`POST ${settingsCall}`]: () => problem(400, { errors: { MultiRatePieFrom: ["'Multi Rate Pie From' must not be empty."] } }),
    });

    await screen.findByLabelText("From");
    save();
    expect(await screen.findByText("'Multi Rate Pie From' must not be empty.")).toBeInTheDocument();
    expect(await sentTo(requests, "POST", settingsCall)).toEqual({ multiRatePieFrom: null });
  });
});

describe("A refusal of the form (adviser-portal-fund-income FI16)", () => {
  it.each([[fresh, { [F]: untaxed() }, "POST"], [edit, pending, "PUT"]])("shows on %s a 400 of the day at the field and any other over the button", async (path, world, method) => {
    renderTax(path, {
      ...world,
      [`${method} ${settingsCall}`]: () => problem(400, { errors: { MultiRatePieFrom: ["MultiRatePieFrom must be after today (UTC)."], "": ["The fund is closed."] } }),
    });

    await screen.findByLabelText("From");
    type("2027-01-01");
    save();

    const atField = await screen.findByText("MultiRatePieFrom must be after today (UTC).");
    expect(atField.closest("[data-slot=form-part]")).toContainElement(screen.getByLabelText("From"));
    const general = screen.getByText("The fund is closed.");
    expect(general.closest("[data-slot=form-part]")).toBeNull();
    expect(general.compareDocumentPosition(screen.getByRole("button", { name: "Save" })) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(screen.getByLabelText("From")).toHaveValue("2027-01-01");
  });

  it.each([
    ["fund_tax_settings_in_effect", "The fund is a multi-rate PIE from a day that has come.", { state: "InEffect" }],
    ["fund_tax_settings_ended", "The last PIE day of the fund has passed.", { state: "InEffect", ended: true }],
  ])("shows the detail of a 409 %s over the settings, read again, and the form is gone", async (code, detail, now) => {
    let refused = false;
    const { requests, router } = renderTax(edit, {
      [F]: pendingFund,
      [settingsCall]: () => json(pendingSettings(refused ? now : {})),
      [`PUT ${settingsCall}`]: () => {
        refused = true;
        return problem(409, { code, detail });
      },
    });

    await screen.findByLabelText("From");
    save();

    const words = await screen.findByText(detail);
    const state = await screen.findByText("In effect");
    expect(words.compareDocumentPosition(state) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(screen.queryByLabelText("From")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Save" })).not.toBeInTheDocument();
    expect(router.state.location.pathname).toBe(edit);
    expect(requestsOf(requests, "GET", settingsCall)).toHaveLength(2);
    expect(requestsOf(requests, "GET", F)).toHaveLength(2);
  });

  it("says over the form that another person changed the settings, and starts it with them as they are now", async () => {
    let changed = false;
    const { requests } = renderTax(edit, {
      [F]: pendingFund,
      [settingsCall]: () => json(pendingSettings(changed ? { multiRatePieFrom: "2028-01-01", rowVersion: "AAAU" } : {})),
      [`PUT ${settingsCall}`]: (request: Request) => {
        if (changed) {
          return noContent();
        }
        changed = true;
        return problem(409, { code: "stale_row_version", detail: `Stale ${request.method}` });
      },
    });

    await screen.findByLabelText("From");
    type("2027-12-01");
    save();

    const words = await screen.findByText("Another person changed these settings. They are below as they are now.");
    await waitFor(() => expect(screen.getByLabelText("From")).toHaveValue("2028-01-01"));
    expect(words.compareDocumentPosition(screen.getByLabelText("From")) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    save();
    await waitFor(() => expect(requestsOf(requests, "PUT", settingsCall)).toHaveLength(2));
    expect(await requestsOf(requests, "PUT", settingsCall)[1].json()).toEqual({ multiRatePieFrom: "2028-01-01", rowVersion: "AAAU" });
  });

  it("opens the tab Overview, read again, when another person has removed the settings", async () => {
    let removed = false;
    const { router } = renderTax(edit, {
      [F]: () => json(removed ? untaxed() : pendingFund),
      [settingsCall]: () => (removed ? problem(404, {}) : json(pendingSettings())),
      [`PUT ${settingsCall}`]: () => {
        removed = true;
        return problem(404, {});
      },
    });

    await screen.findByLabelText("From");
    save();
    await waitFor(() => expect(router.state.location.pathname).toBe(T));
    expect(await screen.findByRole("link", { name: "State the tax settings" })).toBeInTheDocument();
  });
});

describe("A form that has nothing to write (adviser-portal-fund-income FI17)", () => {
  const closed = { status: "Closed", isActive: false };
  it.each([
    ["the new form of a fund that has tax settings", fresh, {}],
    ["the new form of a Closed fund", fresh, { [F]: untaxed(closed) }],
    ["the new form of a fund that is not in NZD", fresh, { [F]: untaxed({ baseCurrency: "USD" }) }],
    ["the edit form of a fund with no tax settings", edit, { [F]: untaxed() }],
    ["the edit form of settings in effect", edit, {}],
    ["the edit form of a Closed fund", edit, { ...pending, [F]: { ...pendingFund, ...closed } }],
  ])("opens the tab Overview: %s", async (_case, path, answers) => {
    const { router } = renderTax(path, answers);

    await overview();
    expect(router.state.location.pathname).toBe(T);
    expect(screen.queryByLabelText("From")).not.toBeInTheDocument();
  });

  it.each([fresh, edit])("is no page of a ComplianceOfficer: %s", async (path) => {
    renderTax(path, pending, officer());

    expect(await screen.findByText("Forbidden page")).toBeInTheDocument();
  });
});
