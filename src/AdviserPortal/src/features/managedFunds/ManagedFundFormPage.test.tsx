import { fireEvent, screen, waitFor } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { chooseOption } from "@/test/chooseOption";
import { json, problem } from "@/test/fees";
import { formActions, notStandard } from "@/test/fieldWidths";
import { F, fund, fundId, fundName, noContent, queriesTo, renderFund, sentTo } from "@/test/managedFunds";
import { utcDate } from "@/shared/time/days";

const type = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });
const save = () => fireEvent.click(screen.getByRole("button", { name: "Save" }));

describe("The form of a new fund (adviser-portal-managed-funds FU4)", () => {
  const path = "/managed-funds/new";

  it("sends the five fields and opens the page of the fund", async () => {
    const { requests, router } = renderFund(path, { "POST /managed-funds": () => json({ id: fundId }, 201) });

    await screen.findByRole("heading", { level: 1, name: "New fund" });
    expect(screen.getByLabelText("Start day")).toHaveValue(utcDate());
    expect(screen.getByText("The base currency cannot be changed later.")).toBeInTheDocument();
    expect(screen.getByText("The first day the fund is valued. It can be changed until the fund has an account or has been valued.")).toBeInTheDocument();
    expect(screen.getByText("The names as your firm's governing document has them. They are printed on documents and checked against nothing.")).toBeInTheDocument();
    type("Name", ` ${fundName} `);
    await chooseOption("Base currency", "NZD");
    type("Start day", "2027-01-04");
    type("Supervisor", "Example Supervisors Limited");
    save();

    await waitFor(() => expect(router.state.location.pathname).toBe(F));
    expect(await sentTo(requests, "POST", "/managed-funds")).toEqual({
      name: fundName, baseCurrency: "NZD", startDate: "2027-01-04", supervisorName: "Example Supervisors Limited", custodianName: null,
    });
  });

  it("shows a 400 at its field and one of no field over the form, and keeps what was typed", async () => {
    const { router } = renderFund(path, {
      "POST /managed-funds": () => problem(400, { errors: { Name: ["The name is taken."], "": ["The firm is suspended."] } }),
    });

    await screen.findByRole("heading", { level: 1, name: "New fund" });
    type("Name", fundName);
    save();

    expect((await screen.findByText("The name is taken.")).closest("[data-slot=form-part]")).toContainElement(screen.getByLabelText("Name"));
    expect(screen.getByText("The firm is suspended.")).toBeInTheDocument();
    expect(screen.getByLabelText("Name")).toHaveValue(fundName);
    expect(router.state.location.pathname).toBe(path);
  });

  it("has its controls at the widths of what they hold", async () => {
    renderFund(path);

    await screen.findByRole("heading", { level: 1, name: "New fund" });
    const form = screen.getByRole("button", { name: "Save" }).closest("form")!;
    expect(notStandard(form)).toEqual({ Name: "long", "Base currency": "short", "Start day": "short", Supervisor: "long", Custodian: "long" });
    expect(formActions(form)).toEqual([["Save", "Cancel"]]);
  });
});

describe("The form of the details of a fund (adviser-portal-managed-funds FU7)", () => {
  const path = `${F}/edit`;
  const fresh = { accounts: [], valuedThrough: null, unit: null };

  it("sends the four fields whole with the rowVersion, and opens the page of the fund", async () => {
    const { requests, router } = renderFund(path, { [F]: fund(fresh), [`PUT ${F}`]: noContent });

    await screen.findByRole("heading", { level: 2, name: "Edit the details" });
    expect(screen.getByLabelText("Name")).toHaveValue(fundName);
    expect(screen.queryByLabelText("Base currency")).not.toBeInTheDocument();
    expect(screen.queryByText(/takes the new name too/)).not.toBeInTheDocument();
    type("Start day", "2027-01-04");
    type("Custodian", "");
    save();

    await waitFor(() => expect(router.state.location.pathname).toBe(F));
    expect(await sentTo(requests, "PUT", F)).toEqual({
      name: fundName, startDate: "2027-01-04", supervisorName: "Example Supervisors Limited", custodianName: null, rowVersion: "AAAF",
    });
  });

  it.each([
    ["with an account", { valuedThrough: null }, "The start day cannot be changed: the fund has an account."],
    ["with a stored day", { accounts: [] }, "The start day cannot be changed: the fund has been valued."],
  ])("has no start day to change for a fund %s, and says why", async (_fund, overrides, reason) => {
    renderFund(path, { [F]: fund(overrides) });

    expect(await screen.findByLabelText("Start day")).toBeDisabled();
    expect(screen.getByText(reason)).toBeInTheDocument();
    expect(screen.getByText("The unit EXBF takes the new name too.")).toBeInTheDocument();
  });

  it("reads the fund again after a 409 and shows what another person saved", async () => {
    let saved = false;
    const { requests } = renderFund(path, {
      [F]: () => json(saved ? fund({ name: "Example Steady Fund", rowVersion: "BBBB" }) : fund()),
      [`PUT ${F}`]: () => {
        saved = true;
        return problem(409, { code: "stale_row_version" });
      },
    });

    await screen.findByLabelText("Name");
    type("Name", "Example Mixed Fund");
    save();

    expect(await screen.findByText("Another person changed this fund. Its details as they are now are below.")).toBeInTheDocument();
    await waitFor(() => expect(screen.getByLabelText("Name")).toHaveValue("Example Steady Fund"));
    expect(queriesTo(requests, F).length).toBeGreaterThan(1);
  });

  it("shows a 400 at its field", async () => {
    renderFund(path, { [`PUT ${F}`]: () => problem(400, { errors: { Name: ["The name is taken."] } }) });

    await screen.findByLabelText("Name");
    save();
    expect(await screen.findByText("The name is taken.")).toBeInTheDocument();
  });
});
