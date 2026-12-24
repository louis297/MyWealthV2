import { adviserStatementRoutes, disclosureStatementRoute } from "@/features/disclosure/disclosureRoutes";
import { AdviserDetailPage } from "@/features/advisers/AdviserDetailPage";
import type {
  AdviserStatement,
  AdviserStatementVersion,
  CustomerDisclosures,
  DisclosureLine,
  DisclosureLineRow,
  DisclosureStatement,
  SectionDisclosure,
  StatementSection,
  StatementVersion,
} from "@/features/disclosure/disclosureApi";
import type { CurrentUser } from "@/features/session/sessionSlice";
import type { Tenant } from "@/shared/types/tenant";
import { adviceReads, adviceWorld, disclosuresPath, tenantId } from "@/test/advice";
import { customerRoutes, renderPortal, tenant } from "@/test/dueDiligence";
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

export const alexId = "aaaaaaaa-0000-4000-8000-000000000001";
export const alexRef = { id: alexId, name: "Alex Adviser" };
export const pat = { id: "11111111-1111-1111-1111-111111111111", name: "Pat Admin" };
export const adviserStatementPath = `/users/advisers/${alexId}/adviser-statement`;
export const event = "A finding of the Disciplinary Committee of 2026-02-03.\nSample text.";

export const alexPerson = {
  id: alexId,
  tenantId,
  name: alexRef.name,
  email: "alex@north.example",
  status: "active",
  rowVersion: "AAAA",
  created: "2026-01-01T00:00:00Z",
};

/** The two versions of what the firm states about Alex: a first with no event, and a material change with one. */
export const adviserStatementVersions: Record<string, AdviserStatementVersion> = {
  1: { adviser: alexRef, version: 1, financialAdviser: true, reliability: null, changedIn: 1, writtenBy: pat, writtenAt: firstWrittenAt },
  2: { adviser: alexRef, version: 2, financialAdviser: true, reliability: event, changedIn: 2, writtenBy: pat, writtenAt: secondWrittenAt },
};

const adviserVersionLines = [
  { version: 2, writtenAt: secondWrittenAt, material: true },
  { version: 1, writtenAt: firstWrittenAt, material: true },
];

/** The current statement about Alex while version `number` is the latest. */
export function adviserStatement(number: 1 | 2 = 2, overrides: Partial<AdviserStatement> = {}): AdviserStatement {
  return { ...adviserStatementVersions[number], versions: adviserVersionLines.filter((line) => line.version <= number), ...overrides };
}

/** An Adviser the firm has written nothing about. */
export const noAdviserStatement: AdviserStatement = {
  adviser: alexRef,
  version: 0,
  financialAdviser: null,
  reliability: null,
  changedIn: null,
  writtenBy: null,
  writtenAt: null,
  versions: [],
};

export const firstLineId = "c41d7e02-8a3f-4b65-9d10-2e6f7a8b9c01";
export const secondLineId = "f09b3a16-5c2d-4e87-a1b4-6d7e8f9a0b12";
export const withdrawnLineId = "7d20c5b8-1e9f-4a36-b0c7-5f8e9d1a2b34";

const firstStage = ["Products", "Limits", "Fees", "Conflicts"];

/** The two lines of §1.1, the latest day first. */
export const disclosureLines: DisclosureLineRow[] = [
  {
    id: secondLineId,
    givenOn: "2026-12-29",
    channel: "Email",
    inWriting: true,
    writtenOffered: null,
    statementVersion: 1,
    sections: ["Complaints", "Duties"],
    adviser: null,
    acknowledgedOn: null,
    withdrawn: false,
    recordedBy: alexRef,
    recordedAt: "2026-12-29T03:25:00Z",
  },
  {
    id: firstLineId,
    givenOn: "2026-12-23",
    channel: "Email",
    inWriting: true,
    writtenOffered: null,
    statementVersion: 1,
    sections: firstStage,
    adviser: { ...alexRef, version: 1 },
    acknowledgedOn: "2026-12-24",
    withdrawn: false,
    recordedBy: alexRef,
    recordedAt: "2026-12-23T04:10:00Z",
  },
];

/** A line that a TenantAdmin took back. */
export const withdrawnLine: DisclosureLineRow = {
  id: withdrawnLineId,
  givenOn: "2027-01-15",
  channel: "InPerson",
  inWriting: false,
  writtenOffered: true,
  statementVersion: 1,
  sections: ["Products"],
  adviser: null,
  acknowledgedOn: null,
  withdrawn: true,
  recordedBy: pat,
  recordedAt: "2027-01-15T02:00:00Z",
};

/** §8.1: the first line of §1.1 as the firm reads it, with the texts of version 1 and the rates of its day. */
export function disclosureLine(overrides: Partial<DisclosureLine> = {}): DisclosureLine {
  return {
    id: firstLineId,
    givenOn: "2026-12-23",
    channel: "Email",
    inWriting: true,
    writtenOffered: null,
    firm: "North Advisory",
    statement: {
      version: 1,
      sections: firstStage.map((section) => ({
        section,
        stage: "NatureAndScope",
        text: texts[section as keyof typeof texts],
      })),
    },
    advisoryFeeSchedules: [nzdRates],
    adviser: { ...alexRef, version: 1, financialAdviser: true, reliability: null },
    note: "Sent with the first email.",
    recordedBy: alexRef,
    recordedAt: "2026-12-23T04:10:00Z",
    acknowledgement: null,
    withdrawn: null,
    ...overrides,
  };
}

/** The entry of a section that a line of §1.1 gave at version 1. */
function sectionGiven(section: string): SectionDisclosure {
  const first = firstStage.includes(section);
  return {
    section,
    stage: first ? "NatureAndScope" : "Advice",
    state: "Given",
    changedIn: 1,
    given: first
      ? { lineId: firstLineId, statementVersion: 1, givenOn: "2026-12-23" }
      : { lineId: secondLineId, statementVersion: 1, givenOn: "2026-12-29" },
    changes: [],
    ...(section === "Fees" ? { feeScheduleChangedOn: null } : {}),
  };
}

const adviserGiven: CustomerDisclosures["adviser"] = {
  person: alexRef,
  version: 1,
  financialAdviser: true,
  reliability: null,
  state: "Given",
  changedIn: 1,
  given: { lineId: firstLineId, adviserVersion: 1, givenOn: "2026-12-23" },
};

/** §1.1 on 2026-12-29: both lines are recorded, and version 1 is the current one. */
export function allGiven(overrides: Partial<CustomerDisclosures> = {}): CustomerDisclosures {
  return {
    statementVersion: 1,
    natureAndScope: "Complete",
    advice: "Complete",
    sections: [...firstStage, "Complaints", "Duties"].map(sectionGiven),
    adviser: adviserGiven,
    lines: disclosureLines,
    ...overrides,
  };
}

/** §1.1 on 2026-12-22: version 1 is written, and the Customer was given nothing. */
export function nothingGiven(overrides: Partial<CustomerDisclosures> = {}): CustomerDisclosures {
  const { sections, adviser } = allGiven();
  return allGiven({
    natureAndScope: "Incomplete",
    advice: "Incomplete",
    sections: sections.map((section) => ({ ...section, state: "NotGiven", given: null })),
    adviser: { ...adviser, state: "NotGiven", given: null },
    lines: [],
    ...overrides,
  });
}

/** §8.1, 2027-03-11: the fees changed materially in version 2, after they were given. */
export function feesChanged(overrides: Partial<CustomerDisclosures> = {}, fees: Partial<SectionDisclosure> = {}): CustomerDisclosures {
  return allGiven({
    statementVersion: 3,
    natureAndScope: "Incomplete",
    sections: allGiven().sections.map((section) =>
      section.section === "Fees"
        ? {
            ...section,
            state: "Changed",
            changedIn: 2,
            changes: [{ version: 2, writtenAt: secondWrittenAt, changeNote: feesNote }],
            ...fees,
          }
        : section,
    ),
    ...overrides,
  });
}

/** The firm of the fixtures with its setting on (advice-disclosure R30). */
export const askingTenant: Tenant = { ...tenant, disclosure: { adviceNeedsDisclosure: true } };

export type DisclosureWorld = { statement: DisclosureStatement; adviserStatement: AdviserStatement; disclosures: CustomerDisclosures; line: DisclosureLine };

export function disclosureWorld(overrides: Partial<DisclosureWorld> = {}): DisclosureWorld {
  return { statement: statement(), adviserStatement: adviserStatement(), disclosures: feesChanged(), line: disclosureLine(), ...overrides };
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
    if (path === `/users/advisers/${alexId}`) {
      return json(alexPerson);
    }
    if (path === adviserStatementPath) {
      return json(w.adviserStatement);
    }
    if (path === "/users/me/adviser-statement") {
      const { writtenBy: _writtenBy, ...mine } = w.adviserStatement;
      return json(mine);
    }
    if (path.startsWith(`${adviserStatementPath}/versions/`)) {
      const version = adviserStatementVersions[path.slice(`${adviserStatementPath}/versions/`.length)];
      return version && version.version <= w.adviserStatement.version ? json(version) : notFound();
    }
    if (path.startsWith(`${disclosuresPath}/`)) {
      return path === `${disclosuresPath}/${w.line.id}` ? json(w.line) : notFound();
    }
    return adviceReads(adviceWorld({ disclosures: w.disclosures }))(request);
  };
}

/** The routes of the cut, with the header and the tabs of a Customer and without the shell. */
const routes = [
  disclosureStatementRoute,
  { path: "/advisers/:id", element: <AdviserDetailPage /> },
  ...adviserStatementRoutes.map((route) => ({ ...route, path: `/advisers/${route.path}` })),
  ...customerRoutes,
  { path: "/forbidden", element: <p>forbidden</p> },
];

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
