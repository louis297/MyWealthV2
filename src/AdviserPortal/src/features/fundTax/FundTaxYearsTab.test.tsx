import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { adviser, feeUser, problem } from "@/test/fees";
import { attributedReads, filesCall, renderTax, T, taxedFund, taxYearsCall, taxYearSummary } from "@/test/fundTax";
import { F, page, queriesTo, requestsOf, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";

const path = `${T}/years`;
const waits = "text-status-attention-foreground";
const table = () => screen.findByRole("table", { name: "Tax years" });
const render = (years: unknown, answers: Record<string, unknown> = {}, me = feeUser()) =>
  renderTax(path, { ...attributedReads, [taxYearsCall]: years, [filesCall]: page([]), ...answers }, me);

describe("The tab Tax years of the tax of a fund (adviser-portal-fund-tax-statements TS1)", () => {
  it.each([["a TenantAdmin", feeUser()], ["a ComplianceOfficer", officer()]])("shows %s its sentence and its two sections", async (_who, me) => {
    render(page([taxYearSummary()]), {}, me);

    await table();
    expect(screen.getByText(
      "A tax year is the tax lines of this fund's applied quarters, summed for each unit holder and for the fund. The platform sums what it stored. It files nothing with Inland Revenue and pays nothing.",
    )).toBeInTheDocument();
    expect(screen.getAllByRole("heading", { level: 2 }).map((heading) => heading.textContent)).toEqual(["Tax years", "Inland Revenue files"]);
  });

  it("sends an Adviser to /forbidden, with no call", async () => {
    const { requests } = render(page([taxYearSummary()]), {}, adviser());

    expect(await screen.findByText("Forbidden page")).toBeInTheDocument();
    expect(requests).toEqual([]);
  });

  it("is a link to the Overview for a fund with no tax settings, with no call of its own", async () => {
    const { requests } = render(page([]), { [F]: taxedFund({ multiRatePieFrom: null }) });

    expect(await screen.findByText(/^This fund has no tax settings\./)).toBeInTheDocument();
    expect([...requestsOf(requests, "GET", taxYearsCall), ...requestsOf(requests, "GET", filesCall)]).toEqual([]);
  });
});

describe("The tax years of a fund (adviser-portal-fund-tax-statements TS2)", () => {
  it("are shown with their state and their figures as the server sent them, in the order of the read", async () => {
    const { requests } = render(page([
      taxYearSummary({
        taxYear: 2030, from: "2029-04-01", to: "2030-03-31", through: null, final: false, certificateCount: 0, totalIncome: 0, taxPaid: 0, holdersWithoutIrdNumber: 0,
      }),
      taxYearSummary({ taxYear: 2029, from: "2028-04-01", to: "2029-03-31", through: "2028-12-31", final: false, complete: false, taxPaid: -42 }),
      taxYearSummary(),
    ]));

    const years = await table();
    expect(tableRows(years)).toEqual([
      ["Tax year", "Days", "State", "Certificates", "Total income or loss", "Tax paid or credited", "Without an IRD number"],
      ["Tax year 2030", "2029-04-01 to 2030-03-31", "No quarter applied yet", "0", "0.00", "0.00", "0"],
      ["Tax year 2029", "2028-04-01 to 2029-03-31", "Not final: applied through 2028-12-31A day of income was not complete", "5", "12,500.00", "-42.00", "2"],
      ["Tax year 2028", "2027-12-29 to 2028-03-31", "Final", "5", "12,500.00", "510.43", "2"],
    ]);
    expect(numericColumns(years)).toEqual(numericOnly(["Certificates", "Total income or loss", "Tax paid or credited", "Without an IRD number"]));
    expect(within(years).getByRole("link", { name: "Tax year 2028" })).toHaveAttribute("href", `${path}/2028`);
    for (const words of ["No quarter applied yet", "Not final: applied through 2028-12-31"]) {
      expect(within(years).getByText(words)).toHaveClass(waits);
    }
    for (const words of ["Final", "A day of income was not complete"]) {
      expect(within(years).getByText(words)).not.toHaveClass(waits);
    }
    expect(screen.getByText("Every amount is in NZD.")).toBeInTheDocument();
    expect(queriesTo(requests, taxYearsCall)).toEqual([{ page: "1", pageSize: "20" }]);
  });

  it("go through their pages, and leave the files where they are", async () => {
    const { requests } = render(page([taxYearSummary()], 21));

    const section = (await table()).closest("section") as HTMLElement;
    fireEvent.click(within(section).getByRole("button", { name: "Next" }));
    await waitFor(() => expect(queriesTo(requests, taxYearsCall)).toEqual([{ page: "1", pageSize: "20" }, { page: "2", pageSize: "20" }]));
    expect(queriesTo(requests, filesCall)).toEqual([{ page: "1", pageSize: "20" }]);
  });

  it("say that there is none", async () => {
    render(page([]));

    expect(await screen.findByText("This fund has no tax year yet. A tax year starts with the first quarter of the fund.")).toBeInTheDocument();
  });

  it("say that they could not be read", async () => {
    render(() => problem(500, {}));

    expect(await screen.findByText("The tax years of the fund could not be read.")).toBeInTheDocument();
  });
});
