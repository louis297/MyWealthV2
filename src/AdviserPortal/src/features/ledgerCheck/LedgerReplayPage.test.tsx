import { screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { LedgerReplayPage } from "@/features/ledgerCheck/LedgerReplayPage";
import { bbb, e2, replayItem } from "@/features/ledgerCheck/ledgerFixtures";
import type { LedgerReplayItem } from "@/features/ledgerCheck/ledgerApi";
import { feeUser, json, problem, renderFees, requestsTo, stubBrowser, type Handler } from "@/test/fees";
import { numericColumns, numericOnly } from "@/test/numeric";

const id = "r1111111-1111-1111-1111-111111111111";

function server(answer: LedgerReplayItem | Response): Handler {
  return (request) =>
    request.method === "GET" && new URL(request.url).pathname === `/api/ledger-replays/${id}`
      ? answer instanceof Response
        ? answer
        : json(answer)
      : undefined;
}

function renderPage(handler: Handler) {
  return renderFees(feeUser(), [{ path: "/ledger-replays/:id", element: <LedgerReplayPage /> }], `/ledger-replays/${id}`, handler);
}

describe("LedgerReplayPage", () => {
  beforeEach(() => {
    stubBrowser(`/ledger-replays/${id}`);
  });

  it("shows the record and its restated legs in the order of the answer (LC15)", async () => {
    const { requests } = renderPage(server(replayItem()));

    expect(await screen.findByText("1,581.25 USD before, 1,495.00 USD after")).toBeInTheDocument();
    expect(requestsTo(requests, "GET", `/ledger-replays/${id}`)).toHaveLength(1);
    expect(screen.getByRole("heading", { name: "Ledger replay record" })).toBeInTheDocument();
    expect(screen.getByText("2026-11-29 15:15")).toBeInTheDocument();
    expect(screen.getByText("Ledger repair")).toBeInTheDocument();
    expect(screen.getByText("The platform team")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "E2" })).toHaveAttribute("href", `/accounts/${e2.id}`);
    expect(screen.getByText("BBB Bravo Corp")).toBeInTheDocument();
    expect(screen.getByText("230 / 1,581.25 USD")).toBeInTheDocument();
    const legs = screen.getByRole("table", { name: "Restated legs" });
    expect(within(legs).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Booked",
      "Type",
      "Transaction",
      "Quantity",
      "Cost before",
      "Cost after",
    ]);
    const rows = within(legs).getAllByRole("row").slice(1);
    expect(within(rows[0]).getAllByRole("cell").map((cell) => cell.textContent)).toEqual([
      "2026-03-10 14:00",
      "Sell",
      "Open",
      "-40",
      "-400.00 USD",
      "-520.00 USD",
    ]);
    expect(within(rows[1]).getByRole("link", { name: "Open" })).toHaveAttribute(
      "href",
      "/transactions/t2000007-0000-0000-0000-000000000007",
    );
    expect(screen.getByRole("link", { name: "All records of this holding" })).toHaveAttribute(
      "href",
      `/ledger-replays?accountId=${e2.id}&instrumentId=${bbb.id}`,
    );
    expect(screen.getByRole("link", { name: "Ledger replay records" })).toHaveAttribute("href", "/ledger-replays");
    expect(screen.queryByRole("link", { name: "Open the transaction" })).not.toBeInTheDocument();
  });

  it("has numeric cells in the quantity and the costs of the restated legs (adviser-portal-page-pass PP4)", async () => {
    renderPage(server(replayItem()));

    const legs = await screen.findByRole("table", { name: "Restated legs" });
    expect(numericColumns(legs)).toEqual(numericOnly(["Quantity", "Cost before", "Cost after"]));
  });

  it("links an entry to the Transaction that caused it and names the person (LC15)", async () => {
    renderPage(
      server(
        replayItem({
          cause: "Entry",
          causeTransactionId: "t5000005-0000-0000-0000-000000000005",
          ranBy: { id: "p1", name: "Pat Admin" },
        }),
      ),
    );

    expect(await screen.findByRole("link", { name: "Open the transaction" })).toHaveAttribute(
      "href",
      "/transactions/t5000005-0000-0000-0000-000000000005",
    );
    expect(screen.getByText("Entry")).toBeInTheDocument();
    expect(screen.getByText("Pat Admin")).toBeInTheDocument();
  });

  it("says that no leg was restated, and that there was no row before (LC15)", async () => {
    renderPage(server(replayItem({ legs: [], restatedLegs: 0, projectionBefore: null })));

    expect(await screen.findByText("No leg was restated. The Holdings row was written again from the legs.")).toBeInTheDocument();
    expect(screen.getByText("No row")).toBeInTheDocument();
    expect(screen.queryByRole("table", { name: "Restated legs" })).not.toBeInTheDocument();
  });

  it("shows the sentence of a 404 (LC15)", async () => {
    renderPage(server(problem(404, {})));

    expect(await screen.findByText("This record was not found.")).toBeInTheDocument();
  });
});
