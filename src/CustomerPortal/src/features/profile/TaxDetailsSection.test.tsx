import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { renderTaxDetails, sent } from "@/test/units";

// customer-portal-fund-tax "Tax details on the Profile page" (C153 to C155), with the tax profile of fund-tax §8.1.

const fundsRead = "GET /dealing-funds?pageSize=100";

const card = () => screen.getByText("Tax details").closest("[data-slot=card]") as HTMLElement;
const part = () => within(card()).getByRole("region", { name: "Managed funds" });
const sentences = (scope: HTMLElement) => [...scope.querySelectorAll("p")].map((line) => line.textContent);

/** The values of a part of the page, by their labels. */
function values(scope: HTMLElement) {
  return Object.fromEntries([...scope.querySelectorAll("dt")].map((label) => [label.textContent, label.nextElementSibling?.textContent]));
}

const recorded =
  "The rates that can be recorded for you: 10.5 %, 17.5 %, 28 %. A rate is used from the first day of the quarter in which you tell it.";
const notWorkedOut = "This page does not work out which rate applies to you.";

describe("the IRD number of the tax details (C153)", () => {
  it.each([
    ["is stored", { irdNumberHeld: true, irdNumber: { masked: "****1981" } }, "On file, ****1981"],
    ["is held and not stored", { irdNumberHeld: true, irdNumber: null }, "On file"],
    ["is not held", { irdNumberHeld: false, irdNumber: null }, "Not on file"],
  ])("reads what the firm has when the number %s", async (_case, profile, words) => {
    await renderTaxDetails(profile);

    expect(values(card())["IRD number"]).toBe(words);
  });
});

describe("the part Managed funds (C154, C155)", () => {
  it.each([
    [
      "Notified",
      { investorRate: { ratePercent: 10.5, notifiedOn: "2027-12-30" }, fundTaxRate: { ratePercent: 10.5, basis: "Notified" } },
      { "Rate for fund income": "10.5 %", "Rate you told us": "10.5 %, on 2027-12-30" },
      [
        "A managed fund of your adviser's firm uses this rate for the tax on your share of its income. It is the rate you told the firm.",
        `To tell the firm a new rate, contact your adviser. ${recorded}`,
        notWorkedOut,
      ],
    ],
    [
      "NotNotified",
      { investorRate: null, fundTaxRate: { ratePercent: 28, basis: "NotNotified" } },
      { "Rate for fund income": "28 %", "Rate you told us": "None" },
      [
        "No rate is on file for you, so a managed fund of your adviser's firm uses this rate.",
        `To tell the firm your rate, contact your adviser. ${recorded}`,
        notWorkedOut,
      ],
    ],
    [
      "NoIrdNumber",
      { irdNumberHeld: false, irdNumber: null, fundTaxRate: { ratePercent: 28, basis: "NoIrdNumber" } },
      // The rate that the Customer told is shown, and the sentence says why it is not used.
      { "Rate for fund income": "28 %", "Rate you told us": "10.5 %, on 2027-12-30" },
      [
        "Your adviser's firm does not hold your IRD number, so a managed fund of the firm uses this rate.",
        "A rate can be recorded once the firm holds your IRD number. Contact your adviser.",
        notWorkedOut,
      ],
    ],
    [
      "NonResident",
      { taxResidency: "Overseas", fundTaxRate: { ratePercent: 28, basis: "NonResident" } },
      { "Rate for fund income": "28 %", "Rate you told us": "10.5 %, on 2027-12-30" },
      ["Your tax residency on file is Overseas, so a managed fund of your adviser's firm uses this rate."],
    ],
  ])("says which rate a fund uses, why, and how to tell a rate, for the basis %s", async (_basis, profile, rates, words) => {
    await renderTaxDetails(profile);

    expect(values(part())).toEqual(rates);
    expect(sentences(part())).toEqual(words);
  });

  it("stands between the sentence about interest and the last line of the section", async () => {
    await renderTaxDetails();

    const all = sentences(card());
    expect(all[0]).toBe("Tax taken from your interest: 17.5 %");
    expect(all.at(-1)).toBe("To change these details, contact your adviser.");
    expect(all.slice(1, -1)).toEqual(sentences(part()));
  });

  it("lists the rates as sent: for a company 0 % alone", async () => {
    await renderTaxDetails({ investorRate: null, investorRates: [0], fundTaxRate: { ratePercent: 28, basis: "NotNotified" } });

    expect(sentences(part())[1]).toContain("The rates that can be recorded for you: 0 %. A rate is used");
  });

  it.each([
    ["the firm has no fund", []],
    ["the read of the funds is refused", () => new Response("", { status: 403 })],
    ["the read of the funds fails", () => new Response("", { status: 500 })],
  ])("is not shown with no rate on file when %s", async (_case, funds) => {
    await renderTaxDetails({ investorRate: null, fundTaxRate: { ratePercent: 28, basis: "NotNotified" } }, funds);

    expect(sent()).toContain(fundsRead);
    expect(card()).toHaveTextContent("Tax taken from your interest: 17.5 %");
    expect(screen.queryByText(/managed fund/i)).not.toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("is shown with a rate on file whatever funds the firm has, and then asks for none", async () => {
    await renderTaxDetails({}, []);

    expect(part()).toBeInTheDocument();
    expect(sent()).not.toContain(fundsRead);
  });

  it("has no form and no button, and the page sends only GET", async () => {
    await renderTaxDetails();

    expect(part()).toBeInTheDocument();
    expect(card().querySelectorAll("form, input, select, textarea, button")).toHaveLength(0);
    expect(sent().filter((call) => !call.startsWith("GET "))).toEqual([]);
  });
});
