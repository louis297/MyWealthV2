import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import type { RiskOutcome } from "@/features/advice/adviceApi";
import { today } from "@/features/advice/adviceParts";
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
  startingQuestionnaire,
  tenantId,
} from "@/test/advice";
import { chooseOption } from "@/test/chooseOption";
import { json, problem, requestsTo, stubBrowser, type Handler } from "@/test/fees";

const formPath = `${advicePath}/risk-profile/new`;
const previewPath = `/tenants/${tenantId}/risk-questionnaire/preview`;
const recordPath = `${riskProfilePath}/assessments`;
const newId = "c3b0a5d4-1111-4222-8333-444455556666";

const growth: RiskOutcome = { score: 3, scoreProfile: "Growth", ceiling: null, ceilingFrom: [], workedOutProfile: "Growth" };
const defensive: RiskOutcome = { score: 3, scoreProfile: "Growth", ceiling: "Defensive", ceilingFrom: [2], workedOutProfile: "Defensive" };

const startingNotice =
  "This is the example questionnaire that comes with the platform. Nobody has tested whether it measures anything. Your firm can have its own written.";

/** The preview gives `outcome`, and the record the id of a new assessment, unless `record` answers. */
function answers(outcome: RiskOutcome = growth, record: () => Response = () => json({ id: newId }, 201)): Handler {
  return (request) => {
    const path = new URL(request.url).pathname;
    if (request.method === "POST" && path === `/api${previewPath}`) {
      return json({ version: 3, ...outcome });
    }
    if (request.method === "POST" && path === `/api${recordPath}`) {
      return record();
    }
    return undefined;
  };
}

async function choose(...labels: string[]) {
  for (const label of labels) {
    fireEvent.click(await screen.findByRole("radio", { name: label }));
  }
}

const growthAnswer = "Growth, even with large ups and downs in some years";
const laterAnswer = "In 10 years or more";

async function workOut() {
  await choose(growthAnswer, laterAnswer);
  fireEvent.click(screen.getByRole("button", { name: "Work out" }));
  await screen.findByLabelText("The profile you set");
}

describe("the form of an assessment (adviser-portal-advice AV10 to AV13)", () => {
  beforeEach(() => stubBrowser(formPath));

  it("shows the notice of the example only for the starting questionnaire (AV10)", async () => {
    const { unmount } = renderAdvice(admin(), formPath, adviceWorld({ questionnaire: startingQuestionnaire() }));
    expect(await screen.findByText(startingNotice)).toBeInTheDocument();
    unmount();

    renderAdvice(admin(), formPath);
    expect(await screen.findByRole("group", { name: "1. What matters most to you for this money?" })).toBeInTheDocument();
    expect(screen.queryByText(startingNotice)).not.toBeInTheDocument();
  });

  it("asks the questions in the order of the version, starts at today, and shows what an answer counts for only when asked (AV10)", async () => {
    renderAdvice(admin(), formPath);

    await screen.findByRole("group", { name: "1. What matters most to you for this money?" });
    expect(screen.getAllByRole("group").filter((group) => group.tagName === "FIELDSET").map((group) => group.querySelector("legend")?.textContent)).toEqual([
      "1. What matters most to you for this money?",
      "2. When do you expect to start spending most of this money?",
    ]);
    expect(screen.getByLabelText("The customer gave these answers on")).toHaveValue(today());
    expect(screen.queryByText("Score 3")).not.toBeInTheDocument();
    expect(screen.queryByText("Ceiling of Defensive")).not.toBeInTheDocument();
    expect(screen.queryByText("Can lower the profile")).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole("switch", { name: "Show what each answer counts for" }));
    const first = within(screen.getByRole("group", { name: "1. What matters most to you for this money?" }));
    expect(first.getByText("Counts towards the score")).toBeInTheDocument();
    expect(first.getByText("Score 3")).toBeInTheDocument();
    const second = within(screen.getByRole("group", { name: "2. When do you expect to start spending most of this money?" }));
    expect(second.getByText("Can lower the profile")).toBeInTheDocument();
    expect(second.getByText("Ceiling of Defensive")).toBeInTheDocument();
    expect(second.getByText("No ceiling")).toBeInTheDocument();
  });

  it("works out when every question has an answer, and hides the outcome when an answer changes (AV11)", async () => {
    const { requests } = renderAdvice(admin(), formPath, adviceWorld(), answers(defensive));

    await choose(growthAnswer);
    expect(screen.getByRole("button", { name: "Work out" })).toBeDisabled();
    expect(screen.getByRole("button", { name: "Record" })).toBeDisabled();
    await choose(laterAnswer);
    fireEvent.click(screen.getByRole("button", { name: "Work out" }));

    expect(await screen.findByText("The answers add up to 3, which your firm's table reads as Growth.")).toBeInTheDocument();
    expect(screen.getByText("Answer 2 sets a ceiling of Defensive.")).toBeInTheDocument();
    expect(screen.getByLabelText("The profile you set")).toHaveTextContent("Defensive");
    expect(
      screen.getByText("The platform works out a profile from your firm's own table. You set the profile, and you may set another with a reason."),
    ).toBeInTheDocument();
    expect(await sentBody(requests, "POST", previewPath)).toEqual({
      version: 3,
      answers: [
        { question: 1, answer: 2 },
        { question: 2, answer: 2 },
      ],
    });
    expect(screen.getByRole("button", { name: "Record" })).toBeEnabled();

    await choose("Within 3 years");
    expect(screen.queryByText(/^The answers add up to/)).not.toBeInTheDocument();
    expect(screen.queryByLabelText("The profile you set")).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Record" })).toBeDisabled();
  });

  it("shows no outcome of answers that changed while it was worked out (AV11)", async () => {
    let answer: (response: Response) => void = () => undefined;
    renderAdvice(admin(), formPath, adviceWorld(), (request) =>
      request.method === "POST" ? new Promise<Response>((resolve) => (answer = resolve)) : undefined,
    );

    await choose(growthAnswer, laterAnswer);
    fireEvent.click(screen.getByRole("button", { name: "Work out" }));
    await choose("Within 3 years");
    answer(json({ version: 3, ...growth }));

    await waitFor(() => expect(screen.getByRole("button", { name: "Work out" })).toBeEnabled());
    expect(screen.queryByText(/^The answers add up to/)).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Record" })).toBeDisabled();
  });

  it("sends no profile and no reason for the worked-out profile, and opens the page of the new assessment (AV12, AV13)", async () => {
    const world = adviceWorld({ assessments: [assessment({ id: newId })] });
    const { router, requests } = renderAdvice(adviser(), formPath, world, answers());

    await workOut();
    expect(screen.queryByLabelText("Why you set another profile")).not.toBeInTheDocument();
    fireEvent.change(screen.getByLabelText("The customer gave these answers on"), { target: { value: "2026-12-20" } });
    fireEvent.change(screen.getByLabelText("Anything else that was said"), { target: { value: " Said by phone. " } });
    expect(screen.getByText("For a company or a trust, say who answered.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Record" }));

    await waitFor(() => expect(router.state.location.pathname).toBe(`${advicePath}/risk-profile/assessments/${newId}`));
    expect(await sentBody(requests, "POST", recordPath)).toEqual({
      questionnaireVersion: 3,
      statedOn: "2026-12-20",
      answers: [
        { question: 1, answer: 2 },
        { question: 2, answer: 2 },
      ],
      profile: null,
      reason: null,
      note: "Said by phone.",
    });
  });

  it("requires a reason for another profile, and sends both (AV12)", async () => {
    const { requests } = renderAdvice(admin(), formPath, adviceWorld(), answers());

    await workOut();
    await chooseOption("The profile you set", "Balanced");
    fireEvent.click(screen.getByRole("button", { name: "Record" }));
    expect(await screen.findByText("Say why you set another profile.")).toBeInTheDocument();
    expect(requestsTo(requests, "POST", recordPath)).toHaveLength(0);

    fireEvent.change(screen.getByLabelText("Why you set another profile"), { target: { value: "Asked for less movement." } });
    fireEvent.click(screen.getByRole("button", { name: "Record" }));

    await waitFor(() => expect(requestsTo(requests, "POST", recordPath)).toHaveLength(1));
    expect(await sentBody(requests, "POST", recordPath)).toMatchObject({ profile: "Balanced", reason: "Asked for less movement." });
  });

  it("offers the profiles of the version in the order of the firm (AV12)", async () => {
    renderAdvice(admin(), formPath, adviceWorld(), answers());

    await workOut();
    fireEvent.click(screen.getByLabelText("The profile you set"));
    expect((await screen.findAllByRole("option")).map((option) => option.textContent)).toEqual(["Defensive", "Balanced", "Growth"]);
  });

  it("shows a refusal at its field and keeps the answers (AV13)", async () => {
    renderAdvice(admin(), formPath, adviceWorld(), answers(growth, () =>
      problem(400, { title: "Validation", errors: { StatedOn: ["StatedOn is required."], Note: ["Note is too long."] } }),
    ));

    await workOut();
    fireEvent.click(screen.getByRole("button", { name: "Record" }));

    expect(await screen.findByText("StatedOn is required.")).toBeInTheDocument();
    expect(screen.getByText("Note is too long.")).toBeInTheDocument();
    expect(screen.getByRole("radio", { name: growthAnswer })).toBeChecked();
  });

  it.each([
    ["the record", recordPath, "QuestionnaireVersion"],
    ["the preview", previewPath, "Version"],
  ])("starts again with the new questions when %s finds that the questionnaire changed (AV13)", async (_what, refusedPath, key) => {
    const world = adviceWorld();
    const good = answers();
    const { requests } = renderAdvice(admin(), formPath, world, (request) => {
      if (request.method === "POST" && new URL(request.url).pathname === `/api${refusedPath}`) {
        world.questionnaire = startingQuestionnaire({
          version: 4,
          starting: false,
          questions: [{ ...startingQuestionnaire().questions[0], text: "A new question?" }],
        });
        return problem(400, { title: "Validation", errors: { [key]: ["Not the current version."] } });
      }
      return good(request);
    });

    await choose(growthAnswer, laterAnswer);
    fireEvent.click(screen.getByRole("button", { name: "Work out" }));
    if (refusedPath === recordPath) {
      await screen.findByLabelText("The profile you set");
      fireEvent.click(screen.getByRole("button", { name: "Record" }));
    }

    expect(
      await screen.findByText("Your firm's questionnaire changed while this form was open. Start again with the new questions."),
    ).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Start again" }));

    expect(await screen.findByRole("group", { name: "1. A new question?" })).toBeInTheDocument();
    expect(screen.getByRole("radio", { name: growthAnswer })).not.toBeChecked();
    expect(screen.queryByText(/changed while this form was open/)).not.toBeInTheDocument();
    expect(requestsTo(requests, "GET", `/tenants/${tenantId}/risk-questionnaire`)).toHaveLength(2);
  });
});

describe("the form that records a withdrawn assessment again (adviser-portal-advice AV19)", () => {
  const againPath = `${formPath}?from=${assessmentId}`;
  const versionPath = `/tenants/${tenantId}/risk-questionnaire/versions/1`;
  const againNotice =
    "You are recording again the assessment of 2026-12-20, which was withdrawn. These are the questions of version 1 of your firm's questionnaire (Starting example), which it answered. Correct what was wrong, work it out and record it.";

  /** An assessment of version 1 that was withdrawn, while the firm's questionnaire is version 3. */
  function withdrawnWorld(overrides: Parameters<typeof assessment>[0] = {}) {
    const version = startingQuestionnaire();
    const [first, second] = version.questions;
    return adviceWorld({
      versions: [version],
      assessments: [
        assessment({
          statedOn: "2026-12-20",
          current: false,
          withdrawn: { by: null, at: "2026-12-24T01:00:00Z", note: "One answer was entered wrongly." },
          answers: [
            { question: 1, kind: first.kind, text: first.text, answer: 2, answerText: first.answers[1].text, score: 3, ceiling: null },
            { question: 2, kind: second.kind, text: second.text, answer: 1, answerText: second.answers[0].text, score: null, ceiling: "Defensive" },
          ],
          ...overrides,
        }),
      ],
    });
  }

  beforeEach(() => stubBrowser(formPath));

  it("opens with the questions of the version it answered, and with its day, its answers and its note", async () => {
    const { requests } = renderAdvice(adviser(), againPath, withdrawnWorld());

    expect(await screen.findByText(againNotice)).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Record the assessment again" })).toBeInTheDocument();
    expect(screen.getByText(startingNotice)).toBeInTheDocument();
    expect(screen.getByLabelText("The customer gave these answers on")).toHaveValue("2026-12-20");
    expect(screen.getByRole("radio", { name: growthAnswer })).toBeChecked();
    expect(screen.getByRole("radio", { name: "Within 3 years" })).toBeChecked();
    expect(screen.getByLabelText("Anything else that was said")).toHaveValue("Kiri answered by phone.");
    // The profile is set again from what the corrected answers give.
    expect(screen.queryByLabelText("The profile you set")).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Work out" })).toBeEnabled();
    expect(screen.getByRole("button", { name: "Record" })).toBeDisabled();
    expect(requestsTo(requests, "GET", versionPath)).toHaveLength(1);
    expect(requestsTo(requests, "GET", `/tenants/${tenantId}/risk-questionnaire`)).toHaveLength(0);
  });

  it("works out and records on the version of the withdrawn assessment, and opens the page of the new one", async () => {
    const world = withdrawnWorld();
    world.assessments.push(assessment({ id: newId }));
    const { router, requests } = renderAdvice(adviser(), againPath, world, answers());

    await screen.findByText(againNotice);
    await choose(laterAnswer);
    fireEvent.click(screen.getByRole("button", { name: "Work out" }));
    await screen.findByLabelText("The profile you set");
    fireEvent.click(screen.getByRole("button", { name: "Record" }));

    await waitFor(() => expect(router.state.location.pathname).toBe(`${advicePath}/risk-profile/assessments/${newId}`));
    const sent = [
      { question: 1, answer: 2 },
      { question: 2, answer: 2 },
    ];
    expect(await sentBody(requests, "POST", previewPath)).toEqual({ version: 1, answers: sent });
    expect(await sentBody(requests, "POST", recordPath)).toEqual({
      questionnaireVersion: 1,
      statedOn: "2026-12-20",
      answers: sent,
      profile: null,
      reason: null,
      note: "Kiri answered by phone.",
    });
  });

  it("says that the day is after the next version when the server refuses the version, and offers no new questions", async () => {
    renderAdvice(admin(), againPath, withdrawnWorld(), answers(growth, () =>
      problem(400, { title: "Validation", errors: { QuestionnaireVersion: ["QuestionnaireVersion must be the current version."] } }),
    ));

    await screen.findByText(againNotice);
    fireEvent.click(screen.getByRole("button", { name: "Work out" }));
    await screen.findByLabelText("The profile you set");
    fireEvent.click(screen.getByRole("button", { name: "Record" }));

    expect(
      await screen.findByText(
        "Answers of this day are not recorded on version 1: your firm wrote the next version of its questionnaire before that day. Check the day.",
      ),
    ).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Start again" })).not.toBeInTheDocument();
    expect(screen.getByRole("radio", { name: growthAnswer })).toBeChecked();
  });

  it("returns to the page of the withdrawn assessment on Cancel", async () => {
    const { router } = renderAdvice(adviser(), againPath, withdrawnWorld());

    await screen.findByText(againNotice);
    fireEvent.click(screen.getByRole("button", { name: "Cancel" }));

    await waitFor(() => expect(router.state.location.pathname).toBe(`${advicePath}/risk-profile/assessments/${assessmentId}`));
  });

  it("shows no form for an assessment in force, for one that is not of the Customer, and for a role that reads", async () => {
    const inForce = renderAdvice(adviser(), againPath, withdrawnWorld({ withdrawn: null, current: true }));
    expect(await screen.findByText("This assessment is in force. Withdraw it before you record it again.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Record" })).not.toBeInTheDocument();
    inForce.unmount();

    const unknown = renderAdvice(adviser(), againPath, adviceWorld({ assessments: [] }));
    expect(await screen.findByText("Not found")).toBeInTheDocument();
    unknown.unmount();

    const { requests } = renderAdvice(officer(), againPath, withdrawnWorld());
    expect(await screen.findByText("Your role reads this and does not change it.")).toBeInTheDocument();
    expect(requestsTo(requests, "GET", versionPath)).toHaveLength(0);
  });
});
