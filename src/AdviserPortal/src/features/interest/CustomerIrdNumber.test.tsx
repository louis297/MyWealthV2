import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { CustomerDetailPage } from "@/features/customers/CustomerDetailPage";
import { customerPageRoutes } from "@/features/customers/customerPageRoutes";
import { TaxDetailsSection } from "@/features/interest/TaxDetailsSection";
import { adviser, feeUser, json, problem, renderFees, stubBrowser } from "@/test/fees";
import { holderC, investorProfile } from "@/test/fundTax";
import { fundReads, noContent, page, requestsOf, sentTo } from "@/test/managedFunds";
import { formatInstant } from "@/shared/time/instant";

const { customerId } = holderC;
const at = `/customers/${customerId}/tax`;
const profileCall = `/users/customers/${customerId}/tax-profile`;
const numberCall = `${profileCall}/ird-number`;
const storedAt = "2027-12-20T02:10:00Z";
const irdNumber = { masked: "****1981", storedBy: { id: "u-3", name: "Sam Reed" }, storedAt };
const typed = "35-901 981";
const route = { path: at, element: <TaxDetailsSection customerId={customerId} /> };
const render = (profile: Record<string, unknown>, answers: Record<string, unknown> = {}, me = feeUser()) =>
  renderFees(me, [route], at, fundReads({ [profileCall]: investorProfile(profile), ...answers }));
const item = async () => (await screen.findByText("IRD number", { selector: "dt" })).nextElementSibling as HTMLElement;
const actions = (root: HTMLElement) => within(root).queryAllByRole("button").map((button) => button.textContent);
const firstHeld = "To store the number, first record that the firm holds it.";
const openForm = async (name: string) => {
  fireEvent.click(within(await item()).getByRole("button", { name }));
  return screen.findByLabelText("IRD number");
};
const save = () => fireEvent.click(screen.getByRole("button", { name: "Save" }));

beforeEach(() => stubBrowser(at));

describe("The IRD number of a Customer (adviser-portal-fund-tax-statements TS25, TS26)", () => {
  it.each([
    ["not held", { irdNumberHeld: false }, "Not held", []],
    ["held and not stored", { irdNumberHeld: true }, "Held by the firm, not stored here", ["Store the number"]],
    ["stored", { irdNumberHeld: true, irdNumber }, "****1981", ["Change", "Remove"]],
    ["stored, of an overseas customer", { irdNumberHeld: true, irdNumber, taxResidency: "Overseas" }, "****1981", ["Change", "Remove"]],
  ])("that is %s shows its words and its actions to a TenantAdmin and to an Adviser", async (_case, profile, words, buttons) => {
    for (const me of [feeUser(), adviser()]) {
      const { unmount } = render(profile, {}, me);
      const root = await item();
      expect(within(root).getByText(words)).toBeInTheDocument();
      expect(actions(root)).toEqual(buttons);
      expect(screen.queryAllByText(firstHeld)).toHaveLength(profile.irdNumberHeld ? 0 : 1);
      unmount();
    }
  });

  it("says who stored it and when", async () => {
    render({ irdNumber });

    expect(within(await item()).getByText(`Stored by Sam Reed, ${formatInstant(storedAt)}`)).toBeInTheDocument();
  });

  it("says when it was stored by a person who is not named", async () => {
    render({ irdNumber: { ...irdNumber, storedBy: null } });

    expect(within(await item()).getByText(`Stored ${formatInstant(storedAt)}`)).toBeInTheDocument();
  });
});

describe("Storing and changing it (adviser-portal-fund-tax-statements TS27)", () => {
  it.each([["Store the number", null], ["Change", irdNumber]])("%s opens an empty form and sends the text as typed", async (action, stored) => {
    let now: unknown = stored;
    let rowVersion = "AAAX";
    const { requests, store } = render({}, {
      [profileCall]: () => json(investorProfile({ irdNumber: now, rowVersion })),
      [`PUT ${numberCall}`]: () => {
        now = { ...irdNumber, masked: "****9999" };
        rowVersion = "AAAY";
        return noContent();
      },
    });

    const field = await openForm(action);
    expect(field).toHaveValue("");
    expect(screen.getByText(
      "8 or 9 digits. The number is checked by its check digit when it is saved. From then on every page shows its last four digits only, to everyone. It is printed in full on this customer's Fund Tax Statement and Fund Exit Notice, and in the certificates file the firm makes for Inland Revenue.",
    )).toBeInTheDocument();
    fireEvent.change(field, { target: { value: typed } });
    save();
    expect(await screen.findByText("****9999")).toBeInTheDocument();
    expect(await sentTo(requests, "PUT", numberCall)).toEqual({ irdNumber: typed });
    expect(screen.queryByLabelText("IRD number")).not.toBeInTheDocument();
    // Nothing of the portal holds what was typed, and the form opens empty again.
    expect(JSON.stringify(store.getState())).not.toContain(typed);
    expect(await openForm("Change")).toHaveValue("");
  });

  it("is off while the number is sent, and no state of the call holds it", async () => {
    let answer: (response: Response) => void = () => undefined;
    const { requests, store } = render({}, { [`PUT ${numberCall}`]: () => new Promise<Response>((resolve) => { answer = resolve; }) });

    fireEvent.change(await openForm("Store the number"), { target: { value: typed } });
    save();
    await waitFor(() => expect(screen.getByRole("button", { name: "Save" })).toBeDisabled());
    await waitFor(() => expect(requestsOf(requests, "PUT", numberCall)).toHaveLength(1));
    expect(JSON.stringify(store.getState())).not.toContain(typed);
    answer(noContent());
    await waitFor(() => expect(screen.queryByLabelText("IRD number")).not.toBeInTheDocument());
  });

  it.each(["IrdNumber is not a valid IRD number.", "Record on the tax profile that the IRD number is held first."])(
    "shows at the field: %s", async (message) => {
      const { store } = render({}, { [`PUT ${numberCall}`]: () => problem(400, { errors: { IrdNumber: [message] } }) });

      const field = await openForm("Store the number");
      fireEvent.change(field, { target: { value: typed } });
      save();
      expect((await screen.findByText(message)).closest("[data-slot=form-part]")).toContainElement(field);
      expect(JSON.stringify(store.getState())).not.toContain(typed);
    });

  it("is emptied when the form closes", async () => {
    const { requests } = render({});

    fireEvent.change(await openForm("Store the number"), { target: { value: typed } });
    fireEvent.click(screen.getByRole("button", { name: "Cancel" }));
    expect(await openForm("Store the number")).toHaveValue("");
    expect(requestsOf(requests, "PUT", numberCall)).toEqual([]);
  });

  it("gives the form of the three attributes the rowVersion that was read again", async () => {
    let stored = false;
    const { requests } = render({}, {
      [profileCall]: () => json(investorProfile(stored ? { irdNumber, rowVersion: "AAAY" } : {})),
      [`PUT ${numberCall}`]: () => {
        stored = true;
        return noContent();
      },
      [`PUT ${profileCall}`]: noContent,
    });

    fireEvent.change(await openForm("Store the number"), { target: { value: typed } });
    save();
    await screen.findByText("****1981");
    fireEvent.click(screen.getByRole("button", { name: "Edit" }));
    save();
    await waitFor(() => expect(requestsOf(requests, "PUT", profileCall)).toHaveLength(1));
    expect(await sentTo(requests, "PUT", profileCall)).toMatchObject({ rowVersion: "AAAY" });
  });

  it("shows the not-found page of the customer page when the customer is gone", async () => {
    let gone = false;
    const customer = { id: customerId, tenantId: "t", adviserId: "a", name: "Customer C", email: "c@example.test", status: "active", rowVersion: "AAAA", created: "2026-09-14T00:00:00Z" };
    renderFees(feeUser(), [{ path: "/customers/:id", element: <CustomerDetailPage />, children: customerPageRoutes }], at, fundReads({
      [`/users/customers/${customerId}`]: () => (gone ? problem(404, {}) : json(customer)),
      [profileCall]: investorProfile(),
      [`${profileCall}/investor-rate-notices`]: page([]),
      [`PUT ${numberCall}`]: () => {
        gone = true;
        return problem(404, {});
      },
    }));

    fireEvent.change(await openForm("Store the number"), { target: { value: typed } });
    save();
    expect(await screen.findByText("Not found")).toBeInTheDocument();
    expect(screen.queryByLabelText("IRD number")).not.toBeInTheDocument();
  });
});

describe("Removing it (adviser-portal-fund-tax-statements TS28)", () => {
  it("asks once and sends the DELETE", async () => {
    let now: unknown = irdNumber;
    const { requests } = render({}, {
      [profileCall]: () => json(investorProfile({ irdNumber: now })),
      [`DELETE ${numberCall}`]: () => {
        now = null;
        return noContent();
      },
    });

    fireEvent.click(within(await item()).getByRole("button", { name: "Remove" }));
    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByRole("heading", { name: "Remove the stored IRD number?" })).toBeInTheDocument();
    expect(within(dialog).getByText(
      'The firm\'s files for Inland Revenue then write this customer with 000000000. "The firm holds the IRD number" stays as it is.',
    )).toBeInTheDocument();
    expect(requestsOf(requests, "DELETE", numberCall)).toEqual([]);
    fireEvent.click(within(dialog).getByRole("button", { name: "Remove" }));
    expect(await screen.findByText("Held by the firm, not stored here")).toBeInTheDocument();
    expect(requestsOf(requests, "DELETE", numberCall)).toHaveLength(1);
  });
});

describe("The form of the three attributes (adviser-portal-fund-tax-statements TS29)", () => {
  const notHere = "The IRD number itself is stored and removed with the actions beside it, not with this form.";
  const removeFirst = "A number is stored. Remove it before you record that the firm does not hold it.";

  it.each([["stored", irdNumber, 1], ["not stored", null, 0]])("says where the number is, for one that is %s", async (_case, stored, times) => {
    render({ irdNumber: stored });

    fireEvent.click(await screen.findByRole("button", { name: "Edit" }));
    expect(screen.getByText(notHere)).toBeInTheDocument();
    expect(screen.queryByText("We do not store the IRD number here.")).not.toBeInTheDocument();
    expect(screen.queryAllByText(removeFirst)).toHaveLength(times);
    expect(screen.getByLabelText("The firm holds the IRD number")).toBeEnabled();
  });

  it("shows at the box that the server refuses it while a number is stored", async () => {
    const { requests } = render({ irdNumber }, { [`PUT ${profileCall}`]: () => problem(400, { errors: { IrdNumberHeld: ["Remove the stored IRD number first."] } }) });

    fireEvent.click(await screen.findByRole("button", { name: "Edit" }));
    fireEvent.click(screen.getByLabelText("The firm holds the IRD number"));
    save();
    expect(await screen.findByText("Remove the stored IRD number first.")).toBeInTheDocument();
    expect(await sentTo(requests, "PUT", profileCall)).toMatchObject({ irdNumberHeld: false });
  });
});
