import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import {
  dealingFund,
  fundId,
  instruction,
  renderUnits,
  savedFiles,
  southFund,
  southFundId,
  southHolding,
  unitHolding,
  type UnitWorld,
} from "@/test/units";

// customer-portal-fund-tax "Fund updates" (C156, C157).

const title = "Fund updates";
const readOf = (id: string) => `GET /dealing-funds/${id}/fund-updates?pageSize=8`;
const released = { latestFundUpdate: "2027-12-31" };
const december = { quarterEnd: "2027-12-31", releasedAt: "2028-02-10T20:30:00Z" };
const september = { quarterEnd: "2027-09-30", releasedAt: "2027-11-08T01:15:00Z" };

/** An account with units of two funds: each has released fund updates, North the newest two. */
const two: Partial<UnitWorld> = {
  holdings: [southHolding, unitHolding],
  funds: [dealingFund(released), southFund(released)],
  fundUpdates: { [fundId]: [december, september], [southFundId]: [december] },
};

async function open(world: Partial<UnitWorld>) {
  const { sent, atRest } = renderUnits(world);
  await atRest();
  return { sent, reads: () => sent().filter((call) => call.includes("/fund-updates")) };
}

const headings = () => screen.getAllByRole("heading", { level: 2 }).map((heading) => heading.textContent);
const rows = () =>
  within(screen.getByRole("table", { name: title })).getAllByRole("row").map((row) => [...row.children].map((cell) => cell.textContent));
const section = () => screen.getByRole("heading", { level: 2, name: title }).closest("section")!;

describe("the fund updates of the funds an account holds (C156)", () => {
  it("lists each release, the funds in the order of the holdings and the latest quarter first, with the day it was released", async () => {
    const { reads } = await open(two);

    expect(rows()).toEqual([
      ["Fund", "Quarter to", "Released", ""],
      ["South Growth Fund (SGF.X)", "2027-12-31", "2028-02-11", "Download"],
      ["North Balanced Fund (NBF)", "2027-12-31", "2028-02-11", "Download"],
      ["North Balanced Fund (NBF)", "2027-09-30", "2027-11-08", "Download"],
    ]);
    expect(section()).toHaveTextContent(
      "Your adviser's firm releases a fund update for a quarter of a fund. It is a document about the fund, not about this account.",
    );
    expect(section()).not.toHaveTextContent("The latest 8 are shown.");
    expect(reads().sort()).toEqual([readOf(fundId), readOf(southFundId)].sort());
  });

  it("stands under the applications and redemptions", async () => {
    await open({ ...two, instructions: [instruction()] });
    const withInstructions = headings();
    expect(withInstructions[withInstructions.indexOf(title) - 1]).toBe("Applications and redemptions");
  });

  it("stands under the holdings when the account has no instruction", async () => {
    await open(two);
    expect(headings()[headings().indexOf(title) - 1]).toBe("Holdings");
  });

  it("asks only for a fund that the account holds and that has a release", async () => {
    const { reads } = await open({ ...two, holdings: [unitHolding] });
    expect(reads()).toEqual([readOf(fundId)]);
    expect(section()).not.toHaveTextContent("South Growth Fund");
  });

  it("says that the latest 8 are shown when a fund has more", async () => {
    await open({
      ...two,
      fundUpdates: { ...two.fundUpdates, [fundId]: () => Response.json({ items: [december], page: 1, pageSize: 8, totalCount: 9 }) },
    });
    expect(within(section()).getByText("The latest 8 are shown.")).toBeInTheDocument();
  });

  it("is not there and asks for nothing when no fund has a release", async () => {
    const { reads } = await open({ ...two, funds: [dealingFund(), southFund()] });
    expect(headings()).not.toContain(title);
    expect(reads()).toEqual([]);
  });

  it.each([
    ["is empty", []],
    ["is refused", () => new Response("", { status: 403 })],
    ["is not found", () => new Response("", { status: 404 })],
    ["fails", () => new Response("", { status: 500 })],
    ["does not arrive", () => Response.error()],
  ])("is not there when the read %s, and a read takes nothing from that of another fund", async (_case, answer) => {
    const { reads } = await open({ ...two, holdings: [unitHolding], fundUpdates: { [fundId]: answer } });
    expect(reads()).toEqual([readOf(fundId)]);
    expect(headings()).not.toContain(title);
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("shows the fund whose read arrived when that of the other failed", async () => {
    await open({ ...two, fundUpdates: { ...two.fundUpdates, [southFundId]: () => new Response("", { status: 500 }) } });
    expect(rows().slice(1).map(([fund]) => fund)).toEqual(["North Balanced Fund (NBF)", "North Balanced Fund (NBF)"]);
  });
});

describe("the download of a fund update (C157)", () => {
  const download = (index: number) => within(section()).getAllByRole("button", { name: "Download" })[index];

  it("saves the file of the quarter under the name of the server, with no dot of the symbol", async () => {
    const saved = savedFiles();
    const { sent } = await open(two);

    fireEvent.click(download(0));
    await waitFor(() => expect(saved).toEqual(["fund-update-SGFX-2027-12-31.pdf"]));
    fireEvent.click(download(1));
    await waitFor(() => expect(saved).toEqual(["fund-update-SGFX-2027-12-31.pdf", "fund-update-NBF-2027-12-31.pdf"]));
    expect(sent().filter((call) => call.endsWith("/download"))).toEqual([
      `GET /dealing-funds/${southFundId}/fund-updates/2027-12-31/download`,
      `GET /dealing-funds/${fundId}/fund-updates/2027-12-31/download`,
    ]);
  });

  it("says beside the link that a release that was withdrawn is not available", async () => {
    const saved = savedFiles();
    await open(two);

    // No file answers for September, as when the release was withdrawn after the list was read.
    fireEvent.click(download(2));
    const words = await screen.findByText("Download not available.");
    expect(words.closest("tr")).toBe(download(2).closest("tr"));
    expect(saved).toEqual([]);
  });
});
