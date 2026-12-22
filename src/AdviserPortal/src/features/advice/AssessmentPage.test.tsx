import { screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import {
  admin,
  adviceWorld,
  advicePath,
  assessment,
  assessmentId,
  renderAdvice,
} from "@/test/advice";
import { stubBrowser } from "@/test/fees";
import { formatInstant } from "@/shared/time/instant";

const pagePath = `${advicePath}/risk-profile/assessments/${assessmentId}`;
const withdrawal = { by: { id: "aaaaaaaa-0000-4000-8000-000000000002", name: "Blair Adviser" }, at: "2026-12-24T01:00:00Z", note: "Recorded for the wrong customer." };

describe("the page of one assessment (adviser-portal-advice AV14)", () => {
  beforeEach(() => stubBrowser(pagePath));

  it("shows the day, the state, the sentences of the profile, the answers with what each counts for, the note and who recorded it", async () => {
    renderAdvice(admin(), pagePath);

    expect(await screen.findByRole("heading", { name: "Assessment of 2026-12-23" })).toBeInTheDocument();
    expect(screen.getByText("Current")).not.toHaveAttribute("data-tone");
    expect(screen.getByText("Risk profile: Balanced")).toBeInTheDocument();
    expect(screen.getByText("The answers add up to 21, which your firm's table reads as Growth.")).toBeInTheDocument();
    expect(screen.getByText("Above the ceiling that the answers set")).toBeInTheDocument();
    expect(within(screen.getByRole("table")).getAllByRole("row").map((row) => [...row.querySelectorAll("th,td")].map((cell) => cell.textContent))).toEqual([
      ["Question", "Answer", "What the question does", "What the answer counts for"],
      ["1. What matters most to you for this money?", "Growth, even with large ups and downs in some years", "Counts towards the score", "Score 3"],
      ["8. When do you expect to start spending most of this money?", "In 3 to 5 years", "Can lower the profile", "Ceiling of Conservative"],
    ]);
    expect(screen.getByText(/^Kiri will spend this money/)).toBeInTheDocument();
    expect(screen.getByText("Kiri answered by phone.")).toBeInTheDocument();
    expect(screen.getByText(`Recorded ${formatInstant("2026-12-23T03:40:00Z")} by Blair Adviser`)).toBeInTheDocument();
    expect(within(screen.getByRole("navigation", { name: "Customer pages" })).getByRole("link", { name: "Advice" })).toHaveAttribute("aria-current", "page");
  });

  it("shows a withdrawal with who, when and why, and offers none", async () => {
    renderAdvice(admin(), pagePath, adviceWorld({ assessments: [assessment({ current: false, withdrawn: withdrawal })] }));

    expect(
      await screen.findByText(`Withdrawn ${formatInstant("2026-12-24T01:00:00Z")} by Blair Adviser: Recorded for the wrong customer.`),
    ).toBeInTheDocument();
    expect(screen.getByText("Withdrawn")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Withdraw" })).not.toBeInTheDocument();
  });

  it("says Not found for an assessment that is not of the Customer", async () => {
    renderAdvice(admin(), pagePath, adviceWorld({ assessments: [] }));

    expect(await screen.findByText("Not found")).toBeInTheDocument();
  });
});
