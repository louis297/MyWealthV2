import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { adviser, feeUser } from "@/test/fees";
import { pdf, renderUpdates, savedFiles, U, updatedFund } from "@/test/fundUpdates";
import { F, fundId, fundName, page, pathOf, queriesTo, tableRows, unit } from "@/test/managedFunds";
import { dealingFund, otherFund } from "@/test/unitDealing";

const path = "/fund-updates";
const list = "/managed-funds";
const mix = [{ category: "ListedProperty", percent: 100, min: null, max: null }];

describe("The page Fund updates of a TenantAdmin and a ComplianceOfficer (adviser-portal-fund-update UP4)", () => {
  it.each([["a TenantAdmin", feeUser()], ["a ComplianceOfficer", officer()]])("shows %s each fund with its latest fund update, from the one list call, and no action", async (_who, me) => {
    const { requests } = renderUpdates(path, {
      [list]: page([
        updatedFund({ latestFundUpdate: "2028-03-31", targetInvestmentMix: mix }),
        updatedFund({ id: "f2", name: "Example Growth Fund", unit: { ...unit, symbol: "EXGF", dealtThrough: null } }),
        updatedFund({ id: "f3", name: "Example Income Fund", unit: null, status: "Closed", isActive: false }),
      ]),
    }, me);

    const table = await screen.findByRole("table", { name: "Funds" });
    expect(tableRows(table)).toEqual([
      ["Fund", "Unit", "Status", "Latest released fund update", "Target mix", "Dealt through"],
      [fundName, "EXBF", "Open", "2028-03-31", "Stated", "2028-03-31"],
      ["Example Growth Fund", "EXGF", "Open", "None released", "Not stated", "Not dealt yet"],
      ["Example Income Fund", "No unit", "Closed", "None released", "Not stated", ""],
    ]);
    expect(within(table).getByRole("link", { name: fundName })).toHaveAttribute("href", U);
    expect(screen.getByRole("heading", { level: 1, name: "Fund updates" })).toBeInTheDocument();
    expect(screen.getAllByText("Every date on this page is a UTC date.")).toHaveLength(1);
    expect(screen.getAllByRole("button").map((button) => button.textContent)).toEqual(["Previous", "Next"]);
    expect(requests.map(pathOf)).toEqual([list]);
  });

  it("asks for the Open funds, and for every fund when the box is ticked, from the first page", async () => {
    const { requests } = renderUpdates(path, { [list]: page([updatedFund()], 25) });

    await screen.findByRole("table", { name: "Funds" });
    const box = screen.getByRole("checkbox", { name: "Show closed funds" });
    expect(box).not.toBeChecked();
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(queriesTo(requests, list)).toHaveLength(2));
    fireEvent.click(box);
    await waitFor(() => expect(queriesTo(requests, list)).toEqual([
      { enabledOnly: "true", page: "1", pageSize: "20" },
      { enabledOnly: "true", page: "2", pageSize: "20" },
      { page: "1", pageSize: "20" },
    ]));
  });

  it("says that the firm has no managed fund", async () => {
    renderUpdates(path, { [list]: page([]) });

    expect(await screen.findByText("Your firm has no managed fund.")).toBeInTheDocument();
    expect(screen.queryByRole("table")).not.toBeInTheDocument();
  });

  it("says that the funds could not be read", async () => {
    renderUpdates(path, { [list]: () => new Response("", { status: 500 }) });

    expect(await screen.findByText("The funds could not be read.")).toBeInTheDocument();
  });
});

describe("The page Fund updates of an Adviser (adviser-portal-fund-update UP5, UP7)", () => {
  afterEach(() => vi.restoreAllMocks());

  const funds = "/dealing-funds";
  const download = `${funds}/${fundId}/fund-updates/2028-03-31/download`;
  const world = { [funds]: page([dealingFund({ latestFundUpdate: "2028-03-31" }), otherFund()]) };

  it("lists the funds that take instructions with the latest fund update, and reads no fund under /managed-funds", async () => {
    const { requests } = renderUpdates(path, world, adviser());

    const table = await screen.findByRole("table", { name: "Funds" });
    expect(tableRows(table)).toEqual([
      ["Fund", "Latest fund update"],
      [`${fundName} (EXBF)`, "2028-03-31Download"],
      ["Example Growth Fund (EXGF)", "None released"],
    ]);
    expect(within(table).getByRole("link", { name: `${fundName} (EXBF)` })).toHaveAttribute("href", `/fund-updates/${fundId}`);
    expect(screen.getByText(
      "The fund updates that your firm released for its managed funds. A fund update is about a fund, not about a customer.",
    )).toBeInTheDocument();
    expect(screen.queryByRole("checkbox")).not.toBeInTheDocument();
    expect(queriesTo(requests, funds)).toEqual([{ pageSize: "100" }]);
    expect(requests.map(pathOf).filter((call) => call.startsWith(F) || call.startsWith(list) || call.startsWith("/reports"))).toEqual([]);
  });

  it("downloads the latest fund update under /dealing-funds, and names the file by the symbol and the quarter end", async () => {
    const saved = savedFiles();
    const { requests } = renderUpdates(path, { ...world, [download]: pdf }, adviser());

    fireEvent.click(await screen.findByRole("button", { name: "Download" }));
    await waitFor(() => expect(saved).toEqual(["fund-update-EXBF-2028-03-31.pdf"]));
    expect(requests.map(pathOf)).toContain(download);
    expect(screen.queryByText("Download not available.")).not.toBeInTheDocument();
  });

  it("says that a download is not available, and reads the funds again", async () => {
    const saved = savedFiles();
    const { requests } = renderUpdates(path, world, adviser());

    fireEvent.click(await screen.findByRole("button", { name: "Download" }));
    expect(await screen.findByText("Download not available.")).toBeInTheDocument();
    await waitFor(() => expect(queriesTo(requests, funds)).toHaveLength(2));
    expect(saved).toEqual([]);
  });

  it("says that no fund of the firm takes instructions", async () => {
    renderUpdates(path, { [funds]: page([]) }, adviser());

    expect(await screen.findByText("Your firm has no managed fund that takes instructions.")).toBeInTheDocument();
  });
});
