import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { addDays, utcDate } from "@/shared/time/days";
import { formatInstant } from "@/shared/time/instant";
import { officer } from "@/test/complianceOfficer";
import { feeUser, json, problem } from "@/test/fees";
import { bo, charges, expense, expensePayment, expenses, noCharges, paymentRecord, payments, proposed } from "@/test/fundCharges";
import { F, fund, noContent, page, queriesTo, renderFund, requestsOf, sentTo, tableRows } from "@/test/managedFunds";

const path = `${charges}/expenses/e-1`;
const call = `${expenses}/e-1`;
const me = { id: feeUser().id, name: "Pat Admin" };
const show = (record: Record<string, unknown>, more: Record<string, unknown> = {}, who = feeUser()) =>
  renderFund(path, { ...noCharges, [call]: record, ...more }, who);
const heading = () => screen.findByRole("heading", { level: 2, name: /^Example audit fee/ });
const grid = () => Object.fromEntries([...document.querySelectorAll("dt")].map((label) => [label.textContent, label.nextElementSibling?.textContent]));
const inDialog = () => within(screen.getByRole("dialog"));
const press = (name: string) => fireEvent.click(screen.getByRole("button", { name }));
const confirm = (name: string) => fireEvent.click(inDialog().getByRole("button", { name }));
/** The header of the fund has an "Edit" of its own. */
const editLinks = () =>
  screen.queryAllByRole("link", { name: "Edit" }).map((link) => link.getAttribute("href")).filter((href) => href?.includes("/expenses/"));
const actions = () => screen.queryAllByRole("button").map((button) => button.textContent).filter((name) => /Approve|Remove|Stop|Pay/.test(name ?? ""));

describe("The page of an expense (adviser-portal-fund-charges FC7)", () => {
  it("shows its fields, its people, the three amounts, its accruals and its payments", async () => {
    const { requests } = show(
      expense({
        to: "2026-12-31", lastDay: "2026-11-15", memo: "Invoice 12",
        stopped: { lastDay: "2026-11-15", reason: "Ended early", by: bo, at: "2026-11-14T00:00:00Z" },
      }),
      { [payments]: page([expensePayment()]) },
    );

    expect(await heading()).toHaveTextContent("Approved, stopped after 2026-11-15");
    expect(grid()).toEqual({
      Amount: "5,000.00 NZD",
      Days: "2026-10-01 to 2026-11-15, of 2026-12-31",
      "A day": "54.34782609 NZDThe amount over 92 days",
      Accrued: "4,619.56521765 NZD",
      Paid: "1,000.00 NZD",
      "To pay now": "3,619.56 NZD",
      Memo: "Invoice 12",
    });
    expect(screen.getByText(`Entered by Ann Other, ${formatInstant("2026-09-20T01:00:00Z")}`)).toBeInTheDocument();
    expect(screen.getByText(`Approved by Bo Second, ${formatInstant("2026-09-21T02:00:00Z")}`)).toBeInTheDocument();
    expect(screen.getByText(`Stopped after 2026-11-15 by Bo Second, ${formatInstant("2026-11-14T00:00:00Z")}: Ended early`)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Its accruals" })).toHaveAttribute("href", `${charges}/accruals?fundExpenseId=e-1`);
    expect(tableRows(await screen.findByRole("table", { name: "Fund charge payments" }))[1][4]).toBe("FC-000002");
    expect(queriesTo(requests, payments)).toEqual([{ fundExpenseId: "e-1", page: "1", pageSize: "20" }]);
    expect(screen.getByRole("link", { name: "All charges" })).toHaveAttribute("href", charges);
  });

  it("says that an expense does not exist", async () => {
    renderFund(path, noCharges);

    expect(await screen.findByText("This fund has no such expense.")).toBeInTheDocument();
  });

  it.each([
    ["a ComplianceOfficer", officer(), "Open"],
    ["a TenantAdmin of a Closed fund", feeUser(), "Closed"],
  ])("offers %s no action", async (_who, who, status) => {
    show(proposed(), { [F]: fund({ status }) }, who);

    await heading();
    expect(actions()).toEqual([]);
    expect(editLinks()).toEqual([]);
  });
});

describe("A proposed expense (adviser-portal-fund-charges FC8)", () => {
  it("is approved by another person, after a dialog with the amount of a day", async () => {
    let approved = false;
    const { requests } = show({}, {
      [call]: () => json(approved ? expense({ from: "2099-10-01", accruedAmount: 0, paidAmount: 0, payableAmount: 0 }) : proposed()),
      [`POST ${call}/approve`]: () => {
        approved = true;
        return noContent();
      },
    });

    expect(await heading()).toHaveTextContent("Proposed, waits for a second person");
    expect(editLinks()).toEqual([`${path}/edit`]);
    expect(actions()).toEqual(["Remove", "Approve"]);
    press("Approve");
    const dialog = screen.getByRole("dialog", { name: "Approve this expense?" });
    for (const text of [
      "Example audit fee", "5,000.00 NZD", "2099-10-01 to 2099-12-31", "54.34782609 NZD",
      "From 2099-10-01 the fund is charged 54.34782609 a day. An approved expense cannot be changed, only stopped.",
    ]) {
      expect(within(dialog).getByText(text)).toBeInTheDocument();
    }
    confirm("Approve");

    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(await sentTo(requests, "POST", `${call}/approve`)).toEqual({ rowVersion: "AAAE" });
    await waitFor(() => expect(actions()).toEqual(["Stop"]));
  });

  it("shows the person who entered it a sentence in the place of Approve", async () => {
    show(proposed({ enteredBy: me }));

    expect(await screen.findByText("A second person approves an expense you entered.")).toBeInTheDocument();
    expect(actions()).toEqual(["Remove"]);
  });

  it.each([
    ["at no field", ""],
    ["at its first day", "From"],
  ])("shows a refusal %s in the dialog", async (_case, key) => {
    show(proposed(), { [`POST ${call}/approve`]: () => problem(400, { errors: { [key]: ["From must be after today (UTC)."] } }) });

    await heading();
    press("Approve");
    confirm("Approve");

    expect(await inDialog().findByText("From must be after today (UTC).")).toBeInTheDocument();
  });

  it("is read again after a 409", async () => {
    const { requests } = show(proposed(), { [`POST ${call}/approve`]: () => problem(409, { code: "stale_row_version" }) });

    await heading();
    press("Approve");
    confirm("Approve");

    expect(await screen.findByText("Another person changed this expense. It is shown as it is now.")).toBeInTheDocument();
    await waitFor(() => expect(queriesTo(requests, call)).toHaveLength(2));
  });

  it("is removed after a question, and opens the tab", async () => {
    const { requests, router } = show(proposed(), { [`DELETE ${call}`]: noContent });

    await heading();
    press("Remove");
    expect(screen.getByRole("dialog", { name: "Remove Example audit fee?" })).toBeInTheDocument();
    expect(requestsOf(requests, "DELETE", call)).toHaveLength(0);
    confirm("Remove");

    await waitFor(() => expect(router.state.location.pathname).toBe(charges));
    expect(requestsOf(requests, "DELETE", call)).toHaveLength(1);
  });
});

describe("Stop (adviser-portal-fund-charges FC9)", () => {
  const today = utcDate();

  it.each([
    ["today", today, ["Stop"]],
    ["yesterday", addDays(today, -1), []],
  ])("is offered by the last day: %s", async (_case, lastDay, expected) => {
    show(expense({ lastDay, to: lastDay, payableAmount: 0 }));

    await heading();
    expect(actions()).toEqual(expected);
  });

  it("asks for a last day and a reason, and sends them with the rowVersion", async () => {
    const { requests } = show(expense(), { [`POST ${call}/stop`]: noContent });

    await heading();
    press("Stop");
    expect(inDialog().getByText("The expense accrues through that day and no longer. What has accrued stays.")).toBeInTheDocument();
    confirm("Stop");
    expect(inDialog().getByText("Enter the last day.")).toBeInTheDocument();
    expect(inDialog().getByText("Enter a reason.")).toBeInTheDocument();
    expect(requestsOf(requests, "POST", `${call}/stop`)).toHaveLength(0);
    expect(inDialog().getByLabelText("Last day")).toHaveAttribute("type", "date");
    fireEvent.change(inDialog().getByLabelText("Last day"), { target: { value: today } });
    fireEvent.change(inDialog().getByLabelText("Reason"), { target: { value: "Ended early" } });
    confirm("Stop");

    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(await sentTo(requests, "POST", `${call}/stop`)).toEqual({ lastDay: today, reason: "Ended early", rowVersion: "AAAE" });
  });

  it("shows a 400 at the last day", async () => {
    const refusal = "LastDay must be on or after today (UTC) and before the last day of the expense.";
    show(expense(), { [`POST ${call}/stop`]: () => problem(400, { errors: { LastDay: [refusal] } }) });

    await heading();
    press("Stop");
    fireEvent.change(inDialog().getByLabelText("Last day"), { target: { value: "2099-12-31" } });
    fireEvent.change(inDialog().getByLabelText("Reason"), { target: { value: "Ended early" } });
    confirm("Stop");

    expect((await inDialog().findByText(refusal)).parentElement?.parentElement).toContainElement(inDialog().getByLabelText("Last day"));
  });
});

describe("Pay what has accrued (adviser-portal-fund-charges FC10)", () => {
  it("names the amount and the last valued day, sends no body and opens the new payment", async () => {
    const { requests, router } = show(expense(), {
      [`POST ${call}/pay`]: () => json({ id: "p-2" }, 201),
      [`${payments}/p-2`]: paymentRecord(expensePayment()),
    });

    await heading();
    expect(actions()).toEqual(["Stop", "Pay what has accrued"]);
    press("Pay what has accrued");
    expect(inDialog().getByText(
      "3,619.56 NZD is paid from the fund's bank account to the firm's bank account: what has accrued through 2026-12-24, less what was paid.",
    )).toBeInTheDocument();
    confirm("Pay what has accrued");

    await waitFor(() => expect(router.state.location.pathname).toBe(`${charges}/payments/p-2`));
    const [sent] = requestsOf(requests, "POST", `${call}/pay`);
    expect(await sent.clone().text()).toBe("");
  });

  it("is not offered when nothing is to pay", async () => {
    show(expense({ payableAmount: 0 }));

    await heading();
    expect(actions()).toEqual(["Stop"]);
  });

  it("shows a refusal in the dialog", async () => {
    const refusal = "Nothing of this expense is accrued and unpaid.";
    show(expense(), { [`POST ${call}/pay`]: () => problem(400, { errors: { "": [refusal] } }) });

    await heading();
    press("Pay what has accrued");
    confirm("Pay what has accrued");

    expect(await inDialog().findByText(refusal)).toBeInTheDocument();
  });
});
