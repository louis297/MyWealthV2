import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { chooseOption, optionsOf } from "@/test/chooseOption";
import { problem } from "@/test/fees";
import { attributedReads, filesCall, madeFile, madeReturn, renderTax, sha256, T, taxYearsCall, taxYearSummary } from "@/test/fundTax";
import { page, queriesTo, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";
import { formatInstant } from "@/shared/time/instant";

const path = `${T}/years`;
const table = () => screen.findByRole("table", { name: "Inland Revenue files" });
const first = { page: "1", pageSize: "20" };
const render = (files: unknown, search = "") =>
  renderTax(`${path}${search}`, { ...attributedReads, [taxYearsCall]: page([taxYearSummary()]), [filesCall]: files });

describe("The Inland Revenue files that were made (adviser-portal-fund-tax-statements TS3)", () => {
  afterEach(() => vi.unstubAllGlobals());

  it("are listed with the words of their kind, in the order of the read", async () => {
    const { requests } = render(page([
      madeFile(),
      madeFile({ id: "ir-2", kind: "AnnualReconciliation", lines: 1, investorNumbersMissing: 0 }),
      madeReturn(),
    ]));

    const files = await table();
    const shortHash = "9f2c41d07ab3";
    expect(tableRows(files)).toEqual([
      ["Made", "Kind", "Tax year", "Quarter", "Period end", "Lines", "Without an IRD number", "Hash", "Made by"],
      [formatInstant("2028-05-10T01:15:00Z"), "Certificates file (layout IR854)", "2028", "", "2028-03-31", "5", "2", shortHash, "Alex Admin"],
      [formatInstant("2028-05-10T01:15:00Z"), "Annual reconciliation file (layout IR853)", "2028", "", "2028-03-31", "1", "", shortHash, "Alex Admin"],
      [formatInstant("2028-01-20T03:00:00Z"), "Periodic return file (layout IR852)", "2028", "Quarter 3", "2027-12-31", "1", "", shortHash, "Alex Admin"],
    ]);
    expect(numericColumns(files)).toEqual(numericOnly(["Lines", "Without an IRD number"]));
    expect(screen.getByText(
      "Each row says that a person made a file, and what it held. It does not say that the file was filed. The platform keeps no file: one is made again from the same rows, and its hash differs when a name, an address or an IRD number changed since.",
    )).toBeInTheDocument();
    expect(queriesTo(requests, filesCall)).toEqual([first]);
  });

  it("copy all 64 digits of a hash", async () => {
    const writeText = vi.fn(async () => undefined);
    render(page([madeFile()]));
    vi.stubGlobal("navigator", { ...navigator, clipboard: { writeText } });

    fireEvent.click(within(await table()).getByRole("button", { name: "Copy" }));
    expect(await screen.findByRole("button", { name: "Copied" })).toBeInTheDocument();
    expect(writeText).toHaveBeenCalledExactlyOnceWith(sha256);
    expect(sha256).toHaveLength(64);
  });

  it("have two filters, which are in the address and go back to the first page", async () => {
    const { requests, router } = render(page([madeFile()], 60), "?page=2");

    await table();
    expect(await optionsOf("Kind")).toEqual([
      "All", "Periodic return file (layout IR852)", "Annual reconciliation file (layout IR853)", "Certificates file (layout IR854)",
    ]);
    fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });
    await chooseOption("Kind", "Certificates file (layout IR854)");
    fireEvent.change(screen.getByLabelText("Tax year"), { target: { value: "2028" } });

    const all = { kind: "InvestorCertificates", taxYear: "2028" };
    await waitFor(() => expect(queriesTo(requests, filesCall).at(-1)).toEqual({ ...all, ...first }));
    expect(queriesTo(requests, filesCall)[0]).toEqual({ page: "2", pageSize: "20" });
    expect(Object.fromEntries(new URLSearchParams(router.state.location.search))).toEqual(all);
  });

  it("show a 400 at its filter", async () => {
    render(() => problem(400, { errors: { TaxYear: ["TaxYear must be a whole number."] } }), "?taxYear=next");

    expect((await screen.findByText("TaxYear must be a whole number.")).closest("[data-slot=form-part]")).toContainElement(screen.getByLabelText("Tax year"));
  });

  it.each([["", "No file was made."], ["?kind=PeriodicReturn", "No file is in this filter."]])("say that there is none%s", async (search, words) => {
    render(page([]), search);

    expect(await screen.findByText(words)).toBeInTheDocument();
  });

  it("say that they could not be read", async () => {
    render(() => problem(500, {}));

    expect(await screen.findByText("The files that were made could not be read.")).toBeInTheDocument();
  });

  it("are made on no button of the tab, which says where they are made", async () => {
    render(page([madeFile()]));

    await table();
    expect(screen.queryByRole("button", { name: /make/i })).not.toBeInTheDocument();
    expect(screen.getByText(
      "A periodic return file is made on the page of its quarter. The two files of a tax year are made on the page of the tax year.",
    )).toBeInTheDocument();
  });
});
