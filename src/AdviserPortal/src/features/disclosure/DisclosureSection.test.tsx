import { screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { admin, advicePath, adviser, disclosuresPath, nothingDisclosed, officer } from "@/test/advice";
import {
  adviserStatement,
  alexRef,
  allGiven,
  askingTenant,
  disclosureWorld,
  feesChanged,
  nothingGiven,
  renderDisclosure,
  withdrawnLine,
} from "@/test/disclosure";
import { problem, requestsTo, stubBrowser } from "@/test/fees";
import type { CustomerDisclosures } from "@/features/disclosure/disclosureApi";

// adviser-portal-disclosure "The section Disclosure" (DS12, DS13), at the three days of advice-disclosure §1.1.

const firstStage = "When the nature and scope of the advice is known";
const secondStage = "With the advice";
const settingSentence = "Your firm gives advice only after the disclosure of the first stage.";

async function section() {
  return within((await screen.findByRole("heading", { name: "Disclosure" })).closest("section") as HTMLElement);
}

function open(disclosures: CustomerDisclosures, me = admin(), signedInTenant = askingTenant) {
  return renderDisclosure(me, advicePath, disclosureWorld({ disclosures }), undefined, signedInTenant);
}

describe("the section Disclosure of the tab Advice (adviser-portal-disclosure DS12, DS13)", () => {
  beforeEach(() => stubBrowser(advicePath));

  it("is the fourth section, under Advice records, from one call", async () => {
    const { requests } = open(allGiven());

    expect(await (await section()).findByText(`${firstStage}: all given.`)).toBeInTheDocument();
    await screen.findByText("Every part holds something.");
    const titles = screen.getAllByRole("heading", { level: 2 }).map((heading) => heading.textContent);
    expect(titles.indexOf("Disclosure")).toBe(titles.indexOf("Advice records") + 1);
    expect(titles.at(-1)).toBe("Disclosure");
    expect(requestsTo(requests, "GET", disclosuresPath)).toHaveLength(1);
  });

  it("says of each stage that all is given, with no list", async () => {
    open(allGiven());

    const part = await section();
    expect(await part.findByText(`${firstStage}: all given.`)).toBeInTheDocument();
    expect(part.getByText(`${secondStage}: all given.`)).toBeInTheDocument();
    expect(part.queryByRole("listitem")).not.toBeInTheDocument();
  });

  it("names what changed since it was given, and nothing that did not", async () => {
    open(feesChanged());

    const part = await section();
    expect(await part.findByText(`${firstStage}: not all given.`)).toBeInTheDocument();
    expect(part.getByText(`${secondStage}: all given.`)).toBeInTheDocument();
    expect(part.getAllByRole("listitem").map((item) => item.textContent)).toEqual(["Changed since it was given: Fees."]);
  });

  it("names what was not given, by stage, with the statement about the adviser in the first", async () => {
    open(nothingGiven());

    const part = await section();
    expect(await part.findByText(`${firstStage}: not all given.`)).toBeInTheDocument();
    expect(part.getByText(`${secondStage}: not all given.`)).toBeInTheDocument();
    expect(part.getAllByRole("listitem").map((item) => item.textContent)).toEqual([
      "Not given: Products and providers, Limits of the advice, Fees, Conflicts of interest and incentives.",
      "The statement about Alex Adviser: Not given.",
      "Not given: Complaints and dispute resolution, Duties.",
    ]);
  });

  it.each([
    ["NoStatement", "No statement written"],
    ["Changed", "Changed since it was given"],
  ])("names the statement about the adviser when it reads %s", async (state, words) => {
    open(allGiven({ natureAndScope: "Incomplete", adviser: { ...allGiven().adviser, state } }));

    const part = await section();
    expect((await part.findAllByRole("listitem")).map((item) => item.textContent)).toEqual([`The statement about Alex Adviser: ${words}.`]);
  });

  it("says that there is nothing to give when the firm has written nothing", async () => {
    open(nothingDisclosed);

    const part = await section();
    expect(await part.findByText("Your firm has no disclosure statement, so there is nothing to give yet.")).toBeInTheDocument();
    expect(part.queryByText(/all given/)).not.toBeInTheDocument();
    expect(part.getByText("Nothing is recorded as given.")).toBeInTheDocument();
  });

  it("keeps the two stages when only the adviser has a statement, and says that they have no text", async () => {
    const { financialAdviser, reliability, version, changedIn } = adviserStatement(1);
    const written = { person: alexRef, version, financialAdviser, reliability, state: "NotGiven", changedIn, given: null };
    open({ ...nothingDisclosed, adviser: written });

    const part = await section();
    expect(await part.findByText(`${firstStage}: not all given.`)).toBeInTheDocument();
    expect(part.getAllByRole("listitem").map((item) => item.textContent)).toEqual([
      "Your firm's statement has no text for it.",
      "The statement about Alex Adviser: Not given.",
      "Your firm's statement has no text for it.",
    ]);
    expect(part.queryByText(/nothing to give yet/)).not.toBeInTheDocument();
  });

  it("counts the lines in force with the latest day, and leaves out a withdrawn one", async () => {
    open(allGiven({ lines: [withdrawnLine, ...allGiven().lines] }));

    expect(await (await section()).findByText("2 disclosure lines. The latest was given on 2026-12-29.")).toBeInTheDocument();
  });

  it("says that nothing is recorded when the only line is withdrawn", async () => {
    open(nothingGiven({ lines: [withdrawnLine] }));

    expect(await (await section()).findByText("Nothing is recorded as given.")).toBeInTheDocument();
  });

  it("counts one line in the singular", async () => {
    open(allGiven({ lines: allGiven().lines.slice(0, 1) }));

    expect(await (await section()).findByText("1 disclosure line. The latest was given on 2026-12-29.")).toBeInTheDocument();
  });

  it("says what the count does not mean, and what the setting asks only while it is on", async () => {
    open(allGiven());

    const part = await section();
    expect(
      await part.findByText(
        "This counts what people of your firm recorded as given. It does not say that the customer was given it in time, or that the texts hold what the regulations ask for.",
      ),
    ).toBeInTheDocument();
    expect(part.getByText(settingSentence)).toBeInTheDocument();
  });

  it("leaves the sentence of the setting out while it is off", async () => {
    renderDisclosure(admin(), advicePath, disclosureWorld({ disclosures: allGiven() }));

    const part = await section();
    expect(await part.findByText(`${firstStage}: all given.`)).toBeInTheDocument();
    expect(part.queryByText(settingSentence)).not.toBeInTheDocument();
  });

  it.each([
    ["a TenantAdmin", admin(), true],
    ["an Adviser", adviser(), true],
    ["a ComplianceOfficer", officer(), false],
  ])("links to the page for %s, and offers a new line to a person who may write", async (_who, me, mayWrite) => {
    open(allGiven(), me);

    const part = await section();
    expect(await part.findByRole("link", { name: "Open the disclosure" })).toHaveAttribute("href", `${advicePath}/disclosure`);
    const record = part.queryByRole("link", { name: "Record a disclosure" });
    if (mayWrite) {
      expect(record).toHaveAttribute("href", `${advicePath}/disclosure/new`);
    } else {
      expect(record).not.toBeInTheDocument();
    }
  });

  it("says that the disclosure could not be read, and keeps the rest of the tab", async () => {
    renderDisclosure(admin(), advicePath, undefined, (request) => (request.url.endsWith("/disclosures") ? problem(500, {}) : undefined));

    expect(await (await section()).findByText("The disclosure of this customer could not be read.")).toBeInTheDocument();
    expect(await screen.findByText("Every part holds something.")).toBeInTheDocument();
  });
});
