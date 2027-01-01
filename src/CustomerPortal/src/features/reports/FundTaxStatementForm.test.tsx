import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { reportableTaxYears, taxYearLabel } from "@/shared/time/taxYears";
import { me } from "@/test/advice";
import { chooseOption, openSelect, pickOption } from "@/test/chooseOption";
import { fifReport, fundTaxStatement, renderReports, run } from "@/test/reports";
import { savedFiles, sent } from "@/test/units";

// customer-portal-fund-tax "The Fund Tax Statement" (C172 to C174).

const name = "Fund Tax Statement";
const years = reportableTaxYears();
const form = () => screen.getByRole("button", { name: "Generate" }).closest("form")!;
const generate = () => fireEvent.submit(form());

describe("the form of the Fund Tax Statement (C172)", () => {
  it("has one field, the tax year, with every year that can be reported and the latest selected", async () => {
    const { atRest } = await renderReports();
    await chooseOption("Report", name);
    await atRest();

    expect(screen.queryByText("parameters not available in this version")).not.toBeInTheDocument();
    expect([...form().querySelectorAll("label")].map((label) => label.textContent)).toEqual(["Tax year"]);
    expect(within(form()).getByLabelText("Tax year")).toHaveTextContent(taxYearLabel(years[0]));
    expect([...form().querySelectorAll("p")].map((line) => line.textContent)).toEqual([
      "The statement can be made once each fund has applied its tax through the end of the tax year. It covers all your accounts.",
    ]);
    await openSelect("Tax year");
    expect(screen.getAllByRole("option").map((option) => option.textContent)).toEqual(years.map(taxYearLabel));
    expect(sent().filter((call) => call.includes("/tax-years/"))).toEqual([]);
  });

  it("marks no closed tax year, also when the FIF Report has read the close date before", async () => {
    await renderReports({ closedThrough: `${years[0]}-03-31` });
    await chooseOption("Report", "FIF Report");
    await screen.findByText(/^Closed: your adviser's firm/);

    await chooseOption("Report", name);
    await screen.findByText(/^The statement can be made/);
    expect(form()).not.toHaveTextContent(/closed/i);
    await openSelect("Tax year");
    expect(screen.getAllByRole("option").map((option) => option.textContent)).toEqual(years.map(taxYearLabel));
  });

  it("sends the Customer and the tax year that was chosen, as a number", async () => {
    const { bodies } = await renderReports();
    await chooseOption("Report", name);
    await openSelect("Tax year");
    await pickOption(taxYearLabel(years[1]));
    generate();

    await waitFor(() =>
      expect(bodies).toEqual([{ reportId: fundTaxStatement.id, parameters: { customerId: me.id, taxYear: years[1] } }]));
  });
});

describe("the answer to a request for a Fund Tax Statement (C173)", () => {
  const notFinal = "The tax of North Balanced Fund for tax year 2026 is not applied through 31 March 2026 yet.";

  it.each([
    ["the message of the server when a fund is not final", () => Response.json({ errors: { taxYear: [notFinal] } }, { status: 400 }), notFinal],
    ["a 404", () => Response.json({ detail: "missing" }, { status: 404 }), "Not found"],
    ["any other failure", () => new Response("", { status: 500 }), "Report is not available."],
  ])("shows %s at the form", async (_case, request, words) => {
    await renderReports({ request });
    await chooseOption("Report", name);
    generate();

    expect(await within(form()).findByText(words)).toBeInTheDocument();
  });

  it("shows a run that failed as Failed, and nothing more", async () => {
    await renderReports({ asked: run(fundTaxStatement, { id: "run-asked", status: "Failed" }) });
    await chooseOption("Report", name);
    generate();

    expect(await screen.findByText("Failed")).toHaveAttribute("data-tone", "failed");
    expect(screen.queryByRole("button", { name: "Download" })).not.toBeInTheDocument();
  });

  it("offers the download of a run that succeeded", async () => {
    const saved = savedFiles();
    await renderReports();
    await chooseOption("Report", name);
    generate();

    fireEvent.click(await screen.findByRole("button", { name: "Download" }));
    await waitFor(() => expect(saved).toHaveLength(1));
    expect(sent()).toContain("GET /reports/executions/run-asked/download");
  });
});

describe("the runs of the Fund Tax Statement in History (C174)", () => {
  it("names the tax year beside the status, and offers the download of one that succeeded", async () => {
    await renderReports({
      history: [
        run(fundTaxStatement, { id: "r-1", parameters: { customerId: me.id, taxYear: 2028 } }),
        run(fundTaxStatement, { id: "r-2", status: "Failed", parameters: { customerId: me.id, taxYear: 2027 } }),
        // The two other reports of a tax year stay as they are.
        run(fifReport, { id: "r-3", parameters: { customerId: me.id, taxYear: 2026 } }),
      ],
    });

    const history = screen.getByRole("heading", { level: 2, name: "History" }).closest("section")!;
    const rows = within(history).getAllByRole("listitem").map((item) => [...item.children].map((part) => part.textContent));
    expect(rows).toEqual([["Succeeded", "Tax year 2028", "Download"], ["Failed", "Tax year 2027"], ["Succeeded", "Download"]]);
  });
});
