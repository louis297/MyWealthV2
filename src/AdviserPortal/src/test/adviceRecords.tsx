import type {
  AdviceDecision,
  AdvicePortfolio,
  AdviceRecord,
  AdviceRecordLine,
  GoalProjection,
  ProjectionAssumptions,
  ProjectionResult,
  Recommendation,
} from "@/features/advice/adviceRecordsApi";
import type { CurrentUser } from "@/features/session/sessionSlice";
import type { Tenant } from "@/shared/types/tenant";
import {
  type AdviceWorld,
  advicePath,
  adviceReads,
  adviceWorld,
  assessmentId,
  customer,
  customerId,
  factFind,
  factFindPath,
  homeGoalId,
  retireGoalId,
  tenantId,
} from "@/test/advice";
import { customerRoutes, renderPortal, tenant } from "@/test/dueDiligence";
import { json, type Handler } from "@/test/fees";

// The items of advice-records §8.1, for the tests of the advice records.

export const recordsPath = `/users/customers/${customerId}/advice-records`;

export const givenId = "0d3b7a51-9c2e-4f80-8a16-5e4d2c7b9f03";
export const openId = "5a7c9e1f-3b2d-4c6e-8f10-2a4b6c8d0e1f";
export const reviewId = "c1d2e3f4-5a6b-4c7d-8e9f-0a1b2c3d4e5f";
export const withdrawnRecordId = "9e8d7c6b-5a49-4382-8716-05f4e3d2c1b0";
export const recommendationId = "b7e1c9a4-3d52-4f06-9a8b-1c2d3e4f5a60";
export const secondRecommendationId = "e2a6f0c8-71b3-4d95-a4e7-9b8c7d6e5f41";
export const savingsAccountId = "6f1d2c3b-4a59-4e78-8b6c-7d8e9f0a1b2c";
export const travelAccountId = "7a2e3d4c-5b6a-4f89-9c7d-8e9f0a1b2c3d";
/** An External account, and one in another currency: a projection counts either, a recommendation none. */
export const elsewhereAccountId = "8b3f4e5d-6c7b-4a90-8d8e-9f0a1b2c3d4e";
export const dollarAccountId = "9c4a5f6e-7d8c-4b01-9e9f-0a1b2c3d4e5f";
export const growthId = "11111111-aaaa-4000-8000-000000000001";
export const balancedId = "11111111-aaaa-4000-8000-000000000002";
export const incomeId = "11111111-aaaa-4000-8000-000000000003";
export const retiredId = "11111111-aaaa-4000-8000-000000000004";

const alex = { id: "aaaaaaaa-0000-4000-8000-000000000001", name: "Alex Adviser" };
const blair = { id: "aaaaaaaa-0000-4000-8000-000000000002", name: "Blair Adviser" };

export function advicePortfolio(overrides: Partial<AdvicePortfolio> = {}): AdvicePortfolio {
  return {
    id: growthId,
    name: "Growth 80/20",
    baseCurrency: "NZD",
    description: "Shares of large companies, with a fifth in bonds.",
    objective: "Growth over ten years or more.",
    suitedProfiles: [{ name: "Growth", onList: true }],
    purposeStatedAt: "2026-12-23T02:40:00Z",
    purposeStatedBy: blair,
    lines: [
      { instrumentId: "22222222-aaaa-4000-8000-000000000001", symbol: "VTI", name: "Total market fund", targetWeight: 80, sortOrder: 0, assetCategories: [{ category: "InternationalEquities", percent: 100 }] },
      { instrumentId: "22222222-aaaa-4000-8000-000000000002", symbol: "NZB", name: "Bond fund", targetWeight: 20, sortOrder: 1, assetCategories: [] },
    ],
    assetMix: { categories: [{ category: "InternationalEquities", share: 80 }], notCategorised: 20, growthShare: null },
    ...overrides,
  };
}

/** The portfolios of the firm as `GET /portfolios` lists them. */
export const portfolios = [
  { ...advicePortfolio(), isActive: true },
  { ...advicePortfolio({ id: balancedId, name: "Balanced model", suitedProfiles: [{ name: "Balanced", onList: true }, { name: "Growth", onList: true }] }), isActive: true },
  { ...advicePortfolio({ id: incomeId, name: "Income model", suitedProfiles: [] }), isActive: true },
  { ...advicePortfolio({ id: retiredId, name: "Retired model" }), isActive: false },
];

export function recommendation(overrides: Partial<Recommendation> = {}): Recommendation {
  return {
    id: recommendationId,
    account: null,
    action: "Assign",
    portfolio: advicePortfolio(),
    heldPortfolio: null,
    goals: [{ id: retireGoalId, name: "Retire at 65" }],
    reasons: "You will not need this money for 25 years.",
    benefits: "Higher expected growth over 25 years.",
    risks: "The value can fall by a third or more in a bad year.",
    alternatives: "Balanced model: smaller falls, and less growth.",
    whatChanges: null,
    departureReason: null,
    profileMatch: "Named",
    missing: [],
    ...overrides,
  };
}

export const projectionResult: ProjectionResult = {
  asOf: "2026-12-29",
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
};

/** The projection of goal-projections §1.1, with a part of the starting amount in an account. */
export function goalProjection(overrides: Partial<GoalProjection> = {}): GoalProjection {
  return {
    goal: { id: retireGoalId, name: "Retire at 65", amount: { amount: 400000, currency: "NZD" }, targetDate: "2051-12-29" },
    currency: "NZD",
    accounts: [{ id: savingsAccountId, name: "Savings", value: 20000, complete: true }],
    otherAmount: 30000,
    contributionPerYear: 6000,
    returnProfile: "Growth",
    spendingYears: 25,
    missing: [],
    result: projectionResult,
    ...overrides,
  };
}

/** goal-projections §8.1: Balanced has no return. */
export const projectionAssumptions: ProjectionAssumptions = {
  version: 3,
  starting: false,
  createdAt: "2026-12-22T02:13:00Z",
  basis: "Our investment committee's view.",
  inflationPercent: 2,
  contributionGrowthPercent: 3.5,
  spendingReturnPercent: 2.5,
  returns: [
    { profile: "Defensive", percent: 1.5, onList: true },
    { profile: "Growth", percent: 4.5, onList: true },
  ],
  profilesWithoutReturn: ["Balanced"],
};

export const accepted: AdviceDecision = {
  outcome: "Accepted",
  decidedOn: "2026-12-31",
  channel: "Phone",
  understanding: "They described the fall of a third in their own words.",
  note: null,
  recordedBy: alex,
  recordedAt: "2026-12-31T01:05:00Z",
};

/** A given record with no decision. */
export function givenRecord(overrides: Partial<AdviceRecord> = {}): AdviceRecord {
  return {
    id: givenId,
    status: "Given",
    title: "Investing your savings for retirement",
    scope: { text: "An investment plan for the savings.", limits: "We give no advice on insurance.", explainedOn: "2026-12-23" },
    replaces: null,
    replacedBy: null,
    changeFromEarlier: null,
    factFind: { version: 1, missing: [] },
    riskProfile: {
      assessmentId,
      statedOn: "2026-12-23",
      profile: "Growth",
      profileDescription: "Accepts large falls in value in some years for higher growth over a long time.",
      withdrawn: false,
    },
    netWorth: { asOf: "2026-12-29T03:20:00Z", folded: { currency: "NZD", total: 182500.5, complete: true, currencies: [] } },
    recommendations: [recommendation()],
    projections: [],
    otherAdvice: "Keep three months of spending at the bank.",
    conduct: { conflicts: "Our firm earns its advisory fee on what is held here.", extraCare: null },
    missing: [],
    disclosure: { natureAndScope: "Complete" },
    given: { on: "2026-12-29", channel: "Email", at: "2026-12-29T03:20:00Z", by: alex, adviser: blair },
    decision: null,
    decisions: [],
    withdrawn: null,
    document: null,
    updatedBy: alex,
    updatedAt: "2026-12-29T03:12:00Z",
    rowVersion: "AAAAAAAAC1E=",
    ...overrides,
  };
}

/** A record in preparation that lacks nothing. */
export function openRecord(overrides: Partial<AdviceRecord> = {}): AdviceRecord {
  return givenRecord({
    id: openId,
    status: "InPreparation",
    title: "A first plan",
    netWorth: null,
    given: null,
    rowVersion: "AAAAAAAAC2E=",
    ...overrides,
  });
}

/** What the platform can still ask for, all of it on one record: every name of advice-records R22 and R23. */
export function lackingRecord(): AdviceRecord {
  return openRecord({
    scope: null,
    otherAdvice: null,
    conduct: null,
    riskProfile: null,
    factFind: null,
    replaces: { id: givenId, title: "Investing your savings for retirement", givenOn: "2026-12-29" },
    missing: ["Scope", "ScopeExplainedOn", "Content", "ChangeFromEarlier", "Replaces"],
    recommendations: [
      recommendation({
        account: { id: savingsAccountId, name: "Savings", currency: "NZD" },
        action: "Change",
        heldPortfolio: { id: balancedId, name: "Balanced model" },
        reasons: null,
        benefits: null,
        risks: null,
        alternatives: null,
        profileMatch: "NotNamed",
        missing: ["Reasons", "Risks", "WhatChanges", "DepartureReason", "Account", "Portfolio", "Goals"],
      }),
    ],
  });
}

export function withdrawnRecord(): AdviceRecord {
  return givenRecord({
    id: withdrawnRecordId,
    status: "Withdrawn",
    title: "Given in error",
    withdrawn: { by: blair, at: "2027-01-02T01:00:00Z", note: "Given under the wrong customer." },
  });
}

/** The line of a list for a record. */
export function lineOf(record: AdviceRecord): AdviceRecordLine {
  return {
    id: record.id,
    customer: { id: customerId, name: customer.name },
    status: record.status,
    title: record.title,
    givenOn: record.given?.on ?? null,
    givenBy: record.given?.by.name ?? null,
    recommendations: record.recommendations.length,
    profileMatches: [...new Set(record.recommendations.flatMap((item) => (item.profileMatch ? [item.profileMatch] : [])))],
    decision: record.decision?.outcome ?? null,
    disclosure: record.disclosure?.natureAndScope ?? null,
    replaced: record.replacedBy !== null,
    updatedAt: record.updatedAt,
  };
}

export function recordRoute(id: string, rest = "") {
  return `${advicePath}/records/${id}${rest}`;
}

const page = (items: unknown[]) => json({ items, page: 1, pageSize: 100, totalCount: items.length });

/** The Advisers of the firm as `GET /users/advisers` lists them: the Customer's own, one who left and one more. */
export const firmAdvisers = [
  { id: customer.adviserId, name: "Alex Adviser", status: "active" },
  { id: "aaaaaaaa-0000-4000-8000-000000000002", name: "Bo Former", status: "disabled" },
  { id: "aaaaaaaa-0000-4000-8000-000000000003", name: "Cass Colleague", status: "active" },
];

export type RecordWorld = AdviceWorld & { records: AdviceRecord[] };

export function recordWorld(records: AdviceRecord[] = [givenRecord()], overrides: Partial<AdviceWorld> = {}): RecordWorld {
  return { ...adviceWorld(overrides), records };
}

/** The answers of the reads of adviser-portal-advice-records "Calls" from `w`, for GET only, and those of the tab. */
export function recordReads(w: RecordWorld): Handler {
  const reads = adviceReads(w);
  return (request) => {
    if (request.method !== "GET") {
      return undefined;
    }
    const url = new URL(request.url);
    const path = url.pathname.replace(/^\/api/, "");
    if (path === recordsPath || path === "/advice-records") {
      const status = url.searchParams.get("status");
      return page(w.records.filter((record) => !status || record.status === status).map(lineOf));
    }
    if (path.startsWith(`${recordsPath}/`)) {
      const record = w.records.find((item) => path === `${recordsPath}/${item.id}`);
      return record ? json(record) : json({ status: 404, title: "Not Found" }, 404);
    }
    if (path.startsWith(`${factFindPath}/versions/`)) {
      return path.endsWith("/versions/1")
        ? json({ ...factFind(), kept: true, versions: [{ number: 2, keptAt: null }, { number: 1, keptAt: "2026-12-29T03:20:00Z" }] })
        : json({ status: 404, title: "Not Found" }, 404);
    }
    if (path === "/accounts") {
      const mode = url.searchParams.get("custodyMode");
      return page(
        [
          { id: savingsAccountId, name: "Savings", customerId, custodyMode: "Custodial", currency: "NZD", status: "Open" },
          { id: travelAccountId, name: "Travel", customerId, custodyMode: "Custodial", currency: "NZD", status: "Open" },
          { id: elsewhereAccountId, name: "Shares elsewhere", customerId, custodyMode: "External", currency: "NZD", status: "Open" },
          { id: dollarAccountId, name: "Dollars", customerId, custodyMode: "External", currency: "USD", status: "Open" },
        ].filter((account) => !mode || account.custodyMode === mode),
      );
    }
    if (path === `/tenants/${tenantId}/projection-assumptions`) {
      return json(projectionAssumptions);
    }
    if (path === "/portfolios") {
      return page(portfolios);
    }
    if (path === "/users/advisers") {
      return page(firmAdvisers);
    }
    return reads(request);
  };
}

/** Renders the customer page at `path` for `me`, with `w` answering the reads and `handler` anything before them. */
export function renderRecords(
  me: CurrentUser,
  path: string = advicePath,
  w: RecordWorld = recordWorld(),
  handler: Handler = () => undefined,
  signedInTenant: Tenant = tenant,
) {
  const reads = recordReads(w);
  return renderPortal(me, customerRoutes, path, async (request) => (await handler(request)) ?? reads(request), signedInTenant);
}

export { homeGoalId, retireGoalId };
