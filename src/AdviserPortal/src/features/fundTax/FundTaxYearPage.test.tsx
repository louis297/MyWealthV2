import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser, problem } from "@/test/fees";
import {
  attributedReads, filesCall, fundTaxYear, holderOfNothing, madeFile, openTaxYear, quarterId, renderTax, T, taxYearCall, taxYearHoldersCall, untaxedHolder, yearHolder,
} from "@/test/fundTax";
import { page, queriesTo, requestsOf, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";

const path = `${T}/years/2028`;
const waits = "text-status-attention-foreground";
const holders = page([yearHolder(), untaxedHolder()]);
const render = (year: unknown = fundTaxYear(), answers: Record<string, unknown> = {}, me = feeUser(), search = "") =>
  renderTax(`${path}${search}`, { ...attributedReads, [taxYearCall]: year, [taxYearHoldersCall]: holders, [filesCall]: page([madeFile()]), ...answers }, me);
const heading = () => screen.findByRole("heading", { level: 2, name: "Tax year 2028" });
const holdersTable = () => screen.findByRole("table", { name: "Unit holders" });
const detail = (label: string) => screen.getByText(label, { selector: "dt" }).nextElementSibling as HTMLElement;

describe("The page of a tax year of a fund (adviser-portal-fund-tax-statements TS4)", () => {
  it("shows its days, its state, the IRD number of the fund and the two days, with no tone on one that has passed", async () => {
    render();

    const head = (await heading()).closest("section") as HTMLElement;
    expect(within(head).getByText("2027-12-29 to 2028-03-31")).toBeInTheDocument();
    expect(within(head).getByText("Final")).not.toHaveClass(waits);
    expect(detail("IRD number of the fund")).toHaveTextContent("049091850");
    expect(detail("Currency")).toHaveTextContent("NZD");
    expect(detail("15 May after the tax year")).toHaveTextContent("2028-05-15");
    expect(detail("31 May after the tax year")).toHaveTextContent("2028-05-31");
    expect(document.querySelector(`.${waits}`)).toBeNull();
    expect(screen.getByText(
      "The platform works these two days out from the tax year: the first for the yearly information for Inland Revenue, the second for the statements to unit holders. It sends no reminder and stops nothing on either day.",
    )).toBeInTheDocument();
    expect(screen.queryByText(/^The year is not final\./)).not.toBeInTheDocument();
    expect(screen.queryByText(/^A quarter of this year was held and released/)).not.toBeInTheDocument();
  });

  it("says that a year is not final, and that a day of it was not complete", async () => {
    render(openTaxYear({ complete: false }));

    await heading();
    expect(screen.getByText("Not final: applied through 2027-12-31")).toHaveClass(waits);
    expect(screen.getByText(
      "The year is not final. The figures are of the quarters applied so far, and no file of the year can be made.",
    )).toBeInTheDocument();
    expect(screen.getByText(
      "A quarter of this year was held and released: a day of its income was not complete. The figures are what the platform did.",
    )).toBeInTheDocument();
  });

  it("says Not set for a fund with no IRD number, with the way to the Overview", async () => {
    render(fundTaxYear({ fundIrdNumber: null }));

    await heading();
    expect(within(detail("IRD number of the fund")).getByText("Not set")).toHaveClass(waits);
    expect(within(detail("IRD number of the fund")).getByRole("link", { name: "Overview" })).toHaveAttribute("href", T);
  });

  it.each([["a fund with no quarter in it", 404, {}], ["what is no year", 400, { errors: { TaxYear: ["TaxYear must be a whole number."] } }]])(
    "says Not found for %s, and asks for none of its lists", async (_case, status, body) => {
      const { requests } = render(() => problem(status, body));

      expect(await screen.findByText("Not found")).toBeInTheDocument();
      expect(screen.getByRole("navigation", { name: "Fund tax pages" })).toBeInTheDocument();
      expect([...requestsOf(requests, "GET", taxYearHoldersCall), ...requestsOf(requests, "GET", filesCall)]).toEqual([]);
    });

  it("says that the year could not be read", async () => {
    render(() => problem(500, {}));

    expect(await screen.findByText("The tax year could not be read.")).toBeInTheDocument();
  });
});

describe("The figures of a tax year (adviser-portal-fund-tax-statements TS5)", () => {
  it("stand under the names and the positions of Inland Revenue, each a field of the read", async () => {
    render();

    const figures = await screen.findByRole("table", { name: "The year" });
    expect(tableRows(figures)).toEqual([
      ["Position", "Element", "Figure"],
      ["5", "Period end date", "2028-03-31"],
      ["6", "Total number of certificates", "5"],
      ["7", "Total income/loss", "12,500.00"],
      ["8", "Total tax credits used", "2,025.62"],
      ["9", "PIE tax paid / credited", "510.43"],
      ["10", "Taxable income/loss taxed at low and/or mid rate(s)", "915.00"],
      ["11", "PIE tax paid / credited at low and/or mid rate(s)", "-9.87"],
      ["12", "Total tax credits on income at low and/or mid rate(s)", "170.00"],
      ["13", "Zero-rated exited investor taxable income/loss", "2,006.12"],
      ["14", "Total zero-rated attributed foreign tax credits", "140.01"],
      ["16", "Total zero-rated attributed IC tax credits", "158.01"],
      ["18", "Zero-rated exited investor's tax payment for exit period", "0.00"],
      ["Positions 15 and 17 are 0.00 in every file: the platform holds no other tax credit and no RWT credit of a fund."],
    ]);
    for (const words of [
      "The sums of the tax summaries of this fund's unit holders, under the names and the positions of Inland Revenue's annual reconciliation. The platform does not say that a figure is the one a return asks for.",
      "Position 13 holds every line that the fund did not tax: of a unit holder who left, and of one who notified 0%.",
    ]) {
      expect(screen.getByText(words)).toBeInTheDocument();
    }
  });

  it("are not worked out again when they do not add up", async () => {
    render(fundTaxYear({ totalIncome: 1, taxPaid: -2, lowerRates: { attributedIncome: -3, netTax: 4, creditsAttributed: 5 } }));

    const rows = tableRows(await screen.findByRole("table", { name: "The year" }));
    expect(rows.filter(([position]) => ["7", "9", "10", "11", "12"].includes(position ?? "")).map((row) => row[2])).toEqual(["1.00", "-2.00", "-3.00", "4.00", "5.00"]);
  });
});

describe("The quarters of a tax year (adviser-portal-fund-tax-statements TS6)", () => {
  it("link to the page of each and show the words of their status", async () => {
    render(openTaxYear());

    const quarters = await screen.findByRole("table", { name: "Quarters" });
    expect(tableRows(quarters)).toEqual([
      ["Quarter", "Days", "Status"],
      ["Quarter 3", "2027-12-29 to 2027-12-31", "Applied"],
      ["Quarter 4", "2028-01-01 to 2028-03-31", "Held"],
    ]);
    expect(within(quarters).getByRole("link", { name: "Quarter 3" })).toHaveAttribute("href", `${T}/quarters/${quarterId}`);
    expect(within(quarters).getByText("Held")).toHaveClass(waits);
  });
});

describe("The unit holders of a tax year (adviser-portal-fund-tax-statements TS7, TS8)", () => {
  it("are shown as a certificate names them, in the order of the read", async () => {
    const { requests } = render(fundTaxYear(), {
      [taxYearHoldersCall]: page([yearHolder(), untaxedHolder(), untaxedHolder({ accountId: "x", holder: holderOfNothing })]),
    });

    const table = await holdersTable();
    const ofD = ["M2Q9XTB4K-2028", "0 %", "1,166.12", "0.00", "0.00", "1,166.12"];
    expect(tableRows(table)).toEqual([
      ["Customer", "Account", "Name on the certificate", "IRD number", "Reference", "Rate at the end of the year", "Total income or loss", "Credits used",
        "Tax paid or credited", "Not taxed by the fund", "Missing"],
      ["Customer B", "B NZD", "Bo Example", "****8576", "J8N3R5TWD-2028", "28 %The rate changed in the year.", "2,915.38", "570.08", "150.16", "0.00", ""],
      ["Customer D", "D NZD", "Delta Example Limited", "None stored", ...ofD, "IRD numberTax details"],
      ["Customer D", "D NZD", "Customer D", "None stored", ...ofD, "IRD number, Address, Date of birthTax details"],
    ]);
    expect(numericColumns(table)).toEqual(numericOnly(["Total income or loss", "Credits used", "Tax paid or credited", "Not taxed by the fund"]));
    expect(within(table).getByRole("link", { name: "Customer B" })).toHaveAttribute("href", "/customers/b1b1b1b1-0000-4000-8000-000000000001");
    expect(within(table).getByRole("link", { name: "B NZD" })).toHaveAttribute("href", "/accounts/b0b0b0b0-0000-4000-8000-000000000001");
    expect(within(table).getByText("IRD number, Address, Date of birth")).toHaveClass(waits);
    expect(screen.getByText(
      "One row is one certificate: one Account in this fund. A name, an address and a date of birth are those of the approved due diligence record, read now. A file reads them again when it is made. A unit holder with something missing is still written to the file, with the value Inland Revenue's layout gives for it.",
    )).toBeInTheDocument();
    expect(queriesTo(requests, taxYearHoldersCall)).toEqual([{ page: "1", pageSize: "20" }]);
  });

  it("are filtered by what is missing, with the names ticked in the address", async () => {
    const { requests, router } = render(fundTaxYear(), { [taxYearHoldersCall]: page([untaxedHolder()], 41) }, feeUser(), "?page=2");

    await holdersTable();
    const filter = screen.getByRole("group", { name: "Missing" });
    expect(within(filter).getAllByRole("checkbox").map((box) => (box as HTMLInputElement).labels?.[0].textContent)).toEqual(["IRD number", "Address", "Date of birth"]);
    fireEvent.click(within(filter).getByRole("checkbox", { name: "Date of birth" }));
    fireEvent.click(within(filter).getByRole("checkbox", { name: "IRD number" }));
    await waitFor(() => expect(queriesTo(requests, taxYearHoldersCall).at(-1)).toEqual({ missing: "IrdNumber,DateOfBirth", page: "1", pageSize: "20" }));
    expect(new URLSearchParams(router.state.location.search).get("missing")).toBe("IrdNumber,DateOfBirth");
    fireEvent.click(within(filter).getByRole("checkbox", { name: "Date of birth" }));
    await waitFor(() => expect(queriesTo(requests, taxYearHoldersCall).at(-1)).toEqual({ missing: "IrdNumber", page: "1", pageSize: "20" }));
    expect(queriesTo(requests, taxYearHoldersCall)[0]).toEqual({ page: "2", pageSize: "20" });
  });

  it("are those of one account when the address names it, with the way back to all", async () => {
    const { requests } = render(fundTaxYear(), {}, feeUser(), "?accountId=a-1&missing=Address");

    await holdersTable();
    expect(queriesTo(requests, taxYearHoldersCall)).toEqual([{ accountId: "a-1", missing: "Address", page: "1", pageSize: "20" }]);
    expect(screen.getByText(/^One account only\./)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Show all" })).toHaveAttribute("href", `${path}?missing=Address`);
  });

  it.each([["", "No unit holder has a tax line in an applied quarter of this tax year."], ["?missing=Address", "No unit holder matches these filters."]])(
    "say that there is none%s", async (search, words) => {
      render(fundTaxYear(), { [taxYearHoldersCall]: page([]) }, feeUser(), search);

      expect(await screen.findByText(words)).toBeInTheDocument();
    });

  it("say why they could not be read", async () => {
    render(fundTaxYear(), { [taxYearHoldersCall]: () => problem(400, { errors: { Missing: ["Missing must be one or more of the names."] } }) }, feeUser(), "?missing=x");

    expect(await screen.findByText("Missing must be one or more of the names.")).toBeInTheDocument();
  });

  it.each([["a TenantAdmin", feeUser(), true], ["a ComplianceOfficer", officer(), false]])(
    "link for %s to the tax details of one with no IRD number stored, where the role opens them (TS8)", async (_who, me, opens) => {
      render(fundTaxYear(), { [taxYearHoldersCall]: page([yearHolder({ holder: { ...holderOfNothing, missing: ["Address"] } }), untaxedHolder()]) }, me);

      const links = within(await holdersTable()).queryAllByRole("link", { name: "Tax details" });
      expect(links.map((link) => link.getAttribute("href"))).toEqual(opens ? ["/customers/d1d1d1d1-0000-4000-8000-000000000001/tax"] : []);
    });
});

describe("The files of a tax year (adviser-portal-fund-tax-statements TS3, TS4)", () => {
  it("are those of the year, with no filter", async () => {
    const { requests } = render();

    expect(tableRows(await screen.findByRole("table", { name: "Inland Revenue files" }))[1][1]).toBe("Certificates file (layout IR854)");
    expect(queriesTo(requests, filesCall)).toEqual([{ taxYear: "2028", page: "1", pageSize: "20" }]);
    expect(screen.queryByLabelText("Kind")).not.toBeInTheDocument();
    expect(screen.queryByLabelText("Tax year")).not.toBeInTheDocument();
  });

  it("say that none was made", async () => {
    render(fundTaxYear(), { [filesCall]: page([]) });

    expect(await screen.findByText("No file was made.")).toBeInTheDocument();
  });
});
