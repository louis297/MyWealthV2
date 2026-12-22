import { screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { admin, advicePath, adviser, officer } from "@/test/advice";
import {
  accepted,
  givenId,
  givenRecord,
  openId,
  openRecord,
  recommendation,
  recordRoute,
  recordWorld,
  renderRecords,
  reviewId,
  secondRecommendationId,
  withdrawnRecord,
} from "@/test/adviceRecords";
import { stubBrowser } from "@/test/fees";

async function section() {
  return (await screen.findByRole("heading", { name: "Advice records" })).closest("section")!;
}

function rows(table: HTMLElement) {
  return within(table)
    .getAllByRole("row")
    .map((row) => [...row.querySelectorAll("th,td")].map((cell) => cell.textContent));
}

describe("the section Advice records (adviser-portal-advice-records AR1)", () => {
  beforeEach(() => stubBrowser(advicePath));

  it("lists the records in the order of the read, each a link to its page, under the risk profile", async () => {
    const replaced = givenRecord({ replacedBy: { id: reviewId, title: "After the review", givenOn: "2027-11-04" }, decision: accepted });
    const open = openRecord({
      recommendations: [
        recommendation({ profileMatch: "NotNamed" }),
        recommendation({ id: secondRecommendationId, profileMatch: "Named" }),
      ],
    });
    renderRecords(admin(), advicePath, recordWorld([open, replaced, withdrawnRecord()]));

    const table = await within(await section()).findByRole("table", { name: "Advice records" });
    expect(rows(table)).toEqual([
      ["Title", "Status", "Given on", "By", "Recommendations", "Decision"],
      ["A first plan", "In preparation", "—", "—", "2 (Departure, Stated)", "—"],
      ["Investing your savings for retirement", "Given, replaced by later advice", "2026-12-29", "Alex Adviser", "1 (Stated)", "Accepted"],
      ["Given in error", "Withdrawn", "2026-12-29", "Alex Adviser", "1 (Stated)", "—"],
    ]);
    expect(within(table).getByRole("link", { name: "A first plan" })).toHaveAttribute("href", recordRoute(openId));
    expect(within(table).getByRole("link", { name: "Investing your savings for retirement" })).toHaveAttribute("href", recordRoute(givenId));
    const headings = screen.getAllByRole("heading", { level: 2 }).map((heading) => heading.textContent);
    expect(headings.filter((name) => ["Fact find", "Risk profile", "Advice records"].includes(name ?? ""))).toEqual([
      "Fact find",
      "Risk profile",
      "Advice records",
    ]);
    // No status, match or decision has a tone.
    expect(table.querySelector("[data-tone]")).toBeNull();
  });

  it("says that there is none, and offers a new one to a person who may write", async () => {
    renderRecords(adviser(), advicePath, recordWorld([]));

    expect(await within(await section()).findByText("No advice record yet.")).toBeInTheDocument();
    expect(await screen.findByRole("link", { name: "New advice record" })).toHaveAttribute("href", `${advicePath}/records/new`);
  });

  it("offers a ComplianceOfficer none (AR22)", async () => {
    renderRecords(officer(), advicePath);

    expect(await within(await section()).findByRole("table", { name: "Advice records" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "New advice record" })).not.toBeInTheDocument();
  });
});
