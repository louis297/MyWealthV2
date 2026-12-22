import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { adviceWorld, assessment, assessmentId, plainAssessment, renderAdvice } from "@/test/advice";

const path = `/advice/risk-profile/${assessmentId}`;

describe("the page of an assessment (customer-portal-advice C113)", () => {
  it("shows the answers that were chosen, the sum, the limit with its questions, the reason and the note", async () => {
    renderAdvice(path);

    expect(await screen.findByRole("heading", { level: 1, name: "Your answers of 2026-12-23" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { level: 2, name: "Balanced" })).toBeInTheDocument();
    for (const text of [
      "Accepts some falls in value for moderate growth.",
      "Your answers add up to 21, which the firm's table reads as Growth.",
      "Your answers to questions 8 and 10 set a limit of Conservative.",
      "Your adviser set a higher profile than your answers give.",
      "This is above the limit that some of your answers set.",
      "Your adviser's reason: You will spend this money over twenty years.",
      "Answered by phone.",
    ]) {
      expect(screen.getByText(text)).toBeInTheDocument();
    }
    const table = screen.getByRole("table", { name: "Your answers" });
    expect(within(table).getAllByRole("row").map((row) => [...row.children].map((cell) => cell.textContent))).toEqual([
      ["Question", "Your answer"],
      ["1. What matters most to you?", "Growth, even with ups and downs"],
      ["8. When will you start spending it?", "In 3 to 5 yearsThis answer sets the limit."],
      ["10. How steady is your income?", "Not steadyThis answer sets the limit."],
    ]);
  });

  it("names one question that sets the limit, and leaves out what does not apply", async () => {
    renderAdvice(path, adviceWorld({ assessments: [assessment({ ceilingFrom: [8] })] }));

    expect(await screen.findByText("Your answer to question 8 sets a limit of Conservative.")).toBeInTheDocument();
  });

  it("shows no limit, no departure and no reason for the profile that the answers give", async () => {
    renderAdvice(path, adviceWorld({ assessments: [plainAssessment()] }));

    const heading = await screen.findByRole("heading", { level: 2, name: "Growth" });
    expect(heading.closest("main")).not.toHaveTextContent(/limit|Your adviser set|reason/);
  });
});
