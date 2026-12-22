import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { adviceWorld, assessmentId, factFind, recordId, renderAdvice } from "@/test/advice";

describe("the page of a version of the fact find (customer-portal-advice C119, C120)", () => {
  it("shows what the customer had told the firm, and no other block", async () => {
    const versions = { "2": factFind({ version: 2, needs: null }) };
    const { requests } = renderAdvice("/advice/fact-find/2", adviceWorld({ versions }));

    const heading = await screen.findByRole("heading", { level: 1, name: "What you had told us when the advice was given" });
    const main = heading.closest("main") as HTMLElement;
    expect(within(main).getAllByRole("heading").map((item) => item.textContent)).toEqual([
      "What you had told us when the advice was given",
      "Your money",
      "What you need",
      "What you have invested in before",
      "Your goals",
    ]);
    expect(within(main).getByText("Not recorded yet.")).toBeInTheDocument();
    expect(within(main).getByRole("table", { name: "Your money" })).toBeInTheDocument();
    expect(main).not.toHaveTextContent(/Last changed|kept/i);
    expect(requests).toEqual(["GET /users/me", "GET /users/me/fact-find/versions/2"]);
  });

  it.each([`/advice/risk-profile/${assessmentId}`, `/advice/records/${recordId}`, "/advice/fact-find/7"])(
    "says Not found on %s when the server answers 404 (C120)",
    async (path) => {
      const { router } = renderAdvice(path, adviceWorld({ assessments: [], records: [] }));

      expect(await screen.findByText("Not found")).toBeInTheDocument();
      expect(router.state.location.pathname).toBe(path);
    },
  );
});
