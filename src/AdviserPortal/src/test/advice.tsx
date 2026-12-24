import type { AdviceReviewRead } from "@/features/adviceReview/adviceReviewApi";
import type { Assessment, FactFind, RiskProfile, RiskQuestionnaire } from "@/features/advice/adviceApi";
import type { CustomerDisclosures } from "@/features/disclosure/disclosureApi";
import type { CurrentUser } from "@/features/session/sessionSlice";
import { customer, customerId, customerRoutes, renderPortal } from "@/test/dueDiligence";
import { feeUser, json, tenantId, type Handler } from "@/test/fees";

// The items of fact-finds §1.1 and §8.1 and of risk-profiles §8.1, for the tests of the tab Advice.

export { customer, customerId, tenantId };

export const admin = () => feeUser();
export const adviser = () => feeUser({ role: "adviser", name: "Alex Adviser" });
export const officer = () =>
  feeUser({ id: "44444444-4444-4444-4444-444444444444", name: "Morgan Reid", role: "complianceOfficer" });

export const advicePath = `/customers/${customerId}/advice`;
export const factFindPath = `/users/customers/${customerId}/fact-find`;
export const riskProfilePath = `/users/customers/${customerId}/risk-profile`;

export const adviceReviewPath = `/users/customers/${customerId}/advice-review`;

/** advice-review R37: a Customer with no reason and no advice that is looked at. */
export const nothingToReview: AdviceReviewRead = {
  due: false,
  dueSince: null,
  checkedAt: null,
  lastDecisionAt: null,
  reasons: [],
  records: [],
  riskProfile: null,
};

export const disclosuresPath = `/users/customers/${customerId}/disclosures`;

/** advice-disclosure R36: a Customer of a firm that has written nothing and recorded nothing. */
export const nothingDisclosed: CustomerDisclosures = {
  statementVersion: 0,
  natureAndScope: "Incomplete",
  advice: "Incomplete",
  sections: [],
  adviser: {
    person: { id: "aaaaaaaa-0000-4000-8000-000000000001", name: "Alex Adviser" },
    version: 0,
    financialAdviser: null,
    reliability: null,
    state: "NoStatement",
    changedIn: null,
    given: null,
  },
  lines: [],
};

export const retireGoalId = "5c1e8a34-2f6b-4d09-b7a1-9e3d6c2f8a10";
export const homeGoalId = "0d7f3b92-6a18-4c55-8e2d-41b9c7a6f310";
export const assessmentId = "8a41c7d2-0b5e-4f63-9c1a-2e7d5b90f3c4";
export const withdrawnId = "1f0b6e93-7c2a-4d18-a5e4-6b3c9d07e2a1";

const netWorth = {
  asOf: "2026-12-28T02:10:00Z",
  folded: { currency: "NZD", total: 182500.5, complete: true, currencies: [] },
};

/** fact-finds §1.1: the item of a Customer with no fact find. */
export function noFactFind(): FactFind {
  return {
    version: null,
    kept: false,
    versions: [],
    situation: null,
    needs: null,
    experience: null,
    goals: null,
    missing: ["FinancialSituation", "Needs", "Goals"],
    totals: [],
    netWorth,
    updatedBy: null,
    updatedAt: null,
    rowVersion: null,
  };
}

/** fact-finds §8.1. */
export function factFind(overrides: Partial<FactFind> = {}): FactFind {
  return {
    version: 1,
    kept: false,
    versions: [{ number: 1, keptAt: null }],
    situation: {
      statedOn: "2026-12-23",
      lines: [
        { kind: "Income", name: "Salary", amount: 95000, currency: "NZD" },
        { kind: "Spending", name: "Living costs and mortgage payments", amount: 71000, currency: "NZD" },
        { kind: "Asset", name: "Home", amount: 900000, currency: "NZD" },
        { kind: "Asset", name: "Savings at the bank", amount: 50000, currency: "NZD" },
        { kind: "Debt", name: "Mortgage", amount: 420000, currency: "NZD" },
      ],
      savingsPerYear: { amount: 6000, currency: "NZD" },
      note: "Single, no dependants. Works full time. Expects no large change in the next five years.",
    },
    needs: {
      statedOn: "2026-12-28",
      text: "Wants the savings invested for the long term. Will not need them before retirement.",
    },
    experience: { statedOn: "2026-12-23", text: "Has had a growth fund in a KiwiSaver scheme since 2012. Has never bought shares." },
    goals: {
      statedOn: "2026-12-28",
      items: [
        { id: retireGoalId, name: "Retire at 65", amount: null, targetDate: "2051-06-30", importance: "Essential" },
        {
          id: homeGoalId,
          name: "Help with a first home for a niece",
          amount: { amount: 40000, currency: "NZD" },
          targetDate: null,
          importance: "NiceToHave",
        },
      ],
    },
    missing: [],
    totals: [{ currency: "NZD", income: 95000, spending: 71000, assets: 950000, debts: 420000 }],
    netWorth,
    updatedBy: { id: "aaaaaaaa-0000-4000-8000-000000000001", name: "Alex Adviser" },
    updatedAt: "2026-12-28T02:09:30Z",
    rowVersion: "AAAAAAAAB9E=",
    ...overrides,
  };
}

/** risk-profiles §8.1: Kiri Walker's assessment when Adviser B set Balanced, above its ceiling. */
export function assessment(overrides: Partial<Assessment> = {}): Assessment {
  return {
    id: assessmentId,
    statedOn: "2026-12-23",
    questionnaireVersion: 1,
    questionnaireName: "Starting example",
    answers: [
      {
        question: 1,
        kind: "Tolerance",
        text: "What matters most to you for this money?",
        answer: 4,
        answerText: "Growth, even with large ups and downs in some years",
        score: 3,
        ceiling: null,
      },
      {
        question: 8,
        kind: "Capacity",
        text: "When do you expect to start spending most of this money?",
        answer: 2,
        answerText: "In 3 to 5 years",
        score: null,
        ceiling: "Conservative",
      },
    ],
    score: 21,
    scoreProfile: "Growth",
    ceiling: "Conservative",
    ceilingFrom: [8],
    workedOutProfile: "Conservative",
    profile: "Balanced",
    profileDescription: "Accepts some falls in value for moderate growth over time.",
    reason: "Kiri will spend this money over twenty years or more, and about a fifth of it in the first five.",
    note: "Kiri answered by phone.",
    departure: "Higher",
    aboveCeiling: true,
    profileOnList: true,
    current: true,
    recordedBy: { id: "aaaaaaaa-0000-4000-8000-000000000002", name: "Blair Adviser" },
    recordedAt: "2026-12-23T03:40:00Z",
    withdrawn: null,
    ...overrides,
  };
}

/** An assessment whose profile is the one the answers give, with no ceiling. */
export function plainAssessment(overrides: Partial<Assessment> = {}): Assessment {
  return assessment({
    ceiling: null,
    ceilingFrom: [],
    workedOutProfile: "Growth",
    profile: "Growth",
    profileDescription: "Accepts large falls in value in some years for higher growth over a long time.",
    reason: null,
    note: null,
    departure: "None",
    aboveCeiling: false,
    ...overrides,
  });
}

/** risk-profiles §8.1: the staff read, with a withdrawn assessment under the current one. */
export function riskProfile(overrides: Partial<RiskProfile> = {}): RiskProfile {
  return {
    current: assessment(),
    assessments: [
      {
        id: assessmentId,
        statedOn: "2026-12-23",
        questionnaireVersion: 1,
        profile: "Balanced",
        departure: "Higher",
        recordedAt: "2026-12-23T03:40:00Z",
        withdrawn: false,
        current: true,
      },
      {
        id: withdrawnId,
        statedOn: "2026-12-22",
        questionnaireVersion: 1,
        profile: "Conservative",
        departure: "None",
        recordedAt: "2026-12-23T03:31:00Z",
        withdrawn: true,
        current: false,
      },
    ],
    currentQuestionnaireVersion: 1,
    ...overrides,
  };
}

export const noRiskProfile = (): RiskProfile => ({ current: null, assessments: [], currentQuestionnaireVersion: 1 });

/** The starting questionnaire of risk-profiles §8.1, cut to two questions. */
export function startingQuestionnaire(overrides: Partial<RiskQuestionnaire> = {}): RiskQuestionnaire {
  return {
    version: 1,
    starting: true,
    name: "Starting example",
    profiles: [
      { name: "Defensive", description: "Wants the value of the money to stay steady, and accepts low growth for that.", scoreFrom: 0 },
      { name: "Balanced", description: "Accepts some falls in value for moderate growth over time.", scoreFrom: 1 },
      { name: "Growth", description: null, scoreFrom: 3 },
    ],
    questions: [
      {
        number: 1,
        kind: "Tolerance",
        text: "What matters most to you for this money?",
        answers: [
          { number: 1, text: "That its value does not go down", score: 0, ceiling: null },
          { number: 2, text: "Growth, even with large ups and downs in some years", score: 3, ceiling: null },
        ],
      },
      {
        number: 2,
        kind: "Capacity",
        text: "When do you expect to start spending most of this money?",
        answers: [
          { number: 1, text: "Within 3 years", score: null, ceiling: "Defensive" },
          { number: 2, text: "In 10 years or more", score: null, ceiling: null },
        ],
      },
    ],
    ...overrides,
  };
}

export type AdviceWorld = {
  factFind: FactFind;
  riskProfile: RiskProfile;
  assessments: Assessment[];
  questionnaire: RiskQuestionnaire;
  /** The versions of the questionnaire that `GET …/versions/{number}` answers; none when it is left out. */
  versions?: RiskQuestionnaire[];
  /** What the review of the advice reads; a Customer with nothing when it is left out. */
  review?: AdviceReviewRead;
  /** What the Customer was given of the disclosure; nothing, of a firm with no statement, when it is left out. */
  disclosures?: CustomerDisclosures;
};

export function adviceWorld(overrides: Partial<AdviceWorld> = {}): AdviceWorld {
  return {
    factFind: factFind(),
    riskProfile: riskProfile(),
    assessments: [assessment()],
    questionnaire: startingQuestionnaire({ version: 3, starting: false, name: "Risk questionnaire 2027" }),
    ...overrides,
  };
}

/** The answers of the reads of adviser-portal-advice "Calls" from `w`, for GET only. */
export function adviceReads(w: AdviceWorld): Handler {
  return (request) => {
    if (request.method !== "GET") {
      return undefined;
    }
    const path = new URL(request.url).pathname.replace(/^\/api/, "");
    if (path === `/users/customers/${customerId}`) {
      return json(customer);
    }
    if (path === factFindPath) {
      return json(w.factFind);
    }
    if (path === riskProfilePath) {
      return json(w.riskProfile);
    }
    if (path === adviceReviewPath) {
      return json(w.review ?? nothingToReview);
    }
    if (path === disclosuresPath) {
      return json(w.disclosures ?? nothingDisclosed);
    }
    const read = path.match(/\/risk-profile\/assessments\/([^/]+)$/)?.[1];
    if (read) {
      const item = w.assessments.find((candidate) => candidate.id === read);
      return item ? json(item) : json({ status: 404, title: "Not Found" }, 404);
    }
    if (path === `/tenants/${tenantId}/risk-questionnaire`) {
      return json(w.questionnaire);
    }
    const number = path.match(/\/risk-questionnaire\/versions\/(\d+)$/)?.[1];
    if (number) {
      const version = w.versions?.find((candidate) => candidate.version === Number(number));
      return version ? json(version) : json({ status: 404, title: "Not Found" }, 404);
    }
    if (path === "/accounts" || path === `/users/customers/${customerId}/advice-records`) {
      return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
    }
    return undefined;
  };
}

/** Renders the customer page at `path` for `me`, with `w` answering the reads and `handler` anything before them. */
export function renderAdvice(
  me: CurrentUser,
  path: string = advicePath,
  w: AdviceWorld = adviceWorld(),
  handler: Handler = () => undefined,
) {
  const reads = adviceReads(w);
  return renderPortal(me, customerRoutes, path, async (request) => (await handler(request)) ?? reads(request));
}

/** The body of the one request sent with `method` to `path`. */
export async function sentBody(requests: Request[], method: string, path: string): Promise<unknown> {
  const matching = requests.filter((request) => request.method === method && new URL(request.url).pathname === `/api${path}`);
  if (matching.length !== 1) {
    throw new Error(`${matching.length} requests ${method} ${path}`);
  }
  return matching[0].json();
}
