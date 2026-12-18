import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import {
  checksEvidence,
  completedFirstPayment,
  electronicVerification,
  identityCheck,
  admin,
  approval,
  approved,
  handReason,
  noUpdateDecision,
  reviewRead,
  copyId,
  customerId,
  enhancedPart,
  enhancedRecord,
  evidence,
  hit,
  passport,
  passportId,
  renderDueDiligence,
  saleAgreement,
  saleAgreementId,
  screeningParty,
  screeningRead,
  sourceOfFunds,
  sourceOfWealth,
  sourceVerification,
  submissionItem,
  verification,
  world,
  jamieId,
  robinId,
  trustEnhanced,
  trusteeCompanyId,
  trustEvidence,
  trustRecord,
  trustStructure,
} from "@/test/dueDiligence";
import { json, stubBrowser } from "@/test/fees";
import { relianceVerification, relianceVerificationId } from "@/test/reliance";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

const tabPath = `/customers/${customerId}/due-diligence`;
const dd = `/users/customers/${customerId}/due-diligence`;
const fullNumber = "LA1234567";
const copyBytes = "COPY-OF-A-PASSPORT";

/** adviser-portal-due-diligence "What stays in the browser": DB1 to DB5 (DD27). */
describe("what stays in the browser (adviser-portal-due-diligence DB1-DB5, DD27)", () => {
  const consoleCalls: unknown[][] = [];

  beforeEach(() => {
    stubBrowser(tabPath);
    consoleCalls.length = 0;
    for (const method of ["log", "info", "warn", "error", "debug"] as const) {
      vi.spyOn(console, method).mockImplementation((...args: unknown[]) => {
        consoleCalls.push(args);
      });
    }
    vi.stubGlobal("URL", Object.assign(URL, { createObjectURL: vi.fn(() => "blob:http://localhost:3000/copy"), revokeObjectURL: vi.fn() }));
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("keeps no value of a record in storage, the address, a cookie or the console, and no full number or copy in the cache of reads", async () => {
    const title = document.title;
    const { router, store } = renderDueDiligence(admin(), tabPath, world({ record: { ...world().record, submission: { number: 1, status: "Approved", submittedBy: null, submittedAt: null, returned: null, decision: approval } } }), (request) => {
      const path = new URL(request.url).pathname;
      if (path === `/api${dd}/documents/${passportId}`) {
        return json(passport({ number: fullNumber }));
      }
      if (path === `/api${dd}/documents/${passportId}/files/${copyId}/content`) {
        return new Response(new TextEncoder().encode(copyBytes), { status: 200 });
      }
      if (path === `/api${dd}/documents/${passportId}/reads`) {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (request.method === "PUT") {
        return problem409();
      }
      return undefined;
    });

    await screen.findByRole("heading", { name: "Particulars" });
    await router.navigate(`${tabPath}/edit`);
    await router.navigate(`${tabPath}/documents/${passportId}`);
    fireEvent.click(await screen.findByRole("button", { name: "Show number" }));
    expect(await screen.findByText(fullNumber)).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Open" }));
    await screen.findByRole("img");
    await router.navigate(`${tabPath}/submissions/1`);
    await router.navigate(tabPath);
    await screen.findByRole("heading", { name: "Particulars" });

    const kept = [
      ...Object.keys(localStorage).map((key) => `${key}=${localStorage.getItem(key)}`),
      ...Object.keys(sessionStorage).map((key) => `${key}=${sessionStorage.getItem(key)}`),
      document.cookie,
      `${router.state.location.pathname}${router.state.location.search}${router.state.location.hash}`,
      JSON.stringify(consoleCalls),
    ].join("\n");
    for (const value of ["Lee", "1984-03-17", "Kelburn", passport().number!, fullNumber, approval.note!, approval.riskRatingReason!]) {
      expect(kept).not.toContain(value);
    }
    const cache = JSON.stringify(store.getState().api);
    expect(cache).not.toContain(fullNumber);
    expect(cache).not.toContain(copyBytes);
    expect(document.title).toBe(title);
  });

  it("reads the tab again when it is opened again (DB5)", async () => {
    const { router, requests } = renderDueDiligence(admin(), tabPath);

    await screen.findByRole("heading", { name: "Particulars" });
    const reads = () => requests.filter((request) => new URL(request.url).pathname === `/api${dd}`).length;
    const first = reads();
    await router.navigate(`/customers/${customerId}`);
    await screen.findByRole("heading", { name: "Accounts" });
    await router.navigate(tabPath);
    await waitFor(() => expect(reads()).toBeGreaterThan(first));
  });

  it("keeps no reason of the enhanced part, text of a source or note of a verification of one in storage, the address, a cookie or the console (ED17)", async () => {
    const title = document.title;
    const w = world({
      record: enhancedRecord(),
      evidence: evidence([passport(), saleAgreement()], [verification(), sourceVerification()]),
      items: [submissionItem({ level: "Enhanced", enhanced: enhancedPart, relationship: enhancedRecord().relationship })],
    });
    const { router } = renderDueDiligence(admin(), tabPath, w, (request) =>
      request.method === "PUT" || request.method === "POST" ? problem409() : undefined,
    );

    await screen.findByRole("heading", { name: "Level of due diligence" });
    await router.navigate(`${tabPath}/edit`);
    fireEvent.click(await screen.findByRole("button", { name: "Save" }));
    await screen.findByText("This row changed. Reload and try again.");
    await router.navigate(`${tabPath}/verifications/new`);
    fireEvent.click(await screen.findByLabelText("Source of wealth"));
    fireEvent.click(screen.getByRole("button", { name: "Save" }));
    await screen.findByText("The record changed. Check the particulars below, then save again.");
    await router.navigate(`${tabPath}/documents/${saleAgreementId}`);
    await screen.findByRole("heading", { name: "Sale agreement" });
    await router.navigate(`${tabPath}/submissions/1`);
    await screen.findByRole("heading", { name: "Submission 1" });
    await router.navigate(tabPath);
    await screen.findByRole("heading", { name: "Level of due diligence" });

    const kept = [
      ...Object.keys(localStorage).map((key) => `${key}=${localStorage.getItem(key)}`),
      ...Object.keys(sessionStorage).map((key) => `${key}=${sessionStorage.getItem(key)}`),
      document.cookie,
      `${router.state.location.pathname}${router.state.location.search}${router.state.location.hash}`,
      JSON.stringify(consoleCalls),
    ].join("\n");
    for (const value of [enhancedPart.reason, sourceOfWealth, sourceOfFunds, sourceVerification().note!, "Example Street"]) {
      expect(kept).not.toContain(value);
    }
    expect(document.title).toBe(title);
  });
});

describe("what stays in the browser of the screening (adviser-portal-due-diligence-screening SC19)", () => {
  const consoleCalls: unknown[][] = [];

  beforeEach(() => {
    stubBrowser(tabPath);
    consoleCalls.length = 0;
    for (const method of ["log", "info", "warn", "error", "debug"] as const) {
      vi.spyOn(console, method).mockImplementation((...args: unknown[]) => {
        consoleCalls.push(args);
      });
    }
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("keeps no hit, note or text of an own search in storage, the address, a cookie or the console", async () => {
    const title = document.title;
    const entry = hit({ name: "Sam Rivers", detail: "Sample entry: a former deputy minister of a sample state." });
    const note = "The entry is born in 1961 and our customer in 1984.";
    const searched = "Searched the sample consolidated list for the full name.";
    const w = world({
      screening: screeningRead({ screened: false, parties: [screeningParty({ screened: false, hits: [entry] })] }),
      firmHits: [{ ...entry, actions: undefined, customer: { id: customerId, name: "Jordan Lee" } }],
    });
    const { router } = renderDueDiligence(admin(), `${tabPath}/screening`, w, (request) =>
      request.method === "POST" ? problem409() : undefined,
    );

    fireEvent.click(await screen.findByRole("button", { name: "Not a match" }));
    fireEvent.change(await screen.findByRole("textbox"), { target: { value: note } });
    fireEvent.click(screen.getAllByRole("button", { name: "Not a match" }).at(-1)!);
    await screen.findByText("This row changed. Reload and try again.");
    await router.navigate(`${tabPath}/parties/${w.record.parties[0].id}/screenings/new`);
    fireEvent.change(await screen.findByLabelText("What you searched"), { target: { value: searched } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));
    await screen.findByText("The record changed. Check the name and the date of birth below, then save again.");
    await router.navigate(tabPath);
    await screen.findByRole("heading", { name: "Particulars" });

    const kept = [
      ...Object.keys(localStorage).map((key) => `${key}=${localStorage.getItem(key)}`),
      ...Object.keys(sessionStorage).map((key) => `${key}=${sessionStorage.getItem(key)}`),
      document.cookie,
      `${router.state.location.pathname}${router.state.location.search}${router.state.location.hash}`,
      JSON.stringify(consoleCalls),
    ].join("\n");
    for (const value of ["Sam Rivers", entry.detail!, entry.listName, "1961-05-02", note, searched]) {
      expect(kept).not.toContain(value);
    }
    expect(document.title).toBe(title);
  });

  it("reads the Screening page again when it is opened again (DB5)", async () => {
    const { router, requests } = renderDueDiligence(admin(), `${tabPath}/screening`);

    await screen.findByRole("heading", { name: "Provider" });
    const reads = () => requests.filter((request) => new URL(request.url).pathname === `/api${dd}/screening`).length;
    const first = reads();
    await router.navigate(tabPath);
    await screen.findByRole("heading", { name: "Particulars" });
    await router.navigate(`${tabPath}/screening`);
    await waitFor(() => expect(reads()).toBeGreaterThan(first));
  });
});

describe("what stays in the browser of the review (adviser-portal-due-diligence-review RV15)", () => {
  const consoleCalls: unknown[][] = [];
  const reviewPath = `${tabPath}/review`;

  beforeEach(() => {
    stubBrowser(reviewPath);
    consoleCalls.length = 0;
    for (const method of ["log", "info", "warn", "error", "debug"] as const) {
      vi.spyOn(console, method).mockImplementation((...args: unknown[]) => {
        consoleCalls.push(args);
      });
    }
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("keeps no note of a reason or of a no-update decision in storage, the address, a cookie or the console", async () => {
    const title = document.title;
    const readNote = "Sample data: the customer said they are moving to Sydney in March.";
    const decisionNote = "Sample data: particulars confirmed by phone; nothing changes.";
    const raisedNote = "Sample data: the customer changed employer.";
    const typedDecision = "Sample data: looked at the bank account names again.";
    const w = world({
      record: approved(),
      review: reviewRead({ reasons: [handReason({ note: readNote })] }),
      decisions: [noUpdateDecision({ note: decisionNote })],
    });
    const { router } = renderDueDiligence(admin(), reviewPath, w, (request) =>
      request.method === "POST" ? json({ status: 400, title: "Bad Request", errors: { Status: ["The customer has no approved due diligence record."] } }, 400) : undefined,
    );

    expect(await screen.findByText(readNote)).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Show no-update decisions" }));
    expect(await screen.findByText(decisionNote)).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Raise a reason" }));
    fireEvent.change(await screen.findByRole("textbox"), { target: { value: raisedNote } });
    fireEvent.click(screen.getAllByRole("button", { name: "Raise a reason" }).at(-1)!);
    await screen.findByText("The customer has no approved due diligence record.");

    fireEvent.click(screen.getByRole("checkbox", { name: readNote }));
    fireEvent.click(screen.getByRole("button", { name: "No update needed" }));
    fireEvent.change(await screen.findByRole("textbox"), { target: { value: typedDecision } });
    fireEvent.click(screen.getAllByRole("button", { name: "No update needed" }).at(-1)!);
    await waitFor(() => expect(screen.getAllByText("The customer has no approved due diligence record.").length).toBeGreaterThan(0));
    await router.navigate(tabPath);
    await screen.findByRole("heading", { name: "Particulars" });

    const kept = [
      ...Object.keys(localStorage).map((key) => `${key}=${localStorage.getItem(key)}`),
      ...Object.keys(sessionStorage).map((key) => `${key}=${sessionStorage.getItem(key)}`),
      document.cookie,
      `${router.state.location.pathname}${router.state.location.search}${router.state.location.hash}`,
      JSON.stringify(consoleCalls),
    ].join("\n");
    for (const value of [readNote, decisionNote, raisedNote, typedDecision]) {
      expect(kept).not.toContain(value);
    }
    expect(document.title).toBe(title);
  });

  it("reads the Review page again when it is opened again (DB5)", async () => {
    const { router, requests } = renderDueDiligence(admin(), reviewPath, world({ record: approved(), review: reviewRead() }));

    await screen.findByRole("heading", { name: "Summary" });
    const reads = () => requests.filter((request) => new URL(request.url).pathname === `/api${dd}/review`).length;
    const first = reads();
    await router.navigate(tabPath);
    await screen.findByRole("heading", { name: "Particulars" });
    await router.navigate(reviewPath);
    await waitFor(() => expect(reads()).toBeGreaterThan(first));
  });
});

describe("what stays in the browser of a company or a trust (adviser-portal-due-diligence-entities EN21, EN22)", () => {
  const consoleCalls: unknown[][] = [];

  beforeEach(() => {
    stubBrowser(tabPath);
    consoleCalls.length = 0;
    for (const method of ["log", "info", "warn", "error", "debug"] as const) {
      vi.spyOn(console, method).mockImplementation((...args: unknown[]) => {
        consoleCalls.push(args);
      });
    }
    vi.spyOn(window, "confirm").mockReturnValue(true);
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("keeps no particular, note or authority of a party in storage, a cookie or the console, and only ids in the address (EN22)", async () => {
    const title = document.title;
    const { router } = renderDueDiligence(admin(), tabPath, world({ record: trustRecord(), evidence: trustEvidence() }), (request) =>
      request.method === "PUT" ? problem409() : undefined,
    );

    await screen.findByRole("heading", { name: "Related parties" });
    const addresses: string[] = [];
    const visit = async (path: string) => {
      await router.navigate(path);
      addresses.push(`${router.state.location.pathname}${router.state.location.search}${router.state.location.hash}`);
    };
    await visit(`${tabPath}/parties/${robinId}`);
    await screen.findByRole("heading", { name: "What it is to the customer" });
    await visit(`${tabPath}/parties/${trusteeCompanyId}/edit`);
    fireEvent.change(await screen.findByLabelText("Note"), { target: { value: "A changed note." } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));
    await screen.findByText("This row changed. Reload and try again.");
    await visit(`${tabPath}/parties/new?kind=person`);
    await screen.findByRole("heading", { name: "Add a person" });
    await visit(`${tabPath}/verifications/new?party=${robinId}`);
    await screen.findByRole("heading", { name: "Record a verification for Robin Harper" });
    await visit(`${tabPath}/edit`);
    await screen.findByLabelText("Legal name");

    const kept = [
      ...Object.keys(localStorage).map((key) => `${key}=${localStorage.getItem(key)}`),
      ...Object.keys(sessionStorage).map((key) => `${key}=${sessionStorage.getItem(key)}`),
      document.cookie,
      ...addresses,
      JSON.stringify(consoleCalls),
    ].join("\n");
    for (const value of [
      "Harper",
      "1971-09-04",
      "Karori",
      trustStructure,
      "Trustee under the deed",
      "Independent trustee",
      "A changed note.",
      trustEnhanced.riskMitigated,
      "children and grandchildren",
    ]) {
      expect(kept).not.toContain(value);
    }
    expect(document.title).toBe(title);
  });

  it("marks as a beneficial owner only the parties the read marks, and no page says the parties are complete (EN21)", async () => {
    renderDueDiligence(admin(), tabPath, world({ record: trustRecord({ parties: trustRecord().parties.map((party) => (party.id === jamieId ? { ...party, beneficialOwner: null } : party)) }), evidence: trustEvidence() }));

    const section = (await screen.findByRole("heading", { name: "Related parties" })).closest("section") as HTMLElement;
    // Robin is marked by the read; Jamie and the trustee company are trustees, and a trustee is marked by no page.
    expect(within(section).getAllByText(/^Beneficial owner/)).toHaveLength(1);
    expect(document.body.textContent).not.toMatch(/\b(?:all|every) (?:the )?(?:parties|beneficial owners)\b|\bparties are complete\b/i);
  });
});

function problem409() {
  return new Response(JSON.stringify({ status: 409, code: "stale_row_version" }), {
    status: 409,
    headers: { "Content-Type": "application/problem+json" },
  });
}

describe("what stays in the browser of the identity checks (adviser-portal-due-diligence-identity-checks IC18)", () => {
  const consoleCalls: unknown[][] = [];

  beforeEach(() => {
    stubBrowser(tabPath);
    consoleCalls.length = 0;
    for (const method of ["log", "info", "warn", "error", "debug"] as const) {
      vi.spyOn(console, method).mockImplementation((...args: unknown[]) => {
        consoleCalls.push(args);
      });
    }
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("keeps no consent, result or receipt in storage, the address, a cookie, the console or the title", async () => {
    const title = document.title;
    const consent = "Sample data: agreed on the phone with the adviser.";
    const detail = "Sample data: a record of another person of the same name.";
    const typedConsent = "Sample data: signed the form at the office.";
    const check = identityCheck({
      consent: { givenOn: "2026-12-16", how: consent },
      results: [{ source: "Sample credit file", name: "Matched", dateOfBirth: "NotMatched", document: "NotChecked", detail }],
    });
    const w = world({ evidence: checksEvidence([check], { verifications: [electronicVerification({ link: completedFirstPayment })] }) });
    const { router } = renderDueDiligence(admin(), tabPath, w, (request) =>
      request.method === "POST" ? json({ status: 400, title: "Bad Request", errors: { IdentityCheck: ["A check of the same details waits."] } }, 400) : undefined,
    );

    expect(await screen.findByText(`Consent: ${consent}, given on 2026-12-16.`)).toBeInTheDocument();
    expect(screen.getByText(detail)).toBeInTheDocument();
    expect(screen.getByText("Deposit of 2026-12-21 from LEE J M, account ****7788")).toBeInTheDocument();

    await router.navigate(`${tabPath}/identity-checks/new`);
    fireEvent.change(await screen.findByLabelText("Consent given on"), { target: { value: "2026-12-17" } });
    fireEvent.change(screen.getByLabelText("How the person agreed"), { target: { value: typedConsent } });
    fireEvent.click(screen.getByRole("button", { name: "Ask for the check" }));
    await screen.findByText("A check of the same details waits.");
    await router.navigate(tabPath);
    await screen.findByRole("heading", { name: "Identity checks" });

    const kept = [
      ...Object.keys(localStorage).map((key) => `${key}=${localStorage.getItem(key)}`),
      ...Object.keys(sessionStorage).map((key) => `${key}=${sessionStorage.getItem(key)}`),
      document.cookie,
      `${router.state.location.pathname}${router.state.location.search}${router.state.location.hash}`,
      JSON.stringify(consoleCalls),
    ].join("\n");
    for (const value of [consent, detail, typedConsent, "LEE J M", "****7788"]) {
      expect(kept).not.toContain(value);
    }
    expect(document.title).toBe(title);
  });
});

describe("what stays in the browser of reliance (adviser-portal-due-diligence-reliance RL15)", () => {
  const consoleCalls: unknown[][] = [];

  beforeEach(() => {
    stubBrowser(tabPath);
    consoleCalls.length = 0;
    for (const method of ["log", "info", "warn", "error", "debug"] as const) {
      vi.spyOn(console, method).mockImplementation((...args: unknown[]) => {
        consoleCalls.push(args);
      });
    }
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("keeps no note of a receipt, read or typed, in storage, the address, a cookie, the console or the title", async () => {
    const title = document.title;
    const readNote = "The report and a copy of the passport came by secure email.";
    const typedNote = "Sample data: the copies came by courier.";
    const w = world({ evidence: evidence([passport()], [relianceVerification("Received", { id: "7e700000-0000-0000-0000-000000000041" }), relianceVerification("Requested")]) });
    const { router } = renderDueDiligence(admin(), tabPath, w, (request) =>
      request.method === "POST" ? json({ status: 400, title: "Bad Request", errors: { Records: ["The verification records were received already."] } }, 400) : undefined,
    );

    expect(await screen.findByText(readNote)).toBeInTheDocument();
    await router.navigate(`${tabPath}/verifications/${relianceVerificationId}/records`);
    fireEvent.change(await screen.findByLabelText("Note (required)"), { target: { value: typedNote } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));
    await screen.findByText("The verification records were received already.");
    await router.navigate(tabPath);
    await screen.findByText(readNote);

    const kept = [
      ...Object.keys(localStorage).map((key) => `${key}=${localStorage.getItem(key)}`),
      ...Object.keys(sessionStorage).map((key) => `${key}=${sessionStorage.getItem(key)}`),
      document.cookie,
      `${router.state.location.pathname}${router.state.location.search}${router.state.location.hash}`,
      JSON.stringify(consoleCalls),
      document.title,
    ].join("\n");
    for (const value of [readNote, typedNote]) {
      expect(kept).not.toContain(value);
    }
    expect(document.title).toBe(title);
  });
});
