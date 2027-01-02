import { act, cleanup, fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { accountId } from "@/test/advice";
import {
  confirmation,
  confirmationFile,
  dealingFund,
  dealt,
  fundId,
  instruction,
  notice,
  noticeFile,
  pricingErrorMoney,
  pricingErrorUnits,
  redemption,
  renderUnits,
  savedFiles,
  taxCancellation,
  taxIssue,
  taxLine,
  taxSummary,
  unitCancellation,
  unitIssue,
  type UnitWorld,
} from "@/test/units";

/** The rows of the activity of a world, each with the label and the lines of its first cell, and its amount. */
async function activityOf(world: Partial<UnitWorld>) {
  const page = renderUnits(world);
  await page.atRest();
  const section = screen.getByRole("heading", { level: 2, name: "Activity" }).closest("section")!;
  const rows = within(section).getAllByRole("row").slice(1).map((row) => {
    const cells = within(row).getAllByRole("cell");
    return {
      label: cells[0].firstChild?.textContent,
      lines: [...cells[0].querySelectorAll("p")].map((line) => line.textContent),
      amount: cells[2].textContent,
    };
  });
  return { ...page, section, rows };
}

describe("the activity of units (customer-portal-fund-units C148, C149)", () => {
  it("says how many units were issued, at which price and of which day, with the cash of the row (C148)", async () => {
    const { rows } = await activityOf({ activity: [unitIssue()] });

    expect(rows).toEqual([
      { label: "Units issued: 9,245.5621 NBF at 1.0816", lines: ["Pricing day 2027-02-15"], amount: "-10,000.00 NZD" },
    ]);
  });

  it("says how many units were redeemed, also when the account holds none any more and when there is no cash (C149)", async () => {
    const { rows } = await activityOf({
      holdings: [],
      activity: [unitCancellation(), unitCancellation({ units: 0.5 }, { id: "t-2", cash: [] })],
    });

    expect(rows).toEqual([
      { label: "Units redeemed: 12,345.6789 NBF at 1.0850", lines: ["Pricing day 2027-02-16"], amount: "13,395.06 NZD" },
      { label: "Units redeemed: 0.5000 NBF at 1.0850", lines: ["Pricing day 2027-02-16"], amount: "" },
    ]);
  });
});

describe("the pages of the activity (customer-portal C177)", () => {
  /** As many entries as `count`, the newest first, 20 to a page; an entry is known by its units. */
  const entries = (count: number) => (page: number) => {
    const all = Array.from({ length: count }, (_, index) => unitIssue({ units: count - index }, { id: `t-${count - index}` }));
    return Response.json({ items: all.slice((page - 1) * 20, page * 20), page, pageSize: 20, totalCount: count });
  };
  const reads = (sent: () => string[]) => sent().filter((call) => call.startsWith("GET /transactions?"));
  const pageOf = (account: string, page: number) => `GET /transactions?accountId=${account}&page=${page}&pageSize=20`;
  const button = (section: HTMLElement, name: string) => within(section).queryByRole("button", { name });
  const firstLabel = (section: HTMLElement) => within(section).getAllByRole("row")[1].textContent;

  it("reads the newest 20, and the page that the pager goes to", async () => {
    const { section, sent, atRest } = await activityOf({ activity: entries(45) });

    expect(reads(sent)).toEqual([pageOf(accountId, 1)]);
    expect(firstLabel(section)).toContain("Units issued: 45.0000 NBF");
    expect(button(section, "Next")).toBeInTheDocument();
    expect(button(section, "Previous")).toBeDisabled();
    expect(section).toHaveTextContent("1 / 3");

    fireEvent.click(button(section, "Next")!);
    await atRest();
    expect(firstLabel(section)).toContain("Units issued: 25.0000 NBF");
    expect(section).toHaveTextContent("2 / 3");

    fireEvent.click(button(section, "Next")!);
    await atRest();
    expect(within(section).getAllByRole("row")).toHaveLength(6);
    expect(button(section, "Next")).toBeDisabled();
    expect(reads(sent)).toEqual([pageOf(accountId, 1), pageOf(accountId, 2), pageOf(accountId, 3)]);
  });

  it("has no pager with 20 entries", async () => {
    const { section, rows } = await activityOf({ activity: entries(20) });

    expect(rows).toHaveLength(20);
    expect(button(section, "Next")).not.toBeInTheDocument();
    expect(button(section, "Previous")).not.toBeInTheDocument();
  });

  it("starts at the first page of another account", async () => {
    const { section, sent, router, atRest } = await activityOf({ activity: entries(45) });
    expect(button(section, "Next")).toBeInTheDocument();
    fireEvent.click(button(section, "Next")!);
    await atRest();

    await act(() => router.navigate("/accounts/another"));
    await atRest();
    expect(reads(sent).filter((call) => call.includes("accountId=another"))).toEqual([pageOf("another", 1)]);
  });
});

describe("the Unit Confirmation (customer-portal-fund-units C150)", () => {
  const link = { name: "Unit confirmation" };
  /** A world whose dealt application and redemption, and their Transactions, all have the same documents. */
  const worldWith = (documents: ReturnType<typeof confirmation> | { confirmation: null }): Partial<UnitWorld> => ({
    instructions: [redemption({ ...dealt, documents }), instruction({ ...dealt, documents })],
    activity: [unitCancellation({ documents }), unitIssue({ documents })],
  });

  it("is linked on each row of the section and of the activity once it is made, and downloads the file", async () => {
    const createObjectURL = vi.fn((_blob: Blob) => "blob:document");
    Object.defineProperty(URL, "createObjectURL", { configurable: true, value: createObjectURL });
    Object.defineProperty(URL, "revokeObjectURL", { configurable: true, value: vi.fn() });
    const { section, sent } = await activityOf(worldWith(confirmation("Succeeded")));
    const instructions = screen.getByRole("table", { name: "Applications and redemptions" });

    for (const [index, part] of [section, instructions].entries()) {
      for (const row of within(part).getAllByRole("row").slice(1)) {
        expect(within(row).queryAllByRole("button", link)).toHaveLength(1);
      }
      fireEvent.click(within(part).getAllByRole("button", link)[0]);
      await waitFor(() => expect(createObjectURL).toHaveBeenCalledTimes(index + 1));
    }
    expect(sent().filter((call) => call.includes("/reports/"))).toEqual([confirmationFile, confirmationFile]);
  });

  it.each([
    ["is queued", confirmation("Queued")],
    ["is being made", confirmation("Running")],
    ["failed", confirmation("Failed")],
    ["does not exist", { confirmation: null }],
  ])("is neither linked nor named while it %s", async (_case, documents) => {
    const { section } = await activityOf(worldWith(documents));

    expect(within(section).getAllByText(/^Pricing day/)).toHaveLength(2);
    expect(screen.queryByText(/confirmation/i)).not.toBeInTheDocument();
  });
});

describe("the activity of a pricing error and of the tax of a fund (customer-portal-fund-tax C158 to C163)", () => {
  const atNoCost = "North Balanced Fund. Issued at no cost to you.";
  const withdrawable = "North Balanced Fund. This money can be withdrawn once the fund has paid it.";
  const quarter = "North Balanced Fund, quarter 2027-12-29 to 2027-12-31";

  it("says that units were issued for a pricing error, at no cost, with no price, no pricing day and no amount (C158)", async () => {
    const { rows } = await activityOf({ activity: [pricingErrorUnits()] });

    expect(rows).toEqual([{ label: "Units issued for a pricing error: 88.7397 NBF", lines: [atNoCost], amount: "" }]);
  });

  it("says that a compensation was paid, with its amount and when it can be withdrawn (C159)", async () => {
    const { rows } = await activityOf({ activity: [pricingErrorMoney()] });

    expect(rows).toEqual([{ label: "Compensation for a pricing error", lines: [withdrawable], amount: "14.65 NZD" }]);
  });

  it("links the Pricing Error Notice on both rows once it is made, and downloads the file (C160)", async () => {
    const saved = savedFiles();
    const documents = notice("Succeeded");
    const { section, sent } = await activityOf({ activity: [pricingErrorMoney({ documents }), pricingErrorUnits({ documents })] });

    const links = within(section).getAllByRole("button", { name: "Pricing error notice" });
    expect(links.map((link) => link.closest("tr"))).toEqual(within(section).getAllByRole("row").slice(1));
    fireEvent.click(links[1]);
    await waitFor(() => expect(saved).toEqual(["report.pdf"]));
    expect(sent().filter((call) => call.includes("/reports/"))).toEqual([noticeFile]);
  });

  it.each(["Queued", "Running", "Failed"])("neither links nor names a notice that is %s (C160)", async (status) => {
    const documents = notice(status);
    const { rows, section } = await activityOf({ activity: [pricingErrorMoney({ documents }), pricingErrorUnits({ documents })] });

    expect(rows.map((row) => row.lines)).toEqual([[withdrawable], [atNoCost]]);
    expect(within(section).queryByRole("button")).not.toBeInTheDocument();
  });

  it("says that units were cancelled for the tax of a quarter, with the pricing day and no amount (C161)", async () => {
    const { rows } = await activityOf({ activity: [taxCancellation()] });

    expect(rows).toEqual([
      { label: "Units cancelled for tax: 165.4511 NBF at 1.0420", lines: [quarter, "Pricing day 2028-01-03"], amount: "" },
    ]);
  });

  it("says of a Customer who left that all the units of the account were cancelled (C161)", async () => {
    const { rows } = await activityOf({ holdings: [], activity: [taxCancellation({ outcome: "Exited" })] });

    expect(rows).toEqual([
      {
        label: "Units cancelled for tax: 165.4511 NBF at 1.0420",
        lines: [quarter, "Pricing day 2028-01-03", "The fund treated you as having left. All the units of this account were cancelled."],
        amount: "",
      },
    ]);
  });

  it("says that units were issued for the tax credit of a quarter (C162)", async () => {
    const { rows } = await activityOf({ activity: [taxIssue()] });

    expect(rows).toEqual([
      { label: "Units issued for a tax credit: 40.3071 NBF at 1.0420", lines: [quarter, "Pricing day 2028-01-03"], amount: "" },
    ]);
  });

  it("keeps the row of a dealt application, and links its Unit Confirmation on no other row (C163)", async () => {
    const { rows, section } = await activityOf({
      activity: [taxCancellation(), taxIssue(), pricingErrorUnits(), unitIssue({ documents: confirmation("Succeeded") })],
    });

    expect(rows.at(-1)).toEqual({
      label: "Units issued: 9,245.5621 NBF at 1.0816",
      lines: ["Pricing day 2027-02-15", "Unit confirmation"],
      amount: "-10,000.00 NZD",
    });
    expect(rows.slice(0, -1).map((row) => row.label)).toEqual([
      "Units cancelled for tax: 165.4511 NBF at 1.0420",
      "Units issued for a tax credit: 40.3071 NBF at 1.0420",
      "Units issued for a pricing error: 88.7397 NBF",
    ]);
    expect(within(section).getAllByRole("button", { name: "Unit confirmation" })).toHaveLength(1);
  });
});

describe("the page of an account only reads (customer-portal-fund-units C151)", () => {
  /** An account with a row of each kind of this cut. */
  const full: Partial<UnitWorld> = {
    account: { reservedUnits: [{ managedFundId: fundId, symbol: "NBF", units: 100 }] },
    instructions: [
      instruction(),
      redemption(),
      redemption({ id: "d-3", ...dealt, settled: false, documents: confirmation("Succeeded") }),
      instruction({ id: "d-4", status: "Cancelled" }),
      instruction({ id: "d-5", status: "Rejected", rejectedReason: "NoUnits" }),
    ],
    activity: [unitCancellation({ documents: confirmation("Succeeded") }), unitIssue()],
  };

  it("has no form and no control but the links of the documents, and sends only GET", async () => {
    const { sent } = await activityOf(full);
    const main = screen.getByRole("main");

    expect(main.querySelectorAll("form, input, select, textarea")).toHaveLength(0);
    const shell = ["Toggle Sidebar", "Toggle theme", "Sign out"];
    expect(within(main).getAllByRole("button").map((button) => button.textContent)).toEqual([...shell, "Unit confirmation", "Unit confirmation"]);
    expect(sent().filter((call) => !call.startsWith("GET "))).toEqual([]);
    expect(sent().filter((call) => /^GET \/(?:managed-funds|instruments)\b/.test(call))).toEqual([]);
  });

  it("does not speak of an order, of buying or of selling", async () => {
    await activityOf(full);

    expect(screen.getByRole("main")).not.toHaveTextContent(/\b(?:orders?|buy|bought|sell|sold|sales?)\b/i);
  });

  it.each([
    ["is refused", () => new Response("", { status: 403 })],
    ["is not found", () => new Response("", { status: 404 })],
    ["fails", () => new Response("", { status: 500 })],
    ["does not arrive", () => Response.error()],
  ])("is the page of today when the read of the funds or of the instructions %s", async (_case, answer) => {
    const activity = [unitIssue()];
    const read = async (world: Partial<UnitWorld>) => {
      const { sent } = await activityOf({ activity, ...world });
      const paths = sent().map((call) => call.split("?")[0]);
      expect(paths).toEqual(expect.arrayContaining(["GET /dealing-funds", "GET /dealing-instructions"]));
      expect(screen.queryByRole("alert")).not.toBeInTheDocument();
      const text = screen.getByRole("main").textContent;
      cleanup();
      return text;
    };

    const today = await read({ funds: [], instructions: [] });
    expect(today).toContain("NBF27654.3211");
    expect(today).toContain("Units issued");
    expect(await read({ funds: answer, instructions: answer })).toBe(today);
    // One of the two that fails takes nothing from the other.
    expect(await read({ funds: answer, instructions: [instruction()] })).toContain("Waiting for its price");
    expect(await read({ instructions: answer })).toContain("Units of North Balanced Fund");
  });
});

describe("the page of an account only reads the tax and the updates of a fund (customer-portal-fund-tax C171)", () => {
  const exited = taxLine({ outcome: "Exited", units: 0, documents: { exitNotice: { executionId: "e-exit", status: "Succeeded" } } });
  /** An account with everything of this cut: a fund update, two tax years, and the four rows of the activity. */
  const full: Partial<UnitWorld> = {
    funds: [dealingFund({ latestFundUpdate: "2027-12-31" })],
    fundUpdates: { [fundId]: [{ quarterEnd: "2027-12-31", releasedAt: "2028-02-10T20:30:00Z" }] },
    fundTax: [taxSummary({ taxYear: 2029, final: false }), taxSummary({ lines: [exited] })],
    activity: [taxCancellation(), taxIssue(), pricingErrorUnits({ documents: notice("Succeeded") }), pricingErrorMoney()],
  };
  const titles = ["Fund updates", "Fund tax"];
  const headings = () => screen.getAllByRole("heading", { level: 2 }).map((heading) => heading.textContent);
  const reads = (sent: () => string[]) => sent().filter((call) => /fund-updates|fund-tax/.test(call)).map((call) => call.split("?")[0]);

  it("has no form and no control but the choice of the tax year and the downloads, and sends only GET", async () => {
    const { sent } = await activityOf(full);
    const main = screen.getByRole("main");

    expect(headings()).toEqual(expect.arrayContaining(titles));
    expect(main.querySelectorAll("form, textarea")).toHaveLength(0);
    const controls = [...main.querySelectorAll("input, select, button")].filter((control) => control.closest("section"));
    expect(controls.filter((control) => control.tagName === "BUTTON" && control.getAttribute("role") !== "combobox").map((button) => button.textContent))
      .toEqual(["Download", "Pricing error notice"]);
    expect(within(main).getAllByRole("combobox").map((choice) => choice.id)).toEqual(["fund-tax-year"]);
    expect(controls.filter((control) => control.tagName !== "BUTTON" && control.getAttribute("aria-hidden") !== "true")).toEqual([]);
    expect(sent().filter((call) => !call.startsWith("GET "))).toEqual([]);
    expect(sent().filter((call) => /^GET \/managed-funds\b|\/fund-tax-lines\b/.test(call))).toEqual([]);
    expect(reads(sent).sort()).toEqual([`GET /accounts/${accountId}/fund-tax-summaries`, `GET /dealing-funds/${fundId}/fund-updates`]);
  });

  it.each([
    ["is refused", () => new Response("", { status: 403 })],
    ["is not found", () => new Response("", { status: 404 })],
    ["fails", () => new Response("", { status: 500 })],
    ["does not arrive", () => Response.error()],
  ])("is the page of today when a read %s", async (_case, answer) => {
    const read = async (world: Partial<UnitWorld>) => {
      const { sent } = await activityOf({ ...full, ...world });
      expect(reads(sent)).toHaveLength(2);
      expect(screen.queryByRole("alert")).not.toBeInTheDocument();
      const page = { headings: headings(), text: screen.getByRole("main").textContent };
      cleanup();
      return page;
    };

    const today = await read({ fundUpdates: { [fundId]: [] }, fundTax: [] });
    expect(today.headings).toContain("Activity");
    expect(titles.filter((title) => today.headings.includes(title))).toEqual([]);
    expect(await read({ fundUpdates: { [fundId]: answer }, fundTax: answer })).toEqual(today);
    // One of the two that fails takes nothing from the other.
    expect((await read({ fundTax: answer })).headings).toContain("Fund updates");
    expect((await read({ fundUpdates: { [fundId]: answer } })).headings).toContain("Fund tax");
  });

  it("sends neither read for an account held elsewhere", async () => {
    const { sent } = await activityOf({ ...full, account: { custodyMode: "External" } });
    expect(reads(sent)).toEqual([]);
    expect(titles.filter((title) => headings().includes(title))).toEqual([]);
  });
});
