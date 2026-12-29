import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { formatInstant } from "@/shared/time/instant";
import { officer } from "@/test/complianceOfficer";
import { feeUser, problem } from "@/test/fees";
import { F, renderFund, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";
import {
  appliedError,
  approvedError,
  errorPath,
  errorsPath,
  fundWithUnit,
  notMaterialError,
  pricingError,
  proposal,
  proposedError,
} from "@/test/pricingErrors";

const title = "Pricing error of 2026-12-21 to 2026-12-22";
const heading = () => screen.findByRole("heading", { level: 2, name: new RegExp(`^${title}`) });
const open = (error: unknown, me = feeUser(), ofFund = fundWithUnit()) => renderFund(errorPath, { [F]: ofFund, [errorPath]: error }, me);
const section = (name: string | RegExp) => within(screen.getByRole("heading", { name }).closest("section")!);
const item = (label: string, name: string | RegExp) => section(name).getByText(label, { selector: "dt" }).parentElement?.querySelector("dd")?.textContent;

describe("What a pricing error waits for (adviser-portal-fund-pricing-errors PE11)", () => {
  const approved =
    "Approved. The next valuation run applies it, in the dealing of the next pricing day whose price is published. The run is every day at 13:00 UTC. Nothing is posted until then.";

  it.each([
    ["Draft", pricingError(), "A draft. It posts nothing and tells nobody. Propose its outcome when the figures are right."],
    ["Proposed", proposedError(), "Proposed as Material by Blair Admin. It waits for a second TenantAdmin."],
    ["Approved", approvedError(), approved],
    [
      "Applied, not settled", appliedError(),
      "Applied on 2026-12-26, not settled: the firm's payment, a payment of the fund to a former unit holder, or a payment outside the platform is still open.",
    ],
    ["Applied, settled", appliedError({ settled: true }), "Applied on 2026-12-26 and settled."],
    [
      "Not material", notMaterialError(),
      "Two people of your firm decided that this error is not material. Nothing was issued or paid and no notice was made. The figures stay as they were worked out. Its days can be named in a later pricing error.",
    ],
  ])("says it for the status %s", async (_status, error, sentence) => {
    open(error);

    await heading();
    expect(screen.getByText(sentence)).toBeInTheDocument();
    expect(screen.queryByText(/^The held price of/)).not.toBeInTheDocument();
  });

  it("says that a held price holds an approved error too", async () => {
    open(approvedError(), feeUser(), fundWithUnit({ heldDate: "2026-12-23" }));

    await heading();
    expect(screen.getByText(`${approved} The held price of 2026-12-23 holds this too.`)).toBeInTheDocument();
  });

  it("names one day once, and shows the status beside the title", async () => {
    open(proposedError({ lastDay: "2026-12-21", dayCount: 1 }));

    const shown = await screen.findByRole("heading", { level: 2, name: /^Pricing error of 2026-12-21(?! to)/ });
    expect(within(shown).getByText("Proposed, waits for a second person")).toHaveAttribute("data-tone", "attention");
  });

  it("says Not found for an id that is no error of the fund", async () => {
    open(() => problem(404, {}));

    expect(await screen.findByText("Not found")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "All pricing errors" })).toHaveAttribute("href", errorsPath);
  });
});

describe("The figures of a pricing error (adviser-portal-fund-pricing-errors PE12)", () => {
  it("shows the record with the two texts as written", async () => {
    open(pricingError({ noticeText: null }));

    await heading();
    const of = (label: string) => item(label, new RegExp(`^${title}`));
    expect(["Found on", "Entered", "Deals", "Largest difference", "Cause", "What the notice tells a unit holder"].map(of)).toEqual([
      "2026-12-28", `Pat Admin, ${formatInstant("2026-12-28T09:30:05Z")}`, "5", "+0.49%At or above the threshold", "A consolidation was entered three days late.",
      "Not written yet.",
    ]);
    expect(
      screen.getByText("The threshold is a setting of the fund. Whether the error is material is decided by two people of your firm, not by this figure."),
    ).toBeInTheDocument();
  });

  it("shows each day with the prices in the decimals of the day", async () => {
    const [first, second] = pricingError().days;
    open(pricingError({ days: [first, { ...second, basis: "StatedValue", priceDecimals: 4, errorPercent: -0.12, reachesThreshold: false, overstatement: -1350.5 }] }));

    await heading();
    const table = screen.getByRole("table", { name: "Days" });
    expect(tableRows(table)).toEqual([
      [
        "Pricing day", "Basis", "Published price", "Correct price", "Difference", "Threshold", "Net asset value used", "Correct net asset value", "Too high by",
        "Units on issue", "Management fee on value that was not there", "Deals",
      ],
      [
        "2026-12-21", "From the net asset value", "1.10590", "1.10050", "+0.49%", "0.30%At or above the threshold", "1,107,560.00", "1,102,160.00", "5,400.00",
        "1,001,508.1781", "0.14794521", "3",
      ],
      [
        "2026-12-22", "From a value stated by a person", "1.1078", "1.1025", "-0.12%", "0.30%Below the threshold", "1,126,950.00", "1,121,550.00", "-1,350.50",
        "1,017,305.7184", "0.14794521", "2",
      ],
    ]);
    expect(numericColumns(table)).toEqual(
      numericOnly([
        "Published price", "Correct price", "Difference", "Threshold", "Net asset value used", "Correct net asset value", "Too high by", "Units on issue",
        "Management fee on value that was not there", "Deals",
      ]),
    );
    expect(within(table).getByRole("link", { name: "2026-12-21" })).toHaveAttribute("href", `${F}/unit-prices/2026-12-21`);
    expect(
      screen.getByText(
        "The correct price is the correct net asset value divided by the units the published price was worked out with. The difference is a percentage of the correct price.",
      ),
    ).toBeInTheDocument();
  });

  const totals = [
    "Accounts that got too little", "Accounts that got too much", "Accounts with no difference", "Owed to those who got too little",
    "Below the least compensation", "Units issued", "Paid into accounts", "To pay outside the platform", "What the fund lost",
    "Management fee on value that was not there",
  ];

  it("shows the totals, and that three of them are not applied yet", async () => {
    open(pricingError());

    await heading();
    expect(totals.map((label) => item(label, "Totals"))).toEqual([
      "3", "2", "0", "112.31 NZD", "1 account(s), 2.39 NZDLeast compensation 5.00 NZD", "Not applied yet", "Not applied yet", "Not applied yet", "239.00 NZD",
      "0.29589042 NZD",
    ]);
    expect(screen.getByText("An account that got too much keeps it. Your firm pays that amount into the fund.")).toBeInTheDocument();
  });

  it("shows the three when the error is applied, and says when there is no least compensation", async () => {
    const applied = appliedError();
    open({ ...applied, totals: { ...applied.totals, belowMinimumCount: 0, belowMinimumAmount: 0, minimumCompensationAmount: 0 } });

    await heading();
    expect(totals.slice(4, 8).map((label) => item(label, "Totals"))).toEqual([
      "0 account(s), 0.00 NZDNo least compensation", "88.7397", "14.65 NZD", "0.00 NZD",
    ]);
  });
});

describe("The firm's payment (adviser-portal-fund-pricing-errors PE13)", () => {
  const payment = pricingError().firmPayment;
  const awaiting =
    "Your firm pays 239.30 NZD from its own bank account into a bank account of the fund in NZD, with the reference PE-7C1E44B09A3F. The platform sends nothing. It finds the payment by the reference and the amount, which must both be exact.";
  const sentences = [awaiting, "Due once the error is applied.", "Nothing to pay.", "Not due: the error is not material."];

  it.each([
    ["an applied error that waits for it", appliedError(), awaiting],
    ["a draft", pricingError(), "Due once the error is applied."],
    ["an approved error", approvedError(), "Due once the error is applied."],
    ["an amount of 0", appliedError({ firmPayment: { ...payment, amount: 0 } }), "Nothing to pay."],
    ["an error that is not material", notMaterialError(), "Not due: the error is not material."],
  ])("says what becomes of it for %s", async (_what, error, sentence) => {
    open(error);

    await heading();
    expect(sentences.filter((words) => section("The firm's payment").queryByText(words))).toEqual([sentence]);
    expect(item("Reference", "The firm's payment")).toBe("PE-7C1E44B09A3F");
    expect(section("The firm's payment").queryByRole("link", { name: "Transaction" })).not.toBeInTheDocument();
  });

  it("shows when it was received, and its Transaction", async () => {
    open(appliedError({ settled: true, firmPayment: { ...payment, status: "Received", receivedAt: "2026-12-29T09:40:17Z", transactionId: "t-9" } }));

    await heading();
    expect(["Amount", "Status", "Received"].map((label) => item(label, "The firm's payment"))).toEqual([
      "239.30 NZD", "Received", formatInstant("2026-12-29T09:40:17Z"),
    ]);
    expect(section("The firm's payment").getByRole("link", { name: "Transaction" })).toHaveAttribute("href", "/transactions/t-9");
    expect(sentences.filter((words) => screen.queryByText(words))).toEqual([]);
  });
});

describe("The outcome, the follow-up and the report of a pricing error (adviser-portal-fund-pricing-errors PE11, PE18)", () => {
  it("shows who proposed, who approved and when it was applied", async () => {
    open(appliedError());

    await heading();
    const outcome = section("The outcome");
    expect(outcome.getByText(`Proposed as Material by Blair Admin, ${formatInstant("2026-12-28T10:00:12Z")}`)).toBeInTheDocument();
    expect(outcome.getByText("Both days are above the threshold of the fund.")).toBeInTheDocument();
    expect(outcome.getByText(`Approved by Pat Admin, ${formatInstant("2026-12-28T11:00:40Z")}`)).toBeInTheDocument();
    expect(outcome.getByText(`Applied on 2026-12-26, ${formatInstant("2026-12-28T13:00:58Z")}`)).toBeInTheDocument();
  });

  it("shows no outcome for a draft", async () => {
    open(pricingError());

    await heading();
    expect(screen.queryByRole("heading", { name: "The outcome" })).not.toBeInTheDocument();
  });

  it.each([
    [{}, "Not stated yet.", "Not stated yet."],
    [{ correctedOn: "2026-12-27", preventionSteps: "The vendor's list is read each morning." }, "2026-12-27", "The vendor's list is read each morning."],
  ])("shows the follow-up as written, or that it is not stated: %s", async (overrides, corrected, steps) => {
    open(pricingError(overrides));

    await heading();
    expect(item("Cause put right on", "The follow-up")).toBe(corrected);
    expect(item("What was done so that it does not happen again", "The follow-up")).toBe(steps);
    expect(screen.getByText("Both are your firm's words for the Pricing Error Report. They change no figure.")).toBeInTheDocument();
  });

  it.each([
    ["a TenantAdmin, of a proposed error", feeUser(), proposedError({ proposal: proposal() }), 1],
    ["a TenantAdmin, of a draft", feeUser(), pricingError(), 0],
    ["a ComplianceOfficer, of a proposed error", officer(), proposedError(), 0],
  ])("says where the report is asked for, to %s", async (_who, me, error, lines) => {
    open(error, me);

    await heading();
    expect(screen.queryAllByText(/^The Pricing Error Report of this error is asked for on the Reports page\./)).toHaveLength(lines);
    expect(screen.queryAllByRole("link", { name: "Reports" }).map((link) => link.getAttribute("href"))).toEqual(lines ? ["/reports"] : []);
  });
});
