import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import {
  admin,
  adviceWorld,
  advicePath,
  adviser,
  assessment,
  assessmentId,
  officer,
  renderAdvice,
  riskProfile,
  riskProfilePath,
  sentBody,
} from "@/test/advice";
import { problem, requestsTo, stubBrowser } from "@/test/fees";
import { formatInstant } from "@/shared/time/instant";

const pagePath = `${advicePath}/risk-profile/assessments/${assessmentId}`;
const readPath = `${riskProfilePath}/assessments/${assessmentId}`;
const withdrawal = { by: { id: "aaaaaaaa-0000-4000-8000-000000000002", name: "Blair Adviser" }, at: "2026-12-24T01:00:00Z", note: "Recorded for the wrong customer." };

const withdrawSentence =
  "Withdraw an assessment that was recorded by mistake: for the wrong customer, with a wrong answer, or twice. It stays on the file as withdrawn, and the customer no longer reads it. A withdrawal cannot be taken back.";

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

  it("offers Record again on a withdrawn assessment to a person who may write, and on no other (AV19)", async () => {
    const withdrawnWorld = () => adviceWorld({ assessments: [assessment({ current: false, withdrawn: withdrawal })] });
    const { unmount } = renderAdvice(adviser(), pagePath, withdrawnWorld());
    expect(await screen.findByRole("link", { name: "Record again" })).toHaveAttribute(
      "href",
      `${advicePath}/risk-profile/new?from=${assessmentId}`,
    );
    unmount();

    const inForce = renderAdvice(adviser(), pagePath);
    expect(await screen.findByRole("button", { name: "Withdraw" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Record again" })).not.toBeInTheDocument();
    inForce.unmount();

    renderAdvice(officer(), pagePath, withdrawnWorld());
    expect(await screen.findByText("Withdrawn")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Record again" })).not.toBeInTheDocument();
  });

  it("says Not found for an assessment that is not of the Customer", async () => {
    renderAdvice(admin(), pagePath, adviceWorld({ assessments: [] }));

    expect(await screen.findByText("Not found")).toBeInTheDocument();
  });

  it("offers a ComplianceOfficer no withdrawal, and reads nothing for one (AV15)", async () => {
    const { requests } = renderAdvice(officer(), pagePath);

    expect(await screen.findByRole("heading", { name: "Assessment of 2026-12-23" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Withdraw" })).not.toBeInTheDocument();
    expect(requestsTo(requests, "GET", riskProfilePath)).toHaveLength(0);
  });

  describe("the withdrawal", () => {
    async function openDialog() {
      fireEvent.click(await screen.findByRole("button", { name: "Withdraw" }));
      return within(await screen.findByRole("dialog"));
    }

    it("asks for a note with the sentences of what it does, sends it and reads the assessment again", async () => {
      const world = adviceWorld();
      const { requests } = renderAdvice(adviser(), pagePath, world, (request) => {
        if (request.method !== "POST") {
          return undefined;
        }
        world.assessments = [assessment({ current: false, withdrawn: withdrawal })];
        return new Response(null, { status: 204 });
      });

      const dialog = await openDialog();
      expect(dialog.getByText(withdrawSentence)).toBeInTheDocument();
      fireEvent.click(dialog.getByRole("button", { name: "Withdraw" }));
      expect(dialog.getByText("Enter a note.")).toBeInTheDocument();
      expect(requests.filter((request) => request.method === "POST")).toEqual([]);

      fireEvent.change(dialog.getByLabelText("Note"), { target: { value: withdrawal.note } });
      fireEvent.click(dialog.getByRole("button", { name: "Withdraw" }));

      expect(await screen.findByText(/^Withdrawn .* by Blair Adviser: Recorded for the wrong customer\.$/)).toBeInTheDocument();
      expect(await sentBody(requests, "POST", `${readPath}/withdraw`)).toEqual({ note: withdrawal.note });
      expect(requestsTo(requests, "GET", readPath)).toHaveLength(2);
    });

    const againSentence = 'To correct it, withdraw it and then choose "Record again": the form opens with these answers.';
    const line = riskProfile().assessments[0];

    it("says that the customer has no risk profile after it, when no other assessment is in force (AV20)", async () => {
      renderAdvice(adviser(), pagePath);

      const dialog = await openDialog();
      expect(await dialog.findByText("After this, the customer has no risk profile.")).toBeInTheDocument();
      expect(dialog.getByText(againSentence)).toBeInTheDocument();
    });

    it("names the assessment in force that the risk profile comes from after it, and passes a withdrawn one by (AV20)", async () => {
      const earlier = { ...line, id: "2b7d9f13-5a6c-4e80-9b2d-4f6a8c0e1d3b", statedOn: "2026-11-02", profile: "Conservative", departure: "None", current: false };
      const [, withdrawnLine] = riskProfile().assessments;
      renderAdvice(adviser(), pagePath, adviceWorld({ riskProfile: riskProfile({ assessments: [line, withdrawnLine, earlier] }) }));

      const dialog = await openDialog();
      expect(
        await dialog.findByText("After this, the customer's risk profile is Conservative, from the assessment of 2026-11-02."),
      ).toBeInTheDocument();
    });

    it("says that the risk profile does not change for an assessment that is not the current one (AV20)", async () => {
      const later = { ...line, id: "2b7d9f13-5a6c-4e80-9b2d-4f6a8c0e1d3b", statedOn: "2026-12-24", profile: "Growth" };
      renderAdvice(
        adviser(),
        pagePath,
        adviceWorld({
          assessments: [assessment({ current: false })],
          riskProfile: riskProfile({ assessments: [later, { ...line, current: false }] }),
        }),
      );

      const dialog = await openDialog();
      expect(
        await dialog.findByText("The customer's risk profile does not change: it does not come from this assessment."),
      ).toBeInTheDocument();
      expect(dialog.queryByText(/^After this/)).not.toBeInTheDocument();
    });

    it("shows the sentence of the server when the assessment was withdrawn in between", async () => {
      const { requests } = renderAdvice(admin(), pagePath, adviceWorld(), (request) =>
        request.method === "POST"
          ? problem(400, { title: "Validation", errors: { Status: ["The assessment is withdrawn already."] } })
          : undefined,
      );

      const dialog = await openDialog();
      fireEvent.change(dialog.getByLabelText("Note"), { target: { value: "Twice." } });
      fireEvent.click(dialog.getByRole("button", { name: "Withdraw" }));

      expect(await dialog.findByText("The assessment is withdrawn already.")).toBeInTheDocument();
      expect(dialog.getByLabelText("Note")).toHaveValue("Twice.");
      await waitFor(() => expect(requestsTo(requests, "GET", readPath)).toHaveLength(2));
    });

    it("keeps the dialog and the note when no answer comes", async () => {
      renderAdvice(admin(), pagePath, adviceWorld(), (request) =>
        request.method === "POST" ? Promise.reject(new TypeError("Failed to fetch")) : undefined,
      );

      const dialog = await openDialog();
      fireEvent.change(dialog.getByLabelText("Note"), { target: { value: "Twice." } });
      fireEvent.click(dialog.getByRole("button", { name: "Withdraw" }));

      expect(await dialog.findByText("The request failed.")).toBeInTheDocument();
      expect(dialog.getByLabelText("Note")).toHaveValue("Twice.");
    });
  });
});
