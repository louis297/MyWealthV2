import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { adviser, feeUser } from "@/test/fees";
import { pdf, renderUpdates, savedFiles, U } from "@/test/fundUpdates";
import { F, fundId, fundName, page, pathOf, queriesTo, tableRows } from "@/test/managedFunds";
import { dealingFund, otherFund } from "@/test/unitDealing";
import { formatInstant } from "@/shared/time/instant";

const path = `/fund-updates/${fundId}`;
const funds = "/dealing-funds";
const list = `${funds}/${fundId}/fund-updates`;
const latest = { quarterEnd: "2028-03-31", releasedAt: "2028-04-03T02:40:00Z" };
const before = { quarterEnd: "2027-12-31", releasedAt: "2028-01-04T21:05:00Z" };
const world = { [funds]: page([otherFund(), dealingFund({ latestFundUpdate: "2028-03-31" })]), [list]: page([latest, before]) };
const title = (name: string) => screen.findByRole("heading", { level: 1, name });

describe("The released fund updates of a fund (adviser-portal-fund-update UP6, UP7)", () => {
  afterEach(() => vi.restoreAllMocks());

  it.each([
    ["a TenantAdmin", feeUser(), true],
    ["an Adviser", adviser(), false],
    ["a ComplianceOfficer", officer(), true],
  ])("shows %s each with its day of release and a download, the latest first, and no figure and no person", async (_who, me, mayOpenTheFund) => {
    const { requests } = renderUpdates(path, world, me);

    expect(await title(`Fund updates of ${fundName} (EXBF)`)).toBeInTheDocument();
    const table = await screen.findByRole("table", { name: "Released fund updates" });
    expect(tableRows(table)).toEqual([
      ["Quarter end", "Released", ""],
      ["2028-03-31", formatInstant(latest.releasedAt), "Download"],
      ["2027-12-31", formatInstant(before.releasedAt), "Download"],
    ]);
    expect(screen.getByText(
      "Your firm released these documents. Every adviser and every customer of your firm who is signed in reads the same ones.",
    )).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "All funds" })).toHaveAttribute("href", "/fund-updates");
    const figures = screen.queryByRole("link", { name: "Quarter ends and figures" });
    expect(figures?.getAttribute("href") ?? null).toBe(mayOpenTheFund ? U : null);
    expect(queriesTo(requests, list)).toEqual([{ page: "1", pageSize: "20" }]);
    expect(requests.map(pathOf).filter((call) => call.startsWith(F) || call.startsWith("/reports"))).toEqual([]);
  });

  it("downloads the one of its row", async () => {
    const saved = savedFiles();
    const { requests } = renderUpdates(path, { ...world, [`${list}/2027-12-31/download`]: pdf }, adviser());

    await title(`Fund updates of ${fundName} (EXBF)`);
    const row = (await screen.findByText("2027-12-31")).closest("tr") as HTMLElement;
    fireEvent.click(within(row).getByRole("button", { name: "Download" }));
    await waitFor(() => expect(saved).toEqual(["fund-update-EXBF-2027-12-31.pdf"]));
    expect(requests.map(pathOf).filter((call) => call.endsWith("/download"))).toEqual([`${list}/2027-12-31/download`]);
  });

  it("says that one is not available, and reads the list again", async () => {
    let reads = 0;
    renderUpdates(path, { ...world, [list]: () => page(++reads === 1 ? [latest, before] : [before]) }, adviser());

    const row = (await screen.findByText("2028-03-31")).closest("tr") as HTMLElement;
    fireEvent.click(within(row).getByRole("button", { name: "Download" }));
    await waitFor(() => expect(screen.queryByText("2028-03-31")).not.toBeInTheDocument());
    expect(screen.getByText("Download not available.")).toBeInTheDocument();
  });

  it("names no fund that the read of the funds leaves out, as a Closed one, and saves its file with no symbol", async () => {
    const saved = savedFiles();
    renderUpdates(path, { ...world, [funds]: page([otherFund()]), [list]: page([latest]), [`${list}/2028-03-31/download`]: pdf }, adviser());

    fireEvent.click(await screen.findByRole("button", { name: "Download" }));
    await waitFor(() => expect(saved).toEqual(["fund-update-2028-03-31.pdf"]));
    expect(screen.getByRole("heading", { level: 1 })).toHaveTextContent(/^Fund updates$/);
  });

  it("goes to the next page of the list", async () => {
    const { requests } = renderUpdates(path, { ...world, [list]: page([latest], 21) });

    await screen.findByText("2028-03-31");
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(queriesTo(requests, list)).toEqual([{ page: "1", pageSize: "20" }, { page: "2", pageSize: "20" }]));
  });

  it("says that none is released", async () => {
    renderUpdates(path, { ...world, [list]: page([]) }, adviser());

    expect(await screen.findByText("No fund update of this fund is released.")).toBeInTheDocument();
    expect(screen.queryByRole("table")).not.toBeInTheDocument();
  });

  it("says that a fund is not found", async () => {
    renderUpdates(path, { [funds]: page([]) }, adviser());

    expect(await screen.findByText("Not found")).toBeInTheDocument();
    expect(screen.queryByRole("heading", { level: 1 })).not.toBeInTheDocument();
  });
});
