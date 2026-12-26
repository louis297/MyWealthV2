import { fireEvent, screen, waitFor } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { json, problem } from "@/test/fees";
import { charges, expense, expenses, noCharges, proposed } from "@/test/fundCharges";
import { F, fund, noContent, renderFund, requestsOf, sentTo } from "@/test/managedFunds";

const fresh = `${charges}/expenses/new`;
const record = `${charges}/expenses/e-1`;
const edit = `${record}/edit`;
const call = `${expenses}/e-1`;
const type = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });
const save = () => fireEvent.click(screen.getByRole("button", { name: "Save" }));

describe("The form of an expense (adviser-portal-fund-charges FC6)", () => {
  it("sends the whole body, and opens the page of the new expense", async () => {
    const { requests, router } = renderFund(fresh, { ...noCharges, [`POST ${expenses}`]: () => json({ id: "e-1" }, 201), [call]: proposed() });

    await screen.findByRole("heading", { level: 2, name: "New expense" });
    type("Name", " Example audit fee ");
    type("Amount (NZD)", "5000.5");
    type("From", "2099-10-01");
    type("To", "2099-12-31");
    type("Memo (optional)", "Invoice 12");
    save();

    await waitFor(() => expect(router.state.location.pathname).toBe(record));
    expect(await sentTo(requests, "POST", expenses)).toEqual({
      name: "Example audit fee", amount: 5000.5, from: "2099-10-01", to: "2099-12-31", memo: "Invoice 12",
    });
  });

  it("changes a proposed expense with its rowVersion", async () => {
    const { requests, router } = renderFund(edit, { ...noCharges, [call]: proposed({ memo: "Invoice 12" }), [`PUT ${call}`]: noContent });

    await waitFor(() => expect(screen.getByLabelText("Name")).toHaveValue("Example audit fee"));
    expect(screen.getByRole("heading", { level: 2, name: "Edit Example audit fee" })).toBeInTheDocument();
    expect(screen.getByLabelText("Amount (NZD)")).toHaveValue("5000");
    expect(screen.getByLabelText("From")).toHaveValue("2099-10-01");
    expect(screen.getByLabelText("To")).toHaveValue("2099-12-31");
    type("Memo (optional)", " ");
    save();

    await waitFor(() => expect(router.state.location.pathname).toBe(record));
    expect(await sentTo(requests, "PUT", call)).toEqual({
      name: "Example audit fee", amount: 5000, from: "2099-10-01", to: "2099-12-31", memo: null, rowVersion: "AAAE",
    });
  });

  it("sends an empty form and shows each 400 at its field", async () => {
    const messages = { Name: "No name.", Amount: "No amount.", From: "No first day.", To: "No last day.", Memo: "Too long." };
    const { requests } = renderFund(fresh, {
      ...noCharges,
      [`POST ${expenses}`]: () => problem(400, { errors: Object.fromEntries(Object.entries(messages).map(([name, text]) => [name, [text]])) }),
    });

    await screen.findByLabelText("Name");
    save();

    await screen.findByText("No name.");
    for (const [label, message] of [["Name", "No name."], ["Amount (NZD)", "No amount."], ["From", "No first day."], ["To", "No last day."], ["Memo (optional)", "Too long."]]) {
      expect(screen.getByText(message).closest("[data-slot=form-part]")).toContainElement(screen.getByLabelText(label));
    }
    expect(await sentTo(requests, "POST", expenses)).toEqual({ name: "", amount: null, from: null, to: null, memo: null });
  });

  it("reads the expense again after a 409 and says that another person changed it", async () => {
    const { requests } = renderFund(edit, {
      ...noCharges, [call]: proposed(), [`PUT ${call}`]: () => problem(409, { code: "stale_row_version" }),
    });

    await screen.findByLabelText("Name");
    save();

    expect(await screen.findByText("Another person changed this expense. It is below as it is now.")).toBeInTheDocument();
    await waitFor(() => expect(requestsOf(requests, "GET", call)).toHaveLength(2));
  });

  it("opens the page of an expense that is approved", async () => {
    const { router } = renderFund(edit, { ...noCharges, [call]: expense() });

    await waitFor(() => expect(router.state.location.pathname).toBe(record));
  });

  it("opens the tab for a Closed fund", async () => {
    const { router } = renderFund(fresh, { ...noCharges, [F]: fund({ status: "Closed" }) });

    await waitFor(() => expect(router.state.location.pathname).toBe(charges));
  });
});
