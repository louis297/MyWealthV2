import { screen, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import type { AccountActivity } from "@/features/monitoring/monitoringApi";
import type { CurrentUser } from "@/features/session/sessionSlice";
import { admin, adviserMe, customerId, renderDueDiligence, world } from "@/test/dueDiligence";
import { json, stubBrowser } from "@/test/fees";
import { accountActivity } from "@/test/monitoring";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

// adviser-portal-account-monitoring "The account activity" (AM9).

const tabPath = `/customers/${customerId}/due-diligence`;

function renderTab(me: CurrentUser, activity: AccountActivity) {
  stubBrowser(tabPath);
  return renderDueDiligence(me, tabPath, world(), (request) =>
    request.method === "GET" && new URL(request.url).pathname === `/api/users/customers/${customerId}/account-activity`
      ? json(activity)
      : undefined,
  );
}

async function activitySection() {
  await screen.findByRole("heading", { name: "Account activity" });
  const section = screen.getByRole("heading", { name: "Account activity" }).closest("section") as HTMLElement;
  await within(section).findByText("From 2026-03-06 to 2027-03-05, on Custodial accounts");
  return section;
}

describe("the account activity on the tab Due diligence (adviser-portal-account-monitoring AM9)", () => {
  it("follows Relationship, with the deposits beside the expectation, the payouts, the transfers, the payers and the alerts", async () => {
    const { requests } = renderTab(admin(), accountActivity());
    const section = await activitySection();

    const headings = screen.getAllByRole("heading", { level: 2 }).map((heading) => heading.textContent);
    // After Relationship, behind the block Level of due diligence that ED7 puts next to it.
    expect(headings.indexOf("Account activity")).toBe(headings.indexOf("Level of due diligence") + 1);
    expect(headings.indexOf("Level of due diligence")).toBe(headings.indexOf("Relationship") + 1);
    expect(within(section).getByText("Expected deposits").parentElement).toHaveTextContent("60,000.00 NZD (submission 1)");
    const deposits = within(section).getAllByText("Deposits")[0].parentElement as HTMLElement;
    expect(deposits).toHaveTextContent("3 deposits");
    expect(deposits).toHaveTextContent("175,000.00 NZD");
    expect(deposits).toHaveTextContent("175,000.00 NZD in the currency of the expectation");
    expect(within(section).getByText("Payouts").parentElement).toHaveTextContent("0 payouts");
    expect(within(section).getByText("Transfers of securities").parentElement).toHaveTextContent(
      "0 in, 0 out, 0 that change the beneficial owner",
    );
    const payers = within(section).getByRole("table");
    expect(within(payers).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual(["Payer name", "Account", "Deposits", "Last on"]);
    expect(within(payers).getAllByRole("row")[1]).toHaveTextContent("LEE J M****778822027-03-02");
    expect(within(section).getByText("The platform checked the accounts through 2027-03-05 16:15.")).toBeInTheDocument();
    expect(within(section).getByRole("link", { name: "0 open, 4 closed" })).toHaveAttribute("href", `/monitoring-alerts?customerId=${customerId}`);
    expect(requests.some((request) => new URL(request.url).pathname === `/api/users/customers/${customerId}/account-activity`)).toBe(true);
  });

  it("draws no row of alerts for an Adviser, whose read has none", async () => {
    const { alerts: _alerts, ...forAdviser } = accountActivity();
    renderTab(adviserMe(), forAdviser);
    const section = await activitySection();

    expect(within(section).queryByText("Alerts")).not.toBeInTheDocument();
    expect(section).not.toHaveTextContent(/alert/i);
  });

  it("compares nothing by a colour, a mark or a percent", async () => {
    renderTab(admin(), accountActivity());
    const section = await activitySection();

    expect(section.querySelector("[data-tone]")).toBeNull();
    expect(section).not.toHaveTextContent("%");
    expect(section.querySelector(".text-status-attention-foreground, .text-destructive")).toBeNull();
  });

  it("says when there is no expectation, an amount had no rate, and no payer", async () => {
    renderTab(
      admin(),
      accountActivity({
        expectedDeposits: null,
        submission: null,
        deposits: { count: 0, byCurrency: [], folded: { currency: "NZD", amount: 0, complete: false } },
        payers: [],
      }),
    );
    const section = await activitySection();

    expect(within(section).getByText("No expectation on an approved record.")).toBeInTheDocument();
    expect(within(section).getByText("An amount had no exchange rate and is left out.")).toBeInTheDocument();
    expect(within(section).getByText("No payer.")).toBeInTheDocument();
  });
});
