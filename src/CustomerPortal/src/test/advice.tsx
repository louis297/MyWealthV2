import { configureStore } from "@reduxjs/toolkit";
import { render, screen } from "@testing-library/react";
import { Provider } from "react-redux";
import { createMemoryRouter, RouterProvider } from "react-router";
import { vi } from "vitest";
import { appRoutes } from "@/app/router";
import type {
  MyAdviceLine,
  MyAdviceRecord,
  MyAssessment,
  MyDisclosure,
  MyDisclosureLine,
  MyFactFind,
  MyProjection,
  MyRecommendation,
  MyRiskProfile,
} from "@/features/advice/adviceApi";
import { sessionSlice } from "@/features/session/sessionSlice";
import { api } from "@/shared/api/api";

// The Customer's own items of fact-finds §8.1, risk-profiles §8.1 and advice-records §1.1, for the tests of the pages
// of advice. An item carries what the server sends, also what no page shows.

export const assessmentId = "8a41c7d2-0b5e-4f63-9c1a-2e7d5b90f3c4";
export const earlierId = "1f0b6e93-7c2a-4d18-a5e4-6b3c9d07e2a1";
export const recordId = "0d3b7a51-9c2e-4f80-8a16-5e4d2c7b9f03";
export const reviewId = "c1d2e3f4-5a6b-4c7d-8e9f-0a1b2c3d4e5f";
export const accountId = "6f1d2c3b-4a59-4e78-8b6c-7d8e9f0a1b2c";

export const me = {
  id: "cccccccc-cccc-cccc-cccc-cccccccccccc",
  name: "Riley Tane",
  email: "riley@firm.example",
  role: "customer",
  status: "Active",
  tenantId: "tttttttt-tttt-tttt-tttt-tttttttttttt",
  tenantCode: "firm",
  adviserId: null,
  rowVersion: "AAAA",
};

export function factFind(overrides: Partial<MyFactFind> = {}) {
  return {
    version: 1,
    situation: {
      statedOn: "2026-12-23",
      lines: [
        { kind: "Income", name: "Salary", amount: 95000, currency: "NZD" },
        { kind: "Spending", name: "Living costs", amount: 71000, currency: "NZD" },
        { kind: "Asset", name: "Savings at the bank", amount: 50000.5, currency: "NZD" },
        { kind: "Debt", name: "Mortgage", amount: 420000, currency: "NZD" },
      ],
      savingsPerYear: { amount: 6000, currency: "NZD" },
      note: "Single, no dependants.",
    },
    needs: { statedOn: "2026-12-28", text: "Wants the savings invested for the long term." },
    experience: { statedOn: "2026-12-22", text: "Has never bought shares." },
    goals: {
      statedOn: "2026-12-27",
      items: [
        { id: "5c1e8a34-2f6b-4d09-b7a1-9e3d6c2f8a10", name: "Retire at 65", amount: null, targetDate: "2051-06-30", importance: "Essential" },
        { id: "0d7f3b92-6a18-4c55-8e2d-41b9c7a6f310", name: "Help a niece", amount: { amount: 40000, currency: "NZD" }, targetDate: null, importance: "NiceToHave" },
      ],
    },
    missing: ["Goals"],
    totals: [{ currency: "NZD", income: 95000, spending: 71000, assets: 50000.5, debts: 420000 }],
    netWorth: { asOf: "2026-12-28T02:10:00Z", folded: { currency: "NZD", total: 182500.5, complete: true, currencies: [] } },
    kept: true,
    versions: [{ number: 1, keptAt: "2026-12-28T02:10:00Z" }],
    updatedAt: "2026-12-28T02:09:30Z",
    ...overrides,
  };
}

export const noFactFind = () =>
  factFind({ version: null, situation: null, needs: null, experience: null, goals: null, updatedAt: null });

/** An assessment above its ceiling, with a reason. */
export function assessment(overrides: Partial<MyAssessment> = {}) {
  return {
    id: assessmentId,
    statedOn: "2026-12-23",
    questionnaireVersion: 1,
    questionnaireName: "Starting example",
    answers: [
      { question: 1, kind: "Tolerance", text: "What matters most to you?", answer: 4, answerText: "Growth, even with ups and downs", score: 3, ceiling: null },
      { question: 8, kind: "Capacity", text: "When will you start spending it?", answer: 2, answerText: "In 3 to 5 years", score: null, ceiling: "Conservative" },
      { question: 10, kind: "Capacity", text: "How steady is your income?", answer: 1, answerText: "Not steady", score: null, ceiling: "Conservative" },
    ],
    score: 21,
    scoreProfile: "Growth",
    ceiling: "Conservative",
    ceilingFrom: [8, 10],
    workedOutProfile: "Conservative",
    profile: "Balanced",
    profileDescription: "Accepts some falls in value for moderate growth.",
    reason: "You will spend this money over twenty years.",
    note: "Answered by phone.",
    departure: "Higher",
    aboveCeiling: true,
    profileOnList: true,
    current: true,
    recordedAt: "2026-12-23T03:40:00Z",
    withdrawn: null,
    ...overrides,
  };
}

/** The profile that the answers give, with no ceiling. */
export const plainAssessment = (overrides: Partial<MyAssessment> = {}) =>
  assessment({ ceiling: null, ceilingFrom: [], profile: "Growth", departure: "None", aboveCeiling: false, reason: null, note: null, ...overrides });

export function riskProfile(current: ReturnType<typeof assessment> | null = plainAssessment(), earlier: MyRiskProfile["assessments"] = []) {
  return {
    current,
    assessments: [...(current ? [{ id: current.id, statedOn: current.statedOn, profile: current.profile, current: true }] : []), ...earlier],
  };
}

export function recommendation(overrides: Partial<MyRecommendation> = {}): MyRecommendation {
  return {
    id: "b7e1c9a4-3d52-4f06-9a8b-1c2d3e4f5a60",
    account: { id: accountId, name: "Savings" },
    action: "Assign",
    portfolio: {
      id: "11111111-aaaa-4000-8000-000000000001",
      name: "Growth 80/20",
      description: "Shares of large companies with some bonds.",
      objective: "Growth over ten years or more.",
      lines: [
        { instrumentId: "22222222-aaaa-4000-8000-000000000001", symbol: "VTI", name: "Total market fund", targetWeight: 80 },
        { instrumentId: "22222222-aaaa-4000-8000-000000000002", symbol: "NZB", name: "Bond fund", targetWeight: 20 },
      ],
      assetMix: { categories: [{ category: "InternationalEquities", share: 80 }], notCategorised: 20 },
    },
    heldPortfolio: null,
    goals: [{ id: "5c1e8a34-2f6b-4d09-b7a1-9e3d6c2f8a10", name: "Retire at 65" }],
    reasons: "The money is not needed for twenty years.",
    benefits: "Higher expected growth.",
    risks: "The value can fall by a third.",
    alternatives: "A bank account.",
    whatChanges: null,
    departureReason: null,
    profileMatch: "Named",
    ...overrides,
  };
}

/** The projection of goal-projections §1.1, with a part of the starting amount in an account. */
export function projection(overrides: Partial<MyProjection> = {}): MyProjection {
  return {
    goal: { id: "5c1e8a34-2f6b-4d09-b7a1-9e3d6c2f8a10", name: "Retire at 65", amount: { amount: 400000, currency: "NZD" }, targetDate: "2051-12-28" },
    currency: "NZD",
    accounts: [{ id: accountId, name: "Savings", value: 20000, complete: true }],
    otherAmount: 30000,
    contributionPerYear: 6000,
    returnProfile: "Growth",
    spendingYears: 25,
    result: {
      asOf: "2026-12-28",
      years: 25,
      startingAmount: 50000,
      startingComplete: true,
      assumptions: {
        version: 3,
        basis: "Our investment committee's view.",
        returnPercent: 4.5,
        inflationPercent: 2,
        contributionGrowthPercent: 3.5,
        spendingReturnPercent: 2.5,
      },
      projected: 326000,
      comparison: "Short",
      difference: -74000,
      weekly: 270,
    },
    ...overrides,
  };
}

export function adviceRecord(overrides: Partial<MyAdviceRecord> = {}): MyAdviceRecord {
  return {
    id: recordId,
    title: "Investing your savings",
    scope: { text: "How to invest your savings.", limits: "Only the portfolios of our firm.", explainedOn: "2026-12-20" },
    replaces: null,
    replacedBy: null,
    changeFromEarlier: null,
    factFind: { version: 1 },
    riskProfile: { profile: "Growth", profileDescription: "Accepts large falls in some years." },
    recommendations: [recommendation()],
    projections: [],
    otherAdvice: "Keep three months of spending at the bank.",
    given: { on: "2026-12-28", channel: "VideoCall", by: "Alex Adviser", adviser: "Blair Adviser" },
    decision: null,
    decisions: [],
    document: null,
    ...overrides,
  };
}

export function lineOf(record: MyAdviceRecord): MyAdviceLine {
  return {
    id: record.id,
    title: record.title,
    givenOn: record.given!.on,
    givenBy: record.given!.by,
    decision: record.decision?.outcome ?? null,
    replaced: record.replacedBy !== null,
  };
}

export const disclosureId = "c41d7e02-8a3f-4b65-9d10-2e6f7a8b9c01";
export const laterDisclosureId = "f09b3a16-5c2d-4e87-a1b4-6d7e8f9a0b12";

/** The first line of advice-disclosure §1.1: the first stage and the statement about the adviser, by email, acknowledged. */
export function disclosure(overrides: Partial<MyDisclosure> & { writtenOffered?: boolean | null } = {}) {
  return {
    id: disclosureId,
    givenOn: "2026-12-23",
    channel: "Email",
    inWriting: true,
    writtenOffered: null as boolean | null,
    firm: "North Advice Limited",
    statement: {
      version: 1,
      sections: [
        { section: "Products", stage: "NatureAndScope", text: "We give advice on our own model portfolios.\n\nWe give no advice on the products of another provider." },
        { section: "Limits", stage: "NatureAndScope", text: "We give no advice on insurance, loans or property." },
        { section: "Fees", stage: "NatureAndScope", text: "We charge no fee for the advice itself." },
        { section: "Conflicts", stage: "NatureAndScope", text: "We earn our advisory fee only on money that is held with us." },
      ],
    },
    advisoryFeeSchedules: [
      { currency: "NZD", effectiveFrom: "2026-01-18", bands: [{ from: 0, ratePercent: 1 }, { from: 500000, ratePercent: 0.75 }] },
    ],
    adviser: { name: "Alex Adviser", version: 1, financialAdviser: true, reliability: null },
    acknowledgement: { on: "2026-12-24", channel: "Email" },
    ...overrides,
  };
}

/** The second line of §1.1: the two sections of the second stage and nothing else. */
export const laterDisclosure = (overrides: Partial<MyDisclosure> & { writtenOffered?: boolean | null } = {}) =>
  disclosure({
    id: laterDisclosureId,
    givenOn: "2026-12-29",
    statement: {
      version: 1,
      sections: [
        { section: "Complaints", stage: "Advice", text: "Tell your adviser, or write to complaints@firm.example." },
        { section: "Duties", stage: "Advice", text: "We and our advisers must put your interests first." },
      ],
    },
    advisoryFeeSchedules: undefined,
    adviser: null,
    acknowledgement: null,
    ...overrides,
  });

function disclosureLineOf({ id, givenOn, channel, inWriting, writtenOffered, statement, adviser, acknowledgement }: ReturnType<typeof disclosure>) {
  return {
    id,
    givenOn,
    channel,
    inWriting,
    writtenOffered,
    statementVersion: statement?.version ?? null,
    sections: statement?.sections.map((item) => item.section) ?? [],
    adviser: adviser && { name: adviser.name, version: adviser.version },
    acknowledgedOn: acknowledgement?.on ?? null,
  } satisfies MyDisclosureLine & { writtenOffered: boolean | null };
}

export type AdviceWorld = {
  factFind: unknown;
  riskProfile: unknown;
  assessments: { id: string }[];
  records: MyAdviceRecord[];
  /** The lines in force, the latest first, as the server gives them. */
  disclosures: ReturnType<typeof disclosure>[];
  versions: Record<string, unknown>;
  account: Record<string, unknown>;
  /** The answer of `GET /accounts/{id}/portfolio`; a 404 while it is `null`. */
  portfolio: unknown;
};

export function adviceWorld(overrides: Partial<AdviceWorld> = {}): AdviceWorld {
  return {
    factFind: factFind(),
    riskProfile: riskProfile(),
    assessments: [assessment()],
    records: [adviceRecord()],
    disclosures: [laterDisclosure(), disclosure()],
    versions: { "1": factFind() },
    account: { id: accountId, name: "Savings", type: "Brokerage", custodyMode: "Custodial", currency: "NZD", cashBalance: 100, status: "Open" },
    portfolio: null,
    ...overrides,
  };
}

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), { status, headers: { "Content-Type": "application/json" } });
}

function answer(path: string, world: AdviceWorld): unknown {
  const own = path.replace("/users/me", "");
  const found = (item: unknown) => item ?? null;
  switch (path) {
    case "/users/me":
      return me;
    case "/users/me/fact-find":
      return world.factFind;
    case "/users/me/risk-profile":
      return world.riskProfile;
    case "/users/me/advice-records":
      return { items: world.records.map(lineOf), page: 1, pageSize: 20, totalCount: world.records.length };
    case "/users/me/disclosures":
      return { items: world.disclosures.map(disclosureLineOf) };
    case `/accounts/${accountId}`:
      return world.account;
    case `/accounts/${accountId}/portfolio`:
      return world.portfolio;
    case `/accounts/${accountId}/cash-balance`:
      return { accountId, currency: "NZD", cashBalance: 100 };
  }
  if (own.startsWith("/fact-find/versions/")) {
    return found(world.versions[own.replace("/fact-find/versions/", "")]);
  }
  if (own.startsWith("/risk-profile/assessments/")) {
    return found(world.assessments.find((item) => own.endsWith(item.id)));
  }
  if (own.startsWith("/advice-records/")) {
    return found(world.records.find((item) => own.endsWith(item.id)));
  }
  if (own.startsWith("/disclosures/")) {
    return found(world.disclosures.find((item) => own.endsWith(item.id)));
  }
  return null;
}

/** The app at a path, with the answers of a world, those of `files` by their path before them, every request it sent, as
 * "GET /path", and its store. */
export function renderAdvice(path: string, world = adviceWorld(), files: Record<string, (request: Request) => Response> = {}) {
  const requests: string[] = [];
  vi.stubGlobal("location", { origin: "http://localhost:3000", pathname: path, search: "", href: `http://localhost:3000${path}`, assign: vi.fn() });
  vi.stubGlobal(
    "fetch",
    vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const request = input instanceof Request ? input : new Request(new URL(String(input), "http://localhost:3000"), init);
      const called = new URL(request.url).pathname.replace(/^\/api/, "");
      requests.push(`${request.method} ${called}`);
      if (files[called]) {
        return files[called](request);
      }
      const body = answer(called, world);
      return body === null ? new Response("", { status: 404 }) : json(body);
    }),
  );
  const store = configureStore({
    reducer: { session: sessionSlice.reducer, [api.reducerPath]: api.reducer },
    middleware: (getDefault) => getDefault().concat(api.middleware),
  });
  const router = createMemoryRouter(appRoutes, { initialEntries: [path] });
  render(
    <Provider store={store}>
      <RouterProvider router={router} />
    </Provider>,
  );
  return { router, requests, store };
}

/** The section of a page under a heading of the second level. */
export async function section(name: string) {
  return (await screen.findByRole("heading", { level: 2, name })).closest("section") as HTMLElement;
}
