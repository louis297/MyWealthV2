import type { AdviceReviewRead, AdviceReviewReason, NoNewAdviceDecision } from "@/features/adviceReview/adviceReviewApi";
import { adviser, assessmentId, customerId } from "@/test/advice";
import { balancedId, givenId, recommendationId, savingsAccountId } from "@/test/adviceRecords";

// The answers of advice-review §8.1, for the pages of adviser-portal-advice-records "The review of advice".

export const alex = { id: adviser().id, name: "Alex Adviser" };
export const adviceDecisionId = "dec20000-0000-4000-8000-000000000001";
export const portfolioRef = { id: balancedId, name: "Balanced" };
export const givenRef = { id: givenId, title: "Investing your savings for retirement", givenOn: "2026-12-29" };
export const savingsRef = { id: savingsAccountId, name: "Savings" };

/** An open reason about a record, from the platform's check. */
export function adviceReason(overrides: Partial<AdviceReviewReason> = {}): AdviceReviewReason {
  return {
    id: "ad000000-0000-4000-8000-000000000001",
    kind: "FactFindChanged",
    status: "Open",
    raisedAt: "2027-05-03T16:00:00Z",
    raisedBy: null,
    note: null,
    adviceRecord: givenRef,
    account: null,
    detail: { fromVersion: 1, toVersion: 2 },
    closed: null,
    ...overrides,
  };
}

/** An open reason about the Customer, raised by a person. */
export function adviceHandReason(overrides: Partial<AdviceReviewReason> = {}): AdviceReviewReason {
  return adviceReason({
    id: "ad000000-0000-4000-8000-000000000002",
    kind: "RaisedByPerson",
    raisedAt: "2027-05-04T01:00:00Z",
    raisedBy: alex,
    note: "Sample data: an invented reason.",
    adviceRecord: null,
    detail: null,
    ...overrides,
  });
}

/** An open reason about the assignment of an account. */
export function accountReason(overrides: Partial<AdviceReviewReason> = {}): AdviceReviewReason {
  return adviceReason({
    id: "ad000000-0000-4000-8000-000000000003",
    kind: "AssignedWithoutAdvice",
    adviceRecord: null,
    account: savingsRef,
    detail: { portfolio: portfolioRef },
    ...overrides,
  });
}

/** An open reason about a record and an assignment. */
export function suitedReason(overrides: Partial<AdviceReviewReason> = {}): AdviceReviewReason {
  return adviceReason({
    id: "ad000000-0000-4000-8000-000000000004",
    kind: "SuitedProfilesChanged",
    account: savingsRef,
    detail: { recommendation: recommendationId, portfolio: portfolioRef, from: ["Balanced"], to: ["Growth", "Aggressive"] },
    ...overrides,
  });
}

export const jordan = { id: customerId, name: "Jordan Lee" };

/** The review of a Customer who is due for every kind of subject: a record, an account, both, and the Customer. */
export function adviceReviewRead(overrides: Partial<AdviceReviewRead> = {}): AdviceReviewRead {
  return {
    due: true,
    dueSince: "2027-05-03T16:00:00Z",
    checkedAt: "2027-05-05T16:00:00Z",
    lastDecisionAt: null,
    reasons: [adviceReason(), adviceHandReason(), accountReason(), suitedReason()],
    records: [{ ...givenRef, lastReviewedOn: "2026-12-29", nextReviewOn: "2027-12-29" }],
    riskProfile: { assessmentId, profile: "Growth", statedOn: "2026-12-23", reviewOn: "2029-12-23" },
    ...overrides,
  };
}

/** The same Customer with no open reason. */
export function adviceNotDue(overrides: Partial<AdviceReviewRead> = {}): AdviceReviewRead {
  return adviceReviewRead({ due: false, dueSince: null, reasons: [], ...overrides });
}

export function noNewAdvice(overrides: Partial<NoNewAdviceDecision> = {}): NoNewAdviceDecision {
  return {
    id: adviceDecisionId,
    by: alex,
    at: "2027-05-18T01:10:00Z",
    note: "Sample data: an invented review.",
    reasons: [adviceReason().id, adviceHandReason().id],
    factFindVersion: 2,
    assessment: assessmentId,
    ...overrides,
  };
}
