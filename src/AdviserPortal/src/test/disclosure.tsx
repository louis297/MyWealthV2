import { disclosureStatementRoute } from "@/features/disclosure/disclosureRoutes";
import type { DisclosureStatement, StatementSection, StatementVersion } from "@/features/disclosure/disclosureApi";
import type { CurrentUser } from "@/features/session/sessionSlice";
import type { Tenant } from "@/shared/types/tenant";
import { tenantId } from "@/test/advice";
import { renderPortal, tenant } from "@/test/dueDiligence";
import { json, type Handler } from "@/test/fees";

// The answers of advice-disclosure §8.1 and the versions of its §1.1, for the pages of adviser-portal-disclosure. Every
// text is invented.

export const statementPath = `/tenants/${tenantId}/disclosure-statement`;

export const texts = {
  Products: "We give advice on our own model portfolios.\n\nWe give no advice on the products of another provider.",
  Limits: "We give no advice on insurance, loans or property.",
  Fees: "We charge no fee for the advice itself.",
  Conflicts: "We earn our advisory fee only on money that is held with us.",
  Complaints: "Tell your adviser, or write to complaints@firm.example.",
  Duties: "We and our advisers must put your interests first.",
};
export const newFees = "We charge no fee for the advice itself. The rate on the first $500,000 rises on 1 April 2027.";
export const feesNote = "Our advisory fee on the first $500,000 rises from 1.00 % to 1.10 % a year from 1 April 2027.";

export const firstWrittenAt = "2026-12-21T03:00:00Z";
export const secondWrittenAt = "2027-03-10T01:50:00Z";
export const thirdWrittenAt = "2027-03-10T02:15:00Z";

function sections(changes: Partial<typeof texts> = {}, feesIn = 1): StatementSection[] {
  const now = { ...texts, ...changes };
  const first = (section: keyof typeof texts, changedIn = 1) => ({ section, stage: "NatureAndScope", text: now[section], changedIn });
  return [
    first("Products"),
    first("Limits"),
    { section: "Reliability", stage: "NatureAndScope", text: null, changedIn: null },
    first("Fees", feesIn),
    first("Conflicts"),
    { section: "Complaints", stage: "Advice", text: now.Complaints, changedIn: 1 },
    { section: "Duties", stage: "Advice", text: now.Duties, changedIn: 1 },
  ];
}

/** The three versions of §1.1, each as its own read gives it: the second changes the fees, the third a spelling. */
export const statementVersions: Record<string, StatementVersion> = {
  1: { version: 1, writtenAt: firstWrittenAt, changeNote: null, sections: sections({ Limits: "We give no advice on insurrance, loans or property." }) },
  2: {
    version: 2,
    writtenAt: secondWrittenAt,
    changeNote: feesNote,
    sections: sections({ Limits: "We give no advice on insurrance, loans or property.", Fees: newFees }, 2),
  },
  3: { version: 3, writtenAt: thirdWrittenAt, changeNote: null, sections: sections({ Fees: newFees }, 2) },
};

export const nzdRates = {
  currency: "NZD",
  effectiveFrom: "2026-01-18",
  bands: [
    { from: 0, ratePercent: 1 },
    { from: 500000, ratePercent: 0.75 },
  ],
};

const versionLines = [
  { version: 3, writtenAt: thirdWrittenAt, materialChanges: [], changeNote: null },
  { version: 2, writtenAt: secondWrittenAt, materialChanges: ["Fees"], changeNote: feesNote },
  { version: 1, writtenAt: firstWrittenAt, materialChanges: Object.keys(texts), changeNote: null },
];

/** The current statement while version `number` is the latest. */
export function statement(number: 1 | 2 | 3 = 3, overrides: Partial<DisclosureStatement> = {}): DisclosureStatement {
  return {
    ...statementVersions[number],
    advisoryFeeSchedules: [nzdRates],
    versions: versionLines.filter((line) => line.version <= number),
    ...overrides,
  };
}

/** A firm that has written none. */
export const noStatement: DisclosureStatement = {
  version: 0,
  writtenAt: null,
  changeNote: null,
  sections: sections().map((section) => ({ ...section, text: null, changedIn: null })),
  advisoryFeeSchedules: [],
  versions: [],
};

export type DisclosureWorld = { statement: DisclosureStatement };

export function disclosureWorld(overrides: Partial<DisclosureWorld> = {}): DisclosureWorld {
  return { statement: statement(), ...overrides };
}

export const notFound = () => json({ status: 404, title: "Not Found" }, 404);

/** The answers of the reads of adviser-portal-disclosure "Calls" from `w`, for GET only. */
export function disclosureReads(w: DisclosureWorld): Handler {
  return (request) => {
    if (request.method !== "GET") {
      return undefined;
    }
    const path = new URL(request.url).pathname.replace(/^\/api/, "");
    if (path === statementPath) {
      return json(w.statement);
    }
    if (path.startsWith(`${statementPath}/versions/`)) {
      const version = statementVersions[path.slice(`${statementPath}/versions/`.length)];
      return version && version.version <= w.statement.version ? json(version) : notFound();
    }
    return undefined;
  };
}

/** The routes of the cut, with the header and the tabs of a Customer and without the shell. */
const routes = [disclosureStatementRoute, { path: "/forbidden", element: <p>forbidden</p> }];

/** Renders the route of `path` for `me`, with `w` answering the reads and `handler` anything before them. */
export function renderDisclosure(
  me: CurrentUser,
  path: string,
  w: DisclosureWorld = disclosureWorld(),
  handler: Handler = () => undefined,
  signedInTenant: Tenant = tenant,
) {
  const reads = disclosureReads(w);
  return renderPortal(me, routes, path, async (request) => (await handler(request)) ?? reads(request), signedInTenant);
}
