import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { errorOfReturn, quarterFigures, renderQuarter, sectionOf, tableIn, U, updatedFund } from "@/test/fundUpdates";
import { F } from "@/test/managedFunds";

const withPart = (part: "example" | "actualMix" | "topAssets" | "riskIndicator", overrides: Record<string, unknown>) =>
  quarterFigures({ [part]: { ...quarterFigures()[part], ...overrides } });

describe("The example, the mixes and the largest assets (adviser-portal-fund-update UP14)", () => {
  it.each([
    ["with a return after tax", {}, "a return after tax of 317.90"],
    ["with none", { returnAfterTax: null }, "no return after tax is worked out"],
  ])("says what an amount in the fund came to, %s", async (_case, overrides, end) => {
    renderQuarter(withPart("example", overrides));

    expect(within(await sectionOf("Example")).getByText(
      `For 10,000.00 NZD in the fund from 2027-04-01 to 2028-03-31: a return after fund charges of 330.05 (3.30%), other charges of 0.00, and ${end}.`,
    )).toBeInTheDocument();
  });

  it("shows the actual mix in the order of the read, a share bar beside each share, and the total", async () => {
    renderQuarter();

    const mix = await sectionOf("Actual investment mix");
    expect(tableIn(mix)).toEqual([
      ["Asset category", "Value", "Share"],
      ["Cash and cash equivalents", "116,440.00 NZD", "13.86%"],
      ["Australasian equities", "396,000.00 NZD", "47.14%"],
      ["Other", "1,302.36 NZD", "0.16%"],
      ["Unknown", "16,600.00 NZD", "1.98%"],
      ["Total", "840,102.36 NZD", ""],
    ]);
    expect([...mix.querySelectorAll<HTMLElement>("[data-slot=share-bar-fill]")].map((fill) => fill.style.width)).toEqual(["13.86%", "47.14%", "0.16%", "1.98%"]);
    expect(within(mix).getByText("Each share is rounded by itself, so the shares need not add up to 100.")).toBeInTheDocument();
  });

  it("marks an actual mix that leaves an asset out", async () => {
    renderQuarter(withPart("actualMix", { complete: false }));

    expect(await sectionOf("Actual investment mix Incomplete")).toBeInTheDocument();
  });

  it("shows the target mix of the quarter end with its ranges, and the link to the tab", async () => {
    renderQuarter();

    const mix = await sectionOf("Target investment mix");
    expect(within(mix).getByText("From the fund's first day")).toBeInTheDocument();
    expect(tableIn(mix).slice(0, 3)).toEqual([
      ["Asset category", "Target", "Range"], ["Cash and cash equivalents", "10%", "0% to 20%"], ["International fixed interest", "5%", "No range"],
    ]);
    expect(within(mix).getByRole("link", { name: "Target mix" })).toHaveAttribute("href", `${U}/target-mix`);
  });

  it("says from which day a later target mix holds, and that none is stated", async () => {
    const { unmount } = renderQuarter(quarterFigures({ targetMix: { id: "m-2", effectiveFrom: "2028-01-01", rows: [{ category: "Other", percent: 100, min: null, max: null }] } }));

    expect(within(await sectionOf("Target investment mix")).getByText("From 2028-01-01")).toBeInTheDocument();
    unmount();
    renderQuarter(quarterFigures({ targetMix: null }));
    const none = await sectionOf("Target investment mix");
    expect(within(none).getByText("Not stated for this quarter end.")).toBeInTheDocument();
    expect(within(none).queryByRole("table")).not.toBeInTheDocument();
    expect(within(none).getByRole("link", { name: "Target mix" })).toHaveAttribute("href", `${U}/target-mix`);
  });

  it("shows the largest assets, each type in words and a country, or that none is stated, or a dash for cash", async () => {
    renderQuarter();

    const assets = await sectionOf("Largest assets");
    expect(tableIn(assets)).toEqual([
      ["Name", "Type", "Country", "Value", "Share of the net asset value"],
      ["Koru Holdings (KORU)", "Australasian equities", "NZ", "396,000.00 NZD", "47.22%"],
      ["Harbour Growth Fund (HGF)", "Interest in a diversified fund", "Not stated", "159,360.00 NZD", "19.00%"],
      ["Cash (NZD)", "Cash and cash equivalents", "—", "109,800.00 NZD", "13.09%"],
      ["Acme Corporation (ACME.SIM)", "Unknown", "US", "16,600.00 NZD", "1.98%"],
    ]);
    expect(within(assets).getByText(
      "Together 100.01% of the net asset value. The list can come to more than 100%, since the fund owes something on most days.",
    )).toBeInTheDocument();
  });

  it("says that a share of nothing is not available", async () => {
    renderQuarter(quarterFigures({
      actualMix: { total: 0, complete: true, categories: [{ category: "Other", value: 0, percent: null }] },
      topAssets: { totalPercent: null, items: [{ ...(quarterFigures().topAssets.items as object[])[2], percentOfNetAssetValue: null }] },
    }));

    expect(tableIn(await sectionOf("Actual investment mix"))[1]).toEqual(["Other", "0.00 NZD", "Not available"]);
    const assets = await sectionOf("Largest assets");
    expect(tableIn(assets)[1].at(-1)).toBe("Not available");
    expect(within(assets).queryByText(/^Together/)).not.toBeInTheDocument();
  });
});

describe("The risk indicator (adviser-portal-fund-update UP15)", () => {
  it.each([
    ["FundReturns", "From the weekly returns of the five years to 2028-03-31."],
    ["FundReturnsShort", "From 60 weekly returns, 2027-02-05 to 2028-03-31: fewer than five years. No market index return fills the rest."],
  ])("shows the category and the standard deviation with what they rest on: %s", async (basis, words) => {
    renderQuarter(withPart("riskIndicator", { basis }));

    const risk = await sectionOf("Risk indicator");
    for (const text of ["Risk category 4 of 7", "Annualised standard deviation 6.84%", words]) {
      expect(within(risk).getByText(text)).toBeInTheDocument();
    }
    expect(risk).not.toHaveTextContent(/Stated by your firm|stated category/);
  });

  it("says why none is worked out", async () => {
    renderQuarter(withPart("riskIndicator", { basis: "NotAvailable", weeks: 31, category: null, annualisedStandardDeviationPercent: null }));

    const risk = await sectionOf("Risk indicator");
    expect(within(risk).getByText("Not worked out: the fund has 31 weekly returns, fewer than 52.")).toBeInTheDocument();
    expect(risk).not.toHaveTextContent(/Risk category|standard deviation/);
  });

  it("shows a stated category over what was worked out", async () => {
    renderQuarter(withPart("riskIndicator", { stated: { category: 5, basis: "Five years of a comparable index." } }));

    const risk = await sectionOf("Risk indicator");
    const stated = within(risk).getByText("Stated by your firm: category 5. Five years of a comparable index.");
    expect(within(risk).getByText("The document prints the stated category. What the platform worked out is beside it.")).toBeInTheDocument();
    expect(stated.compareDocumentPosition(within(risk).getByText("Risk category 4 of 7"))).toBe(Node.DOCUMENT_POSITION_FOLLOWING);
  });

  it("says that there is no market index", async () => {
    renderQuarter();

    expect(within(await sectionOf("Market index")).getByText("Not available: the platform holds no market index.")).toBeInTheDocument();
  });
});

describe("The notes and the pricing errors of a quarter end (adviser-portal-fund-update UP16)", () => {
  it("shows each code in its words, a pricing error once, and a code it does not know as sent", async () => {
    const notes = [
      "ReturnsFromUnitPrices", "NoMarketIndex", "TaxFrom", "TaxTo", "NoTax", "TaxIncomplete", "PricingError", "PricingError", "ValueIncomplete", "ChargesEstimated",
      "ChargesIncomplete", "ChargesOfUnderlyingFunds", "RiskShortHistory", "RiskNotAvailable", "RiskStated", "MixUnknown", "MixOther", "Country", "SomethingNew",
    ];
    renderQuarter(quarterFigures({ notes }), { [F]: updatedFund({ multiRatePieTo: "2028-02-29" }) });

    const shown = await sectionOf("Notes the document carries");
    expect(within(shown).getAllByRole("listitem").map((item) => item.textContent)).toEqual([
      "Returns are worked out from the published unit prices.",
      "No market index return is shown.",
      "The fund's tax settings hold from 2027-12-29. Returns after tax count no tax before that day.",
      "The fund's tax settings end on 2028-02-29. Returns after tax count no tax after that day.",
      "The fund has no tax settings. No return after tax is worked out.",
      "The income of some days could not be worked out in full. The tax in the returns after tax leaves out what was missing.",
      "A pricing error is recorded for a unit price that the figures read. The returns use the published price.",
      "Some assets of the fund could not be valued on 2028-03-31. The total value, the mix and the largest assets leave them out.",
      "The fund charges are an estimate: the fund has not existed for a whole year to 31 March.",
      "On some days of the period the value of the fund left an asset out.",
      "The fund charges leave out the charges inside a fund that this fund invests in.",
      "The risk indicator rests on fewer than five years of returns.",
      "No risk indicator is worked out: the fund has less than one year of weekly returns.",
      "Your firm states the risk category itself.",
      '"Unknown" is an asset that nobody has put into an asset category.',
      'The document says what "Other" is.',
      "The country of an asset is where its issuer is resident for tax, as your firm recorded it.",
      "SomethingNew",
    ]);
    expect(within(shown).getByText(/^The texts of the document are those of the tab/)).toHaveTextContent(
      "The texts of the document are those of the tab Texts as they are when it is made.",
    );
    expect(within(shown).getByRole("link", { name: "Texts" })).toHaveAttribute("href", `${U}/texts`);
  });

  it("names the pricing errors that the figures read past, and nothing with none", async () => {
    const { unmount } = renderQuarter(quarterFigures({ pricingErrors: [errorOfReturn({ status: "Applied" })] }));

    const errors = await sectionOf("Pricing errors");
    expect(within(errors).getByRole("listitem")).toHaveTextContent(
      "The unit price of 2027-11-15 was 1.0210. A pricing error is recorded for that day, applied: the correct price was 1.0192 (0.18%). The return uses the published price. Pricing errors",
    );
    expect(within(errors).getByRole("link", { name: "2027-11-15" })).toHaveAttribute("href", `${F}/unit-prices/2027-11-15`);
    expect(within(errors).getByRole("link", { name: "Pricing errors" })).toHaveAttribute("href", `${F}/pricing-errors`);
    unmount();
    renderQuarter();
    await sectionOf("Notes the document carries");
    expect(screen.queryByRole("heading", { name: "Pricing errors" })).not.toBeInTheDocument();
  });
});
