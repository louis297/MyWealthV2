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

  it("offers a ComplianceOfficer no withdrawal (AV15)", async () => {
    renderAdvice(officer(), pagePath);

    expect(await screen.findByRole("heading", { name: "Assessment of 2026-12-23" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Withdraw" })).not.toBeInTheDocument();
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
