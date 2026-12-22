import { screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { accountId, adviceWorld, recordId, renderAdvice } from "@/test/advice";

const path = `/accounts/${accountId}`;
const portfolioRead = `GET /accounts/${accountId}/portfolio`;
const advice = {
  portfolio: { name: "Growth 80/20" },
  adviceRecord: { id: recordId, title: "Investing your savings", givenOn: "2026-12-28" },
};

describe("the portfolio of an account (customer-portal-advice C124)", () => {
  it("names the portfolio and links the advice it follows", async () => {
    renderAdvice(path, adviceWorld({ portfolio: { accountId, portfolioId: "p", status: "Active", advice } }));

    const link = await screen.findByRole("link", { name: "Investing your savings" });
    expect(link).toHaveAttribute("href", `/advice/records/${recordId}`);
    expect(link.closest("p")).toHaveTextContent(
      "Portfolio: this account is invested by the portfolio Growth 80/20, as advised in Investing your savings (2026-12-28).",
    );
    expect(screen.queryByRole("link", { name: /Growth 80\/20/ })).toBeNull();
  });

  it.each([
    ["the portfolio follows no advice", { accountId, portfolioId: "p", status: "Active", advice: null }],
    ["the account follows no portfolio", null],
  ])("shows no line while %s", async (_case, portfolio) => {
    const { requests } = renderAdvice(path, adviceWorld({ portfolio }));

    await screen.findByRole("heading", { level: 1, name: "Savings" });
    await vi.waitFor(() => expect(requests).toContain(portfolioRead));
    await new Promise((resolve) => setTimeout(resolve, 20));
    expect(screen.queryByText(/portfolio/i)).toBeNull();
  });

  it("asks nothing for an account held elsewhere", async () => {
    const account = { ...adviceWorld().account, custodyMode: "External" };
    const { requests } = renderAdvice(path, adviceWorld({ account, portfolio: { advice } }));

    await screen.findByText("Held elsewhere");
    await vi.waitFor(() => expect(requests).toContain(`GET /accounts/${accountId}/cash-balance`));
    expect(requests).not.toContain(portfolioRead);
    expect(screen.queryByText(/portfolio/i)).toBeNull();
  });
});
