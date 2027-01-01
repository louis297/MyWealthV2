import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser } from "@/test/fees";
import { quarterFigures, quarterNotReady, releaseOf, renderQuarter, renderUpdates, sectionOf, U } from "@/test/fundUpdates";

const figures = ["The fund", "Returns", "Since the fund started", "Each year to 31 March", "Fund charges"];
const notOne = "This day is no quarter end of the fund, or it has not come.";

describe("The page of a quarter end (adviser-portal-fund-update UP10)", () => {
  it.each([["a TenantAdmin", feeUser()], ["a ComplianceOfficer", officer()]])("shows %s the figures of a quarter end that is ready", async (_who, me) => {
    renderQuarter(quarterFigures(), {}, me);

    const head = await sectionOf("Quarter to 2028-03-31");
    expect(within(head).getByText("Ready")).toBeInTheDocument();
    expect(within(head).queryByText("Released")).not.toBeInTheDocument();
    for (const name of figures) {
      expect(screen.getByRole("heading", { name })).toBeInTheDocument();
    }
    expect(screen.getByText("Worked out now, from what the platform stored. A document prints these figures as they are when it is made.")).toBeInTheDocument();
  });

  it.each([
    ["NoPrice", "The fund has no unit price on or before this day."],
    ["NotDealt", "The dealing of the fund is not done through this day yet."],
    ["NotAttributed", "The income of the fund is not attributed through this day yet."],
  ])("says what a quarter end waits for, with no figure: %s", async (notReady, words) => {
    renderQuarter(quarterNotReady(notReady));

    const head = await sectionOf("Quarter to 2028-03-31");
    expect(within(head).getByText("Not ready")).toBeInTheDocument();
    expect(within(head).getByText(words)).toBeInTheDocument();
    expect(within(head).getByText("The figures can be read and the document made once it is ready.")).toBeInTheDocument();
    for (const name of figures) {
      expect(screen.queryByRole("heading", { name })).not.toBeInTheDocument();
    }
    expect(screen.queryByText(/^Worked out now/)).not.toBeInTheDocument();
    expect(screen.queryByText(/A document made now prints/)).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Make the Fund Update" })).not.toBeInTheDocument();
  });

  it.each([
    ["current", releaseOf(), true],
    ["withdrawn", releaseOf({ current: false, withdrawn: { reason: "An error.", by: { id: "u-1", name: "Alex Admin" }, at: "2028-04-05T01:00:00Z" } }), false],
  ])("says that a quarter end is released only while a release is current: %s", async (_case, release, released) => {
    renderQuarter(quarterFigures({ releases: [release] }));

    const head = await sectionOf("Quarter to 2028-03-31");
    expect(within(head).queryAllByText("Released")).toHaveLength(released ? 1 : 0);
  });

  it.each([["a day that is none", "2028-03-30", 404], ["a path that is no date", "march", 400]])("says so for %s, with the link to the tab", async (_case, day, status) => {
    renderUpdates(`${U}/${day}`, { [`${U}/${day}`]: () => new Response("", { status }) });

    expect(await screen.findByText(notOne)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "All quarter ends" })).toHaveAttribute("href", U);
    expect(screen.queryByRole("heading", { name: /^Quarter to/ })).not.toBeInTheDocument();
  });

  it("does not say so when the read fails for another reason", async () => {
    renderQuarter(() => new Response("", { status: 503 }));

    expect(await screen.findByText("The quarter end could not be read.")).toBeInTheDocument();
    expect(screen.queryByText(notOne)).not.toBeInTheDocument();
  });
});

describe("What the document would lack (adviser-portal-fund-update UP11)", () => {
  it("lists each in words, with the link to where it is written", async () => {
    renderQuarter(quarterFigures({ missing: ["SchemeName", "Description", "RiskProfileUrl", "OfferRegisterUrl", "KeyPersonnel", "TargetMix"] }));

    const lack = await sectionOf("What the document would lack");
    expect(within(lack).getByText('A document made now prints "Not stated" for:')).toBeInTheDocument();
    expect(within(lack).getAllByRole("listitem").map((item) => [item.textContent, within(item).getByRole("link").getAttribute("href")])).toEqual([
      ["The name of the scheme", `${U}/texts`],
      ["The description of the fund", `${U}/texts`],
      ["The address where a person works out a risk profile", `${U}/texts`],
      ["The address of the offer register", `${U}/texts`],
      ["Key personnel: nobody was in a position on 2028-03-31", `${U}/texts`],
      ["The target investment mix of 2028-03-31", `${U}/target-mix`],
    ]);
    expect(within(lack).getByText("Nothing stops the document or its release.")).toBeInTheDocument();
  });

  it("is left out when nothing is missing", async () => {
    renderQuarter();

    await sectionOf("The fund");
    expect(screen.queryByRole("heading", { name: "What the document would lack" })).not.toBeInTheDocument();
  });
});
