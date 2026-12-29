import { describe, expect, it } from "vitest";

// adviser-portal-fund-pricing-errors PE39: what the pages of the pricing errors of a fund say, read from their sources.

const sources = Object.entries(
  import.meta.glob<string>(
    ["./*.{ts,tsx}", "../reports/PricingErrorGenerate.tsx", "../managedFunds/PricingTermsFields.tsx", "!./*.test.{ts,tsx}"],
    { query: "?raw", import: "default", eager: true },
  ),
).map(([file, text]) => [file, text.replace(/\/\*[\s\S]*?\*\//g, "").replace(/^\s*\/\/.*$/gm, "")]);
const found = (pattern: RegExp) => sources.flatMap(([file, text]) => [...text.matchAll(pattern)].map((match) => `${file}: ${match[0]}`));

/** Each place that says "material": the outcome that is proposed or decided, or the name of the threshold. */
const saysMaterial = [
  "Material: the accounts that got too little are compensated, and each is given a notice",
  "Not material: nobody is compensated and no notice is made",
  "before the error is proposed as material",
  "Two people of your firm decided that this error is not material.",
  "Whether the error is material is decided by two people of your firm",
  "Not due: the error is not material.",
  "two people of your firm say whether the error is material",
  "Your firm still says whether an error is material.",
  "Materiality threshold",
  "Material: \"Material\", NotMaterial: \"Not material\"",
  "NotMaterial: \"Not material\"",
];

describe("the pages of the pricing errors of a fund (adviser-portal-fund-pricing-errors PE39)", () => {
  it("reads the sources of the feature", () => {
    expect(sources.map(([file]) => file)).toEqual(
      expect.arrayContaining([
        "./PriceChecksPage.tsx", "./PriceCheckDayPage.tsx", "./PricingErrorsPage.tsx", "./PricingErrorFormPage.tsx", "./PricingErrorPage.tsx",
        "./CompensationLines.tsx", "./PricingErrorDeals.tsx", "./PricingErrorBlocks.tsx", "./pricingErrorText.ts",
        "../reports/PricingErrorGenerate.tsx", "../managedFunds/PricingTermsFields.tsx",
      ]),
    );
  });

  it("works out no amount, no price and no percentage: every figure is a field of a read", () => {
    const figure =
      "(?:\\w*(?:Price|NetAssetValue|Percent|Amount|Value|Excess|Units|Short|Count)|amount|units|loss|fundLoss|compensation|overstatement|difference|unitsIssued|amountPaid|unitsOnIssue|amountOutsidePlatform)";
    expect(found(new RegExp(`\\.${figure}\\)?\\s+[-+*/]\\s+[\\w(]`, "g"))).toEqual([]);
    expect(found(new RegExp(`[\\w)]\\s+[-+*/]\\s+\\(?(?:\\w+\\.)+${figure}\\b`, "g"))).toEqual([]);
    expect(found(/Math\.(?!max\(\.\.\.days\.map\(\(day\) => day\.key\)\))\w+|\.toFixed\(|\.reduce\(|\bsumAmounts\b/g)).toEqual([]);
  });

  it("says material only of an outcome that people propose or decide, and in the name of the threshold", () => {
    const left = sources.flatMap(([file, text]) => {
      const rest = saysMaterial.reduce((words, sentence) => words.replaceAll(sentence, ""), text.replace(/\s+/g, " "));
      // The names of the server, such as "NotMaterial" in a comparison, are no words of a page.
      return [...rest.matchAll(/.{0,40}\b(?:not )?material\b.{0,40}/gi)].map((match) => `${file}: ${match[0]}`)
        .filter((words) => !/["']Material["']/.test(words));
    });
    expect(left).toEqual([]);
  });

  it("claims nothing about the law", () => {
    expect(found(/\b(?:compliant|complies|by law)\b/gi)).toEqual([]);
  });

  it("shows a date as the server sent it", () => {
    expect(found(/new Date\(|toLocale\w*\(|Intl\./g)).toEqual([]);
  });
});
