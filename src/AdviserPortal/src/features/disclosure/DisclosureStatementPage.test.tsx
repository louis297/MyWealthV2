import { screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { formatInstant } from "@/shared/time/instant";
import { admin, adviser, officer } from "@/test/advice";
import {
  disclosureWorld,
  feesNote,
  firstWrittenAt,
  newFees,
  noStatement,
  nzdRates,
  renderDisclosure,
  secondWrittenAt,
  statement,
  statementPath,
  texts,
  thirdWrittenAt,
} from "@/test/disclosure";
import { problem, requestsTo, stubBrowser } from "@/test/fees";

// adviser-portal-disclosure "The firm's disclosure statement" (DS2 to DS5).

const pagePath = "/disclosure-statement";
const firstStage = "When the nature and scope of the advice is known";
const secondStage = "With the advice";
const names = [
  "Products and providers",
  "Limits of the advice",
  "Reliability events of the firm",
  "Fees",
  "Conflicts of interest and incentives",
  "Complaints and dispute resolution",
  "Duties",
];
const day = "The rates are read from your firm's fee schedules. A customer who is given this section is shown the rates of that day.";

/** The block of a section of the statement, by its heading. */
async function sectionOf(name: string) {
  return within((await screen.findByRole("heading", { name, level: 3 })).closest("[data-section]") as HTMLElement);
}

const headings = () => screen.getAllByRole("heading").map((heading) => heading.textContent);
const cells = (row: HTMLElement) => within(row).getAllByRole("cell").map((cell) => cell.textContent);

describe("the page Disclosure statement (adviser-portal-disclosure DS2 to DS4)", () => {
  beforeEach(() => stubBrowser(pagePath));

  it("shows the version, and the seven sections in their order under the headings of their stages", async () => {
    const { requests } = renderDisclosure(adviser(), pagePath);

    expect(await screen.findByRole("heading", { name: "Disclosure statement", level: 1 })).toBeInTheDocument();
    expect(
      await screen.findByText(
        "Your firm's own words about itself and its advice. You give them to a customer, and then you record on the customer's Advice tab that you did. The platform sends a customer nothing.",
      ),
    ).toBeInTheDocument();
    expect(await screen.findByText(`Version 3, written ${formatInstant(thirdWrittenAt)}`)).toBeInTheDocument();
    expect(screen.queryByText(/^What this version changed:/)).not.toBeInTheDocument();
    expect(headings()).toEqual(["Disclosure statement", firstStage, ...names.slice(0, 5), secondStage, ...names.slice(5), "Versions"]);

    const products = await sectionOf("Products and providers");
    expect(products.getByText(/We give advice on our own model portfolios\./).textContent).toBe(texts.Products);
    expect(products.getByText("Last changed materially in version 1")).toBeInTheDocument();
    expect((await sectionOf("Fees")).getByText("Last changed materially in version 2")).toBeInTheDocument();
    const reliability = await sectionOf("Reliability events of the firm");
    expect(reliability.getByText("No text. Your firm states nothing here.")).toBeInTheDocument();
    expect(reliability.queryByText(/Last changed materially/)).not.toBeInTheDocument();
    expect(screen.queryByText("Changed materially in this version")).not.toBeInTheDocument();
    expect(requestsTo(requests, "GET", statementPath)).toHaveLength(1);
  });

  it("shows what the version changed when it has a note", async () => {
    renderDisclosure(adviser(), pagePath, disclosureWorld({ statement: statement(2) }));

    expect(await screen.findByText(`What this version changed: ${feesNote}`)).toBeInTheDocument();
  });

  it("lists every version, the latest first, with what it changed materially and a link to its page", async () => {
    renderDisclosure(admin(), pagePath);

    const table = await screen.findByRole("table", { name: "Versions" });
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Version",
      "Written",
      "Changed materially",
      "What it changed",
    ]);
    expect(within(table).getAllByRole("row").slice(1).map(cells)).toEqual([
      ["Version 3", formatInstant(thirdWrittenAt), "Nothing", "—"],
      ["Version 2", formatInstant(secondWrittenAt), "Fees", feesNote],
      ["Version 1", formatInstant(firstWrittenAt), names.filter((name) => name !== "Reliability events of the firm").join(", "), "—"],
    ]);
    expect(within(table).getByRole("link", { name: "Version 2" })).toHaveAttribute("href", "/disclosure-statement/versions/2");
  });

  it.each([
    ["a TenantAdmin", admin()],
    ["an Adviser", adviser()],
    ["a ComplianceOfficer", officer()],
  ])("has no action for %s, and says who writes a new version", async (_role, me) => {
    renderDisclosure(me, pagePath);

    expect(await screen.findByText("A new version is written with the platform team.")).toBeInTheDocument();
    expect(screen.queryByRole("button")).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /new version/i })).not.toBeInTheDocument();
  });

  it("shows only its sentence for a firm that has none", async () => {
    renderDisclosure(admin(), pagePath, disclosureWorld({ statement: noStatement }));

    expect(
      await screen.findByText(
        "Your firm has no disclosure statement yet. It is written with the platform team, in your firm's own words. Until then there is nothing to record as given.",
      ),
    ).toBeInTheDocument();
    expect(headings()).toEqual(["Disclosure statement"]);
    expect(screen.queryByRole("table")).not.toBeInTheDocument();
    expect(screen.queryByText("A new version is written with the platform team.")).not.toBeInTheDocument();
  });

  it("shows the fee schedules of the day under Fees, one table for each currency", async () => {
    const usd = { currency: "USD", effectiveFrom: "2026-07-01", bands: [{ from: 0, ratePercent: 1.25 }] };
    renderDisclosure(adviser(), pagePath, disclosureWorld({ statement: statement(3, { advisoryFeeSchedules: [nzdRates, usd] }) }));

    const fees = await sectionOf("Fees");
    expect(fees.getByText("Advisory fee schedules today")).toBeInTheDocument();
    expect(fees.getByText("NZD, from 2026-01-18")).toBeInTheDocument();
    expect(within(fees.getByRole("table", { name: "NZD, from 2026-01-18" })).getAllByRole("row").slice(1).map(cells)).toEqual([
      ["0", "1%"],
      ["500,000", "0.75%"],
    ]);
    expect(within(fees.getByRole("table", { name: "USD, from 2026-07-01" })).getAllByRole("row").slice(1).map(cells)).toEqual([["0", "1.25%"]]);
    expect(fees.getByText(day)).toBeInTheDocument();
    expect((await sectionOf("Duties")).queryByText(day)).not.toBeInTheDocument();
  });

  it("says so when the firm has no fee schedule today", async () => {
    renderDisclosure(adviser(), pagePath, disclosureWorld({ statement: statement(3, { advisoryFeeSchedules: [] }) }));

    const fees = await sectionOf("Fees");
    expect(fees.getByText("Your firm has no advisory fee schedule today.")).toBeInTheDocument();
    expect(fees.getByText(day)).toBeInTheDocument();
  });

  it.each([
    ["a TenantAdmin", admin(), true],
    ["an Adviser", adviser(), true],
    ["a ComplianceOfficer", officer(), false],
  ])("shows %s the link Advisory fees when the role may open them", async (_role, me, linked) => {
    renderDisclosure(me, pagePath);

    const link = (await sectionOf("Fees")).queryByRole("link", { name: "Advisory fees" });
    if (linked) {
      expect(link).toHaveAttribute("href", "/fees/advisory");
    } else {
      expect(link).not.toBeInTheDocument();
    }
  });

  it("says so when the statement cannot be read", async () => {
    renderDisclosure(admin(), pagePath, undefined, () => problem(500, {}));

    expect(await screen.findByText("The disclosure statement could not be read.")).toBeInTheDocument();
  });
});

describe("the page of a version (adviser-portal-disclosure DS5)", () => {
  beforeEach(() => stubBrowser(pagePath));

  it("shows an earlier version, what it changed materially, and that it is no longer the current one", async () => {
    renderDisclosure(officer(), `${pagePath}/versions/2`);

    expect(await screen.findByRole("heading", { name: "Version 2 of your firm's disclosure statement", level: 1 })).toBeInTheDocument();
    expect(
      await screen.findByText("This version is no longer the current one. The disclosure lines that name it still read by it."),
    ).toBeInTheDocument();
    expect(screen.getByText(`Version 2, written ${formatInstant(secondWrittenAt)}`)).toBeInTheDocument();
    expect(screen.getByText(`What this version changed: ${feesNote}`)).toBeInTheDocument();
    const fees = await sectionOf("Fees");
    expect(fees.getByText(newFees)).toBeInTheDocument();
    expect(fees.getByText("Changed materially in this version")).toBeInTheDocument();
    expect(screen.getAllByText("Changed materially in this version")).toHaveLength(1);
    expect(screen.queryByText(/fee schedule/i)).not.toBeInTheDocument();
    expect(screen.queryByRole("table")).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Disclosure statement" })).toHaveAttribute("href", pagePath);
  });

  it("does not say so of the current one", async () => {
    renderDisclosure(adviser(), `${pagePath}/versions/3`);

    expect(await screen.findByRole("heading", { name: "Version 3 of your firm's disclosure statement" })).toBeInTheDocument();
    expect(await sectionOf("Duties")).toBeDefined();
    expect(screen.queryByText(/no longer the current one/)).not.toBeInTheDocument();
  });

  it("shows Not found for a number that is no version", async () => {
    renderDisclosure(adviser(), `${pagePath}/versions/9`);

    expect(await screen.findByText("Not found")).toBeInTheDocument();
  });
});
