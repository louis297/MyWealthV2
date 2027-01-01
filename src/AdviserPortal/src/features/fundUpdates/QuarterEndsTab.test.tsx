import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { requestsTo } from "@/test/fees";
import { currentRelease, quarterRow, renderUpdates, U, updatedFund } from "@/test/fundUpdates";
import { F, fundId, page, queriesTo, tableRows, unit } from "@/test/managedFunds";
import { formatInstant } from "@/shared/time/instant";

const held = { ...unit, heldDate: "2028-03-29", dealtThrough: "2028-03-28" };
const notDealt = quarterRow({ ready: false, notReady: "NotDealt" });
const heldSentence = "The unit price of 2028-03-29 is held, so the fund is not dealt after that day.";

describe("The tab Quarter ends (adviser-portal-fund-update UP9)", () => {
  it("lists each quarter end with what it waits for and its release, the latest first", async () => {
    const release = currentRelease();
    const { requests } = renderUpdates(U, {
      [U]: page([
        quarterRow({ quarterEnd: "2028-12-31", ready: false, notReady: "NoPrice" }),
        quarterRow({ quarterEnd: "2028-09-30", ready: false, notReady: "NotDealt" }),
        quarterRow({ quarterEnd: "2028-06-30", ready: false, notReady: "NotAttributed" }),
        quarterRow({ release }),
        quarterRow({ quarterEnd: "2027-12-31" }),
      ]),
    });

    const table = await screen.findByRole("table", { name: "Quarter ends" });
    expect(tableRows(table)).toEqual([
      ["Quarter end", "Figures", "Released"],
      ["2028-12-31", "Not readyThe fund has no unit price on or before this day.", "Not released"],
      ["2028-09-30", "Not readyThe dealing of the fund is not done through this day yet.", "Not released"],
      ["2028-06-30", "Not readyThe income of the fund is not attributed through this day yet.", "Not released"],
      ["2028-03-31", "Ready", `${formatInstant(release.releasedAt)} by Alex Admin`],
      ["2027-12-31", "Ready", "Not released"],
    ]);
    expect(within(table).getByRole("link", { name: "2028-03-31" })).toHaveAttribute("href", `${U}/2028-03-31`);
    expect(screen.getByText(
      "A quarter end is ready when the fund is dealt through it and, for a fund with tax settings, its income is attributed through it: on the second day after it at the earliest. The platform makes no document by itself.",
    )).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "As advisers and customers read them" })).toHaveAttribute("href", `/fund-updates/${fundId}`);
    expect(queriesTo(requests, U)).toEqual([{ page: "1", pageSize: "20" }]);
  });

  it("goes to the next page", async () => {
    const { requests } = renderUpdates(U, { [U]: page([quarterRow()], 21) });

    await screen.findByRole("table", { name: "Quarter ends" });
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(queriesTo(requests, U)).toEqual([{ page: "1", pageSize: "20" }, { page: "2", pageSize: "20" }]));
  });

  it("says which held price a quarter end waits for, with the link to it", async () => {
    renderUpdates(U, { [F]: updatedFund({ unit: held }), [U]: page([notDealt]) });

    expect(await screen.findByText(heldSentence)).toHaveClass("text-status-attention-foreground");
    expect(screen.getByRole("link", { name: "Open the price of 2028-03-29" })).toHaveAttribute("href", `${F}/unit-prices/2028-03-29`);
  });

  it.each([
    ["no quarter end that waits for the dealing", held, quarterRow()],
    ["no held price", unit, notDealt],
  ])("says nothing of a held price with %s", async (_case, ofFund, row) => {
    renderUpdates(U, { [F]: updatedFund({ unit: ofFund }), [U]: page([row]) });

    await screen.findByRole("table", { name: "Quarter ends" });
    expect(screen.queryByText(/is held/)).not.toBeInTheDocument();
  });

  it("says that no quarter has ended", async () => {
    renderUpdates(U, { [U]: page([]) });

    expect(await screen.findByText("No quarter of this fund has ended yet.")).toBeInTheDocument();
    expect(screen.queryByRole("table")).not.toBeInTheDocument();
  });

  it("says that a fund with no unit has no quarter end, and reads none", async () => {
    const { requests } = renderUpdates(U, { [F]: updatedFund({ unit: null }) });

    expect(await screen.findByText("This fund has no unit, so it has no quarter end.")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "As advisers and customers read them" })).not.toBeInTheDocument();
    expect(requestsTo(requests, "GET", U)).toEqual([]);
  });

  it("has no link to what others read for a Closed fund", async () => {
    renderUpdates(U, { [F]: updatedFund({ status: "Closed", isActive: false }), [U]: page([quarterRow()]) });

    await screen.findByRole("table", { name: "Quarter ends" });
    expect(screen.queryByRole("link", { name: "As advisers and customers read them" })).not.toBeInTheDocument();
  });
});
