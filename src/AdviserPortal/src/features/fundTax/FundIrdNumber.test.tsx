import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser, json, problem } from "@/test/fees";
import { renderTax, settingsCall, T, taxedFund, taxSettings } from "@/test/fundTax";
import { F, noContent, requestsOf, sentTo } from "@/test/managedFunds";

const numberCall = `${settingsCall}/ird-number`;
const putCall = `PUT ${numberCall}`;
const irdNumber = "049091850";
const waits = "text-status-attention-foreground";
const section = async () => (await screen.findByRole("heading", { level: 2, name: "IRD number of the fund" })).closest("section") as HTMLElement;
const buttons = (root: HTMLElement) => within(root).queryAllByRole("button").map((button) => button.textContent);
const render = (settings: Record<string, unknown>, answers: Record<string, unknown> = {}, me = feeUser()) =>
  renderTax(T, { [settingsCall]: taxSettings(settings), ...answers }, me);
const openForm = async (name: string) => {
  fireEvent.click(within(await section()).getByRole("button", { name }));
  return screen.findByLabelText("IRD number");
};
const save = () => fireEvent.click(screen.getByRole("button", { name: "Save" }));

describe("The IRD number of a fund (adviser-portal-fund-tax-statements TS22)", () => {
  const states = { pending: { state: "Pending", multiRatePieFrom: "2027-11-01" }, "in effect": { state: "InEffect" }, ended: { ended: true, multiRatePieTo: "2027-12-31" } };
  const sentence =
    "The number Inland Revenue gave this fund. It is printed on every document a unit holder gets, and no file for Inland Revenue is made without it. The platform checks its check digit and nothing else.";

  it.each(Object.entries(states))("is shown in full to both roles with settings that are %s, and for a Closed fund", async (_state, settings) => {
    for (const [me, status] of [[feeUser(), "Open"], [feeUser(), "Closed"], [officer(), "Open"]] as const) {
      const { unmount } = render({ ...settings, irdNumber }, { [F]: taxedFund({ status }) }, me);
      const root = await section();
      expect(within(root).getByText(irdNumber)).toBeInTheDocument();
      expect(within(root).getByText(sentence)).toBeInTheDocument();
      expect(buttons(root)).toEqual(me.role === "complianceOfficer" ? [] : ["Change", "Remove"]);
      unmount();
    }
  });

  it.each([["a TenantAdmin", feeUser(), ["Set"]], ["a ComplianceOfficer", officer(), []]])("is Not set for %s while none is stored", async (_who, me, actions) => {
    render({ irdNumber: null }, {}, me);

    const root = await section();
    expect(within(root).getByText("Not set")).toHaveClass(waits);
    expect(buttons(root)).toEqual(actions);
  });

  it("has no section for a fund with no tax settings", async () => {
    renderTax(T, { [F]: taxedFund({ multiRatePieFrom: null, incomeThrough: null }) });

    expect(await screen.findByText(/^This fund has no tax settings\./)).toBeInTheDocument();
    expect(screen.queryByText("IRD number of the fund")).not.toBeInTheDocument();
  });
});

describe("Setting, changing and removing it (adviser-portal-fund-tax-statements TS23)", () => {
  it.each([["Set", null, ""], ["Change", irdNumber, irdNumber]])("%s opens a form of one field and sends it with the rowVersion of the settings", async (action, stored, start) => {
    let number = stored;
    const { requests } = render({}, {
      [settingsCall]: () => json(taxSettings({ irdNumber: number })),
      [putCall]: () => {
        number = "123456789";
        return noContent();
      },
    });

    const field = await openForm(action);
    expect(field).toHaveValue(start);
    expect(screen.getByText("8 or 9 digits. Spaces and hyphens may be typed.")).toBeInTheDocument();
    fireEvent.change(field, { target: { value: " 123-456 789 " } });
    save();
    expect(await screen.findByText("123456789")).toBeInTheDocument();
    expect(await sentTo(requests, "PUT", numberCall)).toEqual({ irdNumber: "123-456 789", rowVersion: "AAAT" });
    expect(screen.queryByLabelText("IRD number")).not.toBeInTheDocument();
  });

  it("closes the form with nothing sent on Cancel", async () => {
    const { requests } = render({ irdNumber });

    await openForm("Change");
    fireEvent.click(screen.getByRole("button", { name: "Cancel" }));
    expect(buttons(await section())).toEqual(["Change", "Remove"]);
    expect(requestsOf(requests, "PUT", numberCall)).toEqual([]);
  });

  it("removes it once a person has said so", async () => {
    let number: string | null = irdNumber;
    const { requests } = render({}, {
      [settingsCall]: () => json(taxSettings({ irdNumber: number })),
      [putCall]: () => {
        number = null;
        return noContent();
      },
    });

    fireEvent.click(within(await section()).getByRole("button", { name: "Remove" }));
    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByText("No file for Inland Revenue can be made while the fund has no IRD number.")).toBeInTheDocument();
    expect(requestsOf(requests, "PUT", numberCall)).toEqual([]);
    fireEvent.click(within(dialog).getByRole("button", { name: "Remove" }));
    expect(await screen.findByText("Not set")).toBeInTheDocument();
    expect(await sentTo(requests, "PUT", numberCall)).toEqual({ irdNumber: null, rowVersion: "AAAT" });
  });

  it("shows a 400 at the field and keeps what was typed", async () => {
    render({ irdNumber: null }, { [putCall]: () => problem(400, { errors: { IrdNumber: ["IrdNumber is not a valid IRD number."] } }) });

    const field = await openForm("Set");
    fireEvent.change(field, { target: { value: "123" } });
    save();
    expect((await screen.findByText("IrdNumber is not a valid IRD number.")).closest("[data-slot=form-part]")).toContainElement(field);
    expect(field).toHaveValue("123");
  });

  it.each([["the form", "Change"], ["Remove", "Remove"]])("says that another person changed the settings on a 409 of %s, and reads them again", async (_case, action) => {
    let rowVersion = "AAAT";
    const { requests } = render({}, {
      [settingsCall]: () => json(taxSettings({ irdNumber, rowVersion })),
      [putCall]: () => {
        rowVersion = "AAAU";
        return problem(409, { code: "stale_row_version" });
      },
    });

    const press = async () => {
      fireEvent.click(within(await section()).getByRole("button", { name: action }));
      if (action === "Remove") {
        fireEvent.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Remove" }));
      } else {
        await screen.findByLabelText("IRD number");
        save();
      }
    };
    await press();
    expect(await screen.findByText("Someone else changed the tax settings.")).toBeInTheDocument();
    await waitFor(() => expect(requestsOf(requests, "GET", settingsCall)).toHaveLength(2));
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    // The next try sends the rowVersion that was read again.
    await press();
    await waitFor(() => expect(requestsOf(requests, "PUT", numberCall)).toHaveLength(2));
    expect(await requestsOf(requests, "PUT", numberCall)[1].clone().json()).toMatchObject({ rowVersion: "AAAU" });
  });

  it("reads the tab again when the settings are gone", async () => {
    let gone = false;
    render({}, {
      [settingsCall]: () => (gone ? problem(404, {}) : json(taxSettings({ irdNumber: null }))),
      [putCall]: () => {
        gone = true;
        return problem(404, {});
      },
    });

    fireEvent.change(await openForm("Set"), { target: { value: irdNumber } });
    save();
    expect(await screen.findByText(/^This fund has no tax settings\./)).toBeInTheDocument();
    expect(screen.queryByText("IRD number of the fund")).not.toBeInTheDocument();
  });
});
