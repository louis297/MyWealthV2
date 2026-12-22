import { screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import {
  admin,
  adviceWorld,
  advicePath,
  adviser,
  assessmentId,
  noRiskProfile,
  officer,
  plainAssessment,
  renderAdvice,
  riskProfile,
  withdrawnId,
} from "@/test/advice";
import { stubBrowser } from "@/test/fees";
import { formatInstant } from "@/shared/time/instant";

async function section() {
  return (await screen.findByRole("heading", { name: "Risk profile" })).closest("section")!;
}

describe("the section Risk profile (adviser-portal-advice AV8, AV9)", () => {
  beforeEach(() => stubBrowser(advicePath));

  it("shows the profile, its description, the answers it comes from, the score, the ceiling and the departure with its reason (AV8)", async () => {
    renderAdvice(admin());

    const part = within(await section());
    expect(await part.findByText("Risk profile: Balanced")).toBeInTheDocument();
    expect(part.getByText("Accepts some falls in value for moderate growth over time.")).toBeInTheDocument();
    expect(
      part.getByText(/^From the answers the customer gave on 2026-12-23, to version 1 of your firm's questionnaire \(Starting example\)\./),
    ).toBeInTheDocument();
    expect(part.getByRole("link", { name: "The answers" })).toHaveAttribute("href", `${advicePath}/risk-profile/assessments/${assessmentId}`);
    expect(part.getByText("The answers add up to 21, which your firm's table reads as Growth.")).toBeInTheDocument();
    expect(part.getByText("Answer 8 sets a ceiling of Conservative.")).toBeInTheDocument();
    expect(part.getByText("Set higher than the answers give", { selector: "p" })).toBeInTheDocument();
    expect(part.getByText("Above the ceiling that the answers set")).toBeInTheDocument();
    expect(part.getByText(/^Kiri will spend this money over twenty years/)).toBeInTheDocument();
    expect(part.queryByText("This profile is no longer on the firm's list.")).not.toBeInTheDocument();
    expect(part.queryByText(/Your firm's questionnaire is now version/)).not.toBeInTheDocument();
  });

  it("says nothing of a ceiling, a departure or the list when none applies (AV8)", async () => {
    renderAdvice(admin(), advicePath, adviceWorld({ riskProfile: riskProfile({ current: plainAssessment(), assessments: [] }) }));

    const part = within(await section());
    expect(await part.findByText("Risk profile: Growth")).toBeInTheDocument();
    for (const text of [/ceiling/i, /than the answers give/, /no longer on/, /Why another profile/]) {
      expect(part.queryByText(text)).not.toBeInTheDocument();
    }
  });

  it("names every question that set the ceiling, a profile set lower and one that is off the list (AV8)", async () => {
    renderAdvice(
      admin(),
      advicePath,
      adviceWorld({
        riskProfile: riskProfile({
          current: plainAssessment({ ceiling: "Balanced", ceilingFrom: [8, 9, 10], departure: "Lower", profileOnList: false, reason: "Asked for less." }),
        }),
      }),
    );

    expect(await screen.findByText("Answers 8, 9 and 10 set a ceiling of Balanced.")).toBeInTheDocument();
    expect(screen.getByText("Set lower than the answers give")).toBeInTheDocument();
    expect(screen.getByText("This profile is no longer on the firm's list.")).toBeInTheDocument();
  });

  it("says that the questionnaire has a newer version only when it has, and asks for nothing (AV8)", async () => {
    renderAdvice(admin(), advicePath, adviceWorld({ riskProfile: riskProfile({ currentQuestionnaireVersion: 3 }) }));

    expect(
      await screen.findByText("Your firm's questionnaire is now version 3. This assessment answers version 1."),
    ).toBeInTheDocument();
  });

  it("lists every assessment with its status in words, each a link to its page (AV9)", async () => {
    renderAdvice(admin());

    const part = within(await section());
    const table = await part.findByRole("table");
    expect(within(table).getAllByRole("row").map((row) => [...row.querySelectorAll("th,td")].map((cell) => cell.textContent))).toEqual([
      ["Said on", "Profile", "Compared with the answers", "Recorded", "Status"],
      ["2026-12-23", "Balanced", "Set higher than the answers give", formatInstant("2026-12-23T03:40:00Z"), "Current"],
      ["2026-12-22", "Conservative", "", formatInstant("2026-12-23T03:31:00Z"), "Withdrawn"],
    ]);
    expect(within(table).getByRole("link", { name: "2026-12-22" })).toHaveAttribute(
      "href",
      `${advicePath}/risk-profile/assessments/${withdrawnId}`,
    );
  });

  it("calls an assessment in force that is not the current one Earlier (AV9)", async () => {
    const [current, other] = riskProfile().assessments;
    renderAdvice(admin(), advicePath, adviceWorld({ riskProfile: riskProfile({ assessments: [current, { ...other, withdrawn: false }] }) }));

    expect(await screen.findByRole("cell", { name: "Earlier" })).toBeInTheDocument();
  });

  it("says that there is no risk profile yet, and still lists the withdrawn assessments (AV9)", async () => {
    const withdrawn = riskProfile().assessments[1];
    renderAdvice(admin(), advicePath, adviceWorld({ riskProfile: riskProfile({ current: null, assessments: [withdrawn] }) }));

    const part = within(await section());
    expect(await part.findByText("No risk profile yet.")).toBeInTheDocument();
    expect(part.getByRole("cell", { name: "Withdrawn" })).toBeInTheDocument();
  });

  it("offers Record an assessment to an Adviser and not to a ComplianceOfficer (AV9, AV15)", async () => {
    const { unmount } = renderAdvice(adviser(), advicePath, adviceWorld({ riskProfile: noRiskProfile() }));
    expect(await screen.findByRole("link", { name: "Record an assessment" })).toHaveAttribute("href", `${advicePath}/risk-profile/new`);
    unmount();

    renderAdvice(officer(), advicePath, adviceWorld({ riskProfile: noRiskProfile() }));
    expect(await screen.findByText("No risk profile yet.")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Record an assessment" })).not.toBeInTheDocument();
    expect(screen.queryByRole("table", { name: "Assessments" })).not.toBeInTheDocument();
  });
});
