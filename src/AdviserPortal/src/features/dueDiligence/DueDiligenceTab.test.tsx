import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  addressVerification,
  admin,
  adviserMe,
  alex,
  approval,
  approvalForAdviser,
  approved,
  approvedWithChange,
  customerId,
  declined,
  enhancedPart,
  enhancedRecord,
  evidence,
  holderScreening,
  licence,
  noEvidence,
  noRecord,
  passport,
  person,
  passportId,
  readsOf,
  record,
  renderDueDiligence,
  renderPortal,
  saleAgreement,
  saleAgreementId,
  sent,
  sourceOfFunds,
  sourceOfWealth,
  sourceVerification,
  staffReview,
  notDueForAdviser,
  sydney,
  customerRoutes,
  tenant,
  submissionLine,
  submitted,
  verification,
  world,
  companyRecord,
  entityVerification,
  formerPartyId,
  robinId,
  trustEnhanced,
  trustEntity,
  trusteeCompanyId,
  trustEvidence,
  trustDeed,
  trustRecord,
  trustStructure,
} from "@/test/dueDiligence";
import { stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

const tabPath = `/customers/${customerId}/due-diligence`;

function card(title: string) {
  return screen.getByRole("heading", { name: title }).closest("section") as HTMLElement;
}

describe("the tab Due diligence (adviser-portal-due-diligence)", () => {
  beforeEach(() => {
    stubBrowser(tabPath);
    vi.spyOn(window, "confirm").mockReturnValue(true);
  });

  describe("routes and reads (DD1, DD2)", () => {
    it.each([
      ["a TenantAdmin", admin()],
      ["an Adviser", adviserMe()],
    ])("is the second of seven tabs for %s, current on its route under the header", async (_who, me) => {
      renderDueDiligence(me, tabPath);

      const nav = await screen.findByRole("navigation", { name: "Customer pages" });
      expect(within(nav).getAllByRole("link").map((link) => [link.textContent, link.getAttribute("href")])).toEqual([
        ["Accounts", `/customers/${customerId}`],
        ["Due diligence", tabPath],
        // adviser-portal-advice AV1.
        ["Advice", `/customers/${customerId}/advice`],
        ["Performance", `/customers/${customerId}/performance`],
        ["Tax details", `/customers/${customerId}/tax`],
        ["Bank accounts", `/customers/${customerId}/bank-accounts`],
        ["Reports", `/customers/${customerId}/reports`],
      ]);
      expect(within(nav).getByRole("link", { name: "Due diligence" })).toHaveAttribute("aria-current", "page");
      expect(screen.getByRole("heading", { level: 1, name: "Jordan Lee" })).toBeInTheDocument();
      expect(await screen.findByRole("heading", { name: "Particulars" })).toBeInTheDocument();
    });

    it("shows Not found for a Customer the caller cannot read", async () => {
      renderDueDiligence(admin(), tabPath, world(), (request) =>
        new URL(request.url).pathname === `/api/users/customers/${customerId}`
          ? new Response(JSON.stringify({ status: 404 }), { status: 404, headers: { "Content-Type": "application/json" } })
          : undefined,
      );

      expect(await screen.findByText("Not found")).toBeInTheDocument();
    });

    it("reads the record, the evidence and the first page of the submissions, and no full number or copy", async () => {
      const { requests } = renderDueDiligence(adviserMe(), tabPath, world({ submissions: [submissionLine()] }));

      await screen.findByRole("heading", { name: "Particulars" });
      await waitFor(() =>
        expect(sent(requests)).toEqual(
          expect.arrayContaining([
            `GET /users/customers/${customerId}/due-diligence`,
            `GET /users/customers/${customerId}/due-diligence/evidence`,
            `GET /users/customers/${customerId}/due-diligence/submissions`,
          ]),
        ),
      );
      const submissions = requests.find((request) => request.url.includes("/submissions"))!;
      expect(new URL(submissions.url).searchParams.get("page")).toBe("1");
      expect(new URL(submissions.url).searchParams.get("pageSize")).toBe("20");
      expect(sent(requests).filter((line) => line.includes("/documents/"))).toEqual([]);
      expect(sent(requests).filter((line) => line.includes("/restrictions"))).toEqual([]);
    });

    it("is not read by the tab Accounts (PS35)", async () => {
      stubBrowser(`/customers/${customerId}`);
      const { requests } = renderDueDiligence(admin(), `/customers/${customerId}`);

      await screen.findByRole("heading", { name: "Accounts" });
      expect(sent(requests).filter((line) => line.includes("/due-diligence"))).toEqual([]);
    });
  });

  describe("the status card (DD3, DD8)", () => {
    it("shows the badges, since, and who changed a record in preparation", async () => {
      renderDueDiligence(admin(), tabPath);

      const status = await screen.findByRole("heading", { name: "Status" });
      const section = status.closest("section") as HTMLElement;
      expect(within(section).getByText("In preparation")).toHaveAttribute("data-tone", "neutral");
      expect(within(section).getByText("Since 2026-12-16 14:00")).toBeInTheDocument();
      expect(within(section).getByText("Last changed by Alex Adviser on 2026-12-16 15:10")).toBeInTheDocument();
    });

    it("shows who submitted, and a return with its note", async () => {
      renderDueDiligence(
        adviserMe(),
        tabPath,
        world({
          record: record({
            submission: {
              number: 1,
              status: "InPreparation",
              submittedBy: null,
              submittedAt: null,
              returned: { by: { id: "x", name: "Taylor Admin" }, at: "2026-12-16T04:00:00Z", note: "Please check the address." },
              decision: null,
            },
          }),
        }),
      );

      await screen.findByRole("heading", { name: "Status" });
      expect(screen.getByText("Returned by Taylor Admin on 2026-12-16 17:00")).toBeInTheDocument();
      expect(screen.getByText("Please check the address.")).toBeInTheDocument();
    });

    it("shows a submitted record waiting for a decision", async () => {
      renderDueDiligence(adviserMe(), tabPath, world({ record: submitted() }));

      const status = await screen.findByRole("heading", { name: "Status" });
      const section = status.closest("section") as HTMLElement;
      expect(within(section).getByText("Waiting for a decision")).toHaveAttribute("data-tone", "attention");
      expect(within(section).getByText("Submitted by Alex Adviser on 2026-12-16 16:00")).toBeInTheDocument();
      expect(within(section).queryByText(/^Last changed by/)).not.toBeInTheDocument();
    });

    it("shows an approval with the rating, its reason and the note to a TenantAdmin", async () => {
      renderDueDiligence(admin(), tabPath, world({ record: approved() }));

      await screen.findByRole("heading", { name: "Status" });
      const section = card("Status");
      expect(within(section).getByText("Approved")).toHaveAttribute("data-tone", "done");
      expect(within(section).getByText("Approved by Taylor Admin on 2026-12-17 14:20")).toBeInTheDocument();
      expect(within(section).getByText("Standard due diligence")).toBeInTheDocument();
      expect(within(section).getByText("Adviser at the decision: Alex Adviser")).toBeInTheDocument();
      expect(within(section).getByText("Risk rating: Low")).toBeInTheDocument();
      expect(within(section).getByText(`Reason for the rating: ${approval.riskRatingReason}`)).toBeInTheDocument();
      expect(within(section).getByText(`Note: ${approval.note}`)).toBeInTheDocument();
    });

    it("draws no row and no placeholder for the rating, its reason or the note on an Adviser's page", async () => {
      renderDueDiligence(adviserMe(), tabPath, world({ record: approved(approvalForAdviser) }));

      await screen.findByRole("heading", { name: "Status" });
      const section = card("Status");
      expect(within(section).getByText("Approved by Taylor Admin on 2026-12-17 14:20")).toBeInTheDocument();
      expect(within(section).getByText("Adviser at the decision: Alex Adviser")).toBeInTheDocument();
      expect(within(section).queryByText(/Risk rating/)).not.toBeInTheDocument();
      expect(within(section).queryByText(/Reason for the rating/)).not.toBeInTheDocument();
      expect(within(section).queryByText(/^Note/)).not.toBeInTheDocument();
    });

    it("shows a decline and its note to an Adviser", async () => {
      renderDueDiligence(adviserMe(), tabPath, world({ record: declined() }));

      await screen.findByRole("heading", { name: "Status" });
      const section = card("Status");
      expect(within(section).getByText("Declined")).toHaveAttribute("data-tone", "failed");
      expect(within(section).getByText("Declined by Taylor Admin on 2026-12-17 14:20")).toBeInTheDocument();
      expect(within(section).getByText("Note: The source of funds is not shown.")).toBeInTheDocument();
    });

    it("shows the change beside the approval that stands, with a link to its submission", async () => {
      renderDueDiligence(admin(), tabPath, world({ record: approvedWithChange("Submitted") }));

      await screen.findByRole("heading", { name: "Status" });
      const section = card("Status");
      expect(within(section).getByText("Approved")).toHaveAttribute("data-tone", "done");
      expect(within(section).getByText("Change waiting for a decision")).toHaveAttribute("data-tone", "attention");
      expect(section).toHaveTextContent(
        "Approved on 2026-12-17 14:20 by Taylor Admin (submission 1). It stands until the change is decided.",
      );
      expect(within(section).getByRole("link", { name: "submission 1" })).toHaveAttribute(
        "href",
        `/customers/${customerId}/due-diligence/submissions/1`,
      );
    });

    it("shows the notice when evidence an approval rests on was withdrawn", async () => {
      const base = approved();
      renderDueDiligence(
        admin(),
        tabPath,
        world({ record: { ...base, approved: { ...base.approved!, evidenceWithdrawn: true } } }),
      );

      expect(
        await screen.findByText(
          "A verification that the approved record rests on was withdrawn since. Nothing is stopped by this.",
        ),
      ).toBeInTheDocument();
    });

    it("shows no since for a Customer with no record", async () => {
      renderDueDiligence(admin(), tabPath, world({ record: noRecord, evidence: noEvidence }));

      await screen.findByRole("heading", { name: "Status" });
      const section = card("Status");
      expect(within(section).getByText("No record")).toHaveAttribute("data-tone", "neutral");
      expect(within(section).queryByText(/^Since/)).not.toBeInTheDocument();
    });
  });

  describe("particulars and relationship (DD10)", () => {
    it("shows the current submission, with the newest verification in force beside the name and the date of birth", async () => {
      renderDueDiligence(admin(), tabPath);

      const particulars = (await screen.findByRole("heading", { name: "Particulars" })).closest("section") as HTMLElement;
      expect(within(particulars).getByText("Individual")).toBeInTheDocument();
      expect(within(particulars).getByText("Jordan Mere Lee")).toBeInTheDocument();
      expect(within(particulars).getByText("1984-03-17")).toBeInTheDocument();
      expect(within(particulars).getByText("12 Kelburn Parade")).toBeInTheDocument();
      expect(within(particulars).getByText("Wellington 6012")).toBeInTheDocument();
      expect(within(particulars).getByText("New Zealand")).toBeInTheDocument();
      expect(within(particulars).getAllByText("verified by Alex Adviser on 2026-12-16")).toHaveLength(2);

      const relationship = card("Relationship");
      expect(within(relationship).getByText("Savings for retirement in a managed portfolio.")).toBeInTheDocument();
      expect(within(relationship).getByText("Salary as a nurse.")).toBeInTheDocument();
      expect(await within(relationship).findByText("60,000.00 NZD")).toBeInTheDocument();
      expect(within(relationship).getByText("Monthly deposits and a rebalance each quarter.")).toBeInTheDocument();
    });

    it("reads Not provided for a null and Not verified for what unverified names", async () => {
      const base = record();
      renderDueDiligence(
        admin(),
        tabPath,
        world({
          record: record({
            parties: [{ ...base.parties[0], person: { ...person, dateOfBirth: null, address: null }, unverified: ["Name"] }],
            relationship: { ...base.relationship, sourceOfFunds: null, expectedDeposits: null },
            missing: ["DateOfBirth", "Address"],
            ready: false,
          }),
          evidence: evidence([passport()], [], ["Name"]),
        }),
      );

      const particulars = (await screen.findByRole("heading", { name: "Particulars" })).closest("section") as HTMLElement;
      expect(within(particulars).getAllByText("Not provided")).toHaveLength(2);
      expect(within(particulars).getByText("Not verified")).toHaveClass("text-status-attention-foreground");
      // Source of funds, Expected deposits and, since adviser-portal-due-diligence-enhanced, Source of wealth.
      expect(within(card("Relationship")).getAllByText("Not provided")).toHaveLength(3);
    });

    it("says that the blocks are the change, with a link to the approved submission", async () => {
      renderDueDiligence(admin(), tabPath, world({ record: approvedWithChange("InPreparation") }));

      await screen.findByRole("heading", { name: "Particulars" });
      const line = screen.getByText(/^This is the change, not the approved record\./);
      expect(line).toHaveTextContent("This is the change, not the approved record. The approved record is submission 1.");
      expect(within(line).getByRole("link", { name: "submission 1" })).toHaveAttribute(
        "href",
        `/customers/${customerId}/due-diligence/submissions/1`,
      );
    });

    it("says No due diligence record yet with no record", async () => {
      renderDueDiligence(admin(), tabPath, world({ record: noRecord, evidence: noEvidence }));

      expect(await screen.findByText("No due diligence record yet.")).toBeInTheDocument();
      expect(screen.queryByRole("heading", { name: "Relationship" })).not.toBeInTheDocument();
    });
  });

  describe("evidence of identity (DD11)", () => {
    it("lists the documents with the masked number, the expiry, the copies, in evidence and the same number", async () => {
      renderDueDiligence(admin(), tabPath, world({ evidence: evidence([passport(), licence()]) }));

      const table = (await screen.findByRole("heading", { name: "Identity documents" })).closest("section")!.querySelector("table")!;
      const headers = within(table).getAllByRole("columnheader").map((cell) => cell.textContent);
      expect(headers).toEqual(["Document", "Issued by", "Number", "Expires", "Copies", "In evidence", "Same number"]);
      const rows = within(table).getAllByRole("row").slice(1);
      expect(within(rows[0]).getByRole("link", { name: "Passport" })).toHaveAttribute(
        "href",
        `/customers/${customerId}/due-diligence/documents/${passportId}`,
      );
      expect(within(rows[0]).getByText("*****4567")).toBeInTheDocument();
      expect(within(rows[0]).getByText("2030-05-01")).toBeInTheDocument();
      expect(within(rows[0]).getByText("Yes")).toBeInTheDocument();
      expect(within(rows[1]).getByRole("link", { name: "Driver licence" })).toBeInTheDocument();
      expect(within(rows[1]).getByText("Class 1")).toBeInTheDocument();
      expect(within(rows[1]).getByText("2026-01-10 (expired)")).toBeInTheDocument();
      expect(within(rows[1]).getByText("0")).toBeInTheDocument();
      expect(within(rows[1]).getByText("Also recorded for another customer")).toHaveClass("text-status-attention-foreground");
      expect(within(rows[0]).queryByText("Also recorded for another customer")).not.toBeInTheDocument();
    });

    it("lists the verifications with what each kept, its method, documents, day, person and state", async () => {
      renderDueDiligence(
        admin(),
        tabPath,
        world({
          evidence: evidence(
            [passport()],
            [
              verification({ note: "Seen at the office." }),
              verification({
                id: "7e700000-0000-0000-0000-000000000002",
                method: "Electronic",
                verifies: ["Name"],
                documents: [],
                source: "Example Identity Service",
                sourceReference: "CHK-0000123",
                matchesParticulars: false,
              }),
              verification({
                id: "7e700000-0000-0000-0000-000000000003",
                withdrawn: { by: { id: "x", name: "Taylor Admin" }, at: "2026-12-18T00:00:00Z", reason: "Wrong Customer." },
              }),
            ],
          ),
        }),
      );

      const table = (await screen.findByRole("heading", { name: "Verifications" })).closest("section")!.querySelector("table")!;
      expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent).slice(0, 6)).toEqual([
        "Verified",
        "Method",
        "Documents",
        "On",
        "By",
        "State",
      ]);
      expect(within(table).getAllByText("Name: Jordan Mere Lee")).toHaveLength(3);
      expect(within(table).getAllByText("Date of birth: 1984-03-17")).toHaveLength(2);
      expect(within(table).getAllByText("In person")).toHaveLength(2);
      expect(within(table).getByText("Electronic check")).toBeInTheDocument();
      expect(within(table).getByText("Example Identity Service, CHK-0000123")).toBeInTheDocument();
      expect(within(table).getAllByRole("link", { name: "Passport" })[0]).toHaveAttribute(
        "href",
        `/customers/${customerId}/due-diligence/documents/${passportId}`,
      );
      expect(within(table).getAllByText("recorded 2026-12-16 15:05")).toHaveLength(3);
      expect(within(table).getByText("In force")).toBeInTheDocument();
      expect(within(table).getByText("In force, for particulars that were changed since")).toBeInTheDocument();
      expect(within(table).getByText("Withdrawn by Taylor Admin on 2026-12-18 13:00: Wrong Customer.")).toBeInTheDocument();
      expect(within(table).getByText("Seen at the office.")).toBeInTheDocument();
    });

    it("shows neither table with no record, and says why", async () => {
      renderDueDiligence(admin(), tabPath, world({ record: noRecord, evidence: noEvidence }));

      expect(await screen.findByText("Record the particulars first. Evidence belongs to a record.")).toBeInTheDocument();
      expect(screen.queryByRole("heading", { name: "Identity documents" })).not.toBeInTheDocument();
      expect(screen.queryByRole("heading", { name: "Verifications" })).not.toBeInTheDocument();
    });
  });

  describe("submissions (DD8)", () => {
    const lines = [
      submissionLine({ number: 3, status: "InPreparation", submittedBy: null, submittedAt: null, decision: null }),
      submissionLine({
        number: 2,
        status: "Discarded",
        decision: null,
        submittedBy: null,
        submittedAt: null,
        discarded: { by: { id: "x", name: "Alex Adviser" }, at: "2026-12-19T00:00:00Z" },
      }),
      submissionLine(),
    ];

    it("lists the submissions newest first with the rating for a TenantAdmin", async () => {
      renderDueDiligence(admin(), tabPath, world({ record: approvedWithChange("InPreparation"), submissions: lines }));

      const table = (await screen.findByRole("heading", { name: "Submissions" })).closest("section")!.querySelector("table")!;
      expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
        "Number",
        "Status",
        "Level",
        "Submitted",
        "Decided",
        "Risk rating",
      ]);
      const rows = within(table).getAllByRole("row").slice(1);
      expect(rows.map((row) => within(row).getAllByRole("cell")[0].textContent)).toEqual(["3", "2", "1"]);
      expect(within(rows[0]).getByRole("link", { name: "3" })).toHaveAttribute(
        "href",
        `/customers/${customerId}/due-diligence/submissions/3`,
      );
      expect(within(rows[1]).getByText("Discarded")).toHaveAttribute("data-tone", "neutral");
      expect(within(rows[1]).getByText("Discarded by Alex Adviser on 2026-12-19 13:00")).toBeInTheDocument();
      expect(within(rows[2]).getByText("Alex Adviser, 2026-12-16 16:00")).toBeInTheDocument();
      expect(within(rows[2]).getByText("Approved by Taylor Admin on 2026-12-17 14:20")).toBeInTheDocument();
      expect(within(rows[2]).getByText("Low")).toBeInTheDocument();
    });

    it("has no column Risk rating for an Adviser", async () => {
      renderDueDiligence(
        adviserMe(),
        tabPath,
        world({ record: approvedWithChange("InPreparation", approvalForAdviser), submissions: [submissionLine({ decision: approvalForAdviser })] }),
      );

      const table = (await screen.findByRole("heading", { name: "Submissions" })).closest("section")!.querySelector("table")!;
      expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
        "Number",
        "Status",
        "Level",
        "Submitted",
        "Decided",
      ]);
    });

    it("is not shown with no record", async () => {
      renderDueDiligence(admin(), tabPath, world({ record: noRecord, evidence: noEvidence }));

      await screen.findByText("No due diligence record yet.");
      expect(screen.queryByRole("heading", { name: "Submissions" })).not.toBeInTheDocument();
    });
  });
});

describe("the level on the tab Due diligence (adviser-portal-due-diligence-enhanced ED6, ED7)", () => {
  beforeEach(() => {
    stubBrowser(tabPath);
  });

  function rows(section: HTMLElement) {
    return Object.fromEntries(
      within(section)
        .getAllByRole("term")
        .map((term) => [term.textContent, term.nextElementSibling as HTMLElement]),
    );
  }

  describe("the status card (ED6)", () => {
    it.each([
      ["Standard due diligence", record()],
      ["Enhanced due diligence", enhancedRecord()],
    ])("says Level: %s under the badges", async (word, current) => {
      renderDueDiligence(admin(), tabPath, world({ record: current }));

      await screen.findByRole("heading", { name: "Status" });
      expect(within(card("Status")).getByText(`Level: ${word}`)).toBeInTheDocument();
    });

    it("says no level for a Customer with no record", async () => {
      renderDueDiligence(admin(), tabPath, world({ record: noRecord, evidence: noEvidence }));

      await screen.findByRole("heading", { name: "Status" });
      expect(within(card("Status")).queryByText(/^Level:/)).not.toBeInTheDocument();
    });

    it("lists what the enhanced level asks for with its words", async () => {
      renderDueDiligence(
        admin(),
        tabPath,
        world({
          record: enhancedRecord({
            missing: ["SourceOfWealth", "SourceOfFunds"],
            relationship: { ...enhancedRecord().relationship, sourceOfWealth: null, sourceOfFunds: null },
          }),
          evidence: evidence([passport()], [verification()], ["Address", "SourceOfWealth", "SourceOfFunds"]),
        }),
      );

      await screen.findByRole("heading", { name: "Status" });
      expect(within(card("Status")).getAllByRole("listitem").map((item) => item.textContent)).toEqual([
        "Source of wealth is missing.",
        "Source of funds is missing.",
        "Address is not verified.",
        "Source of wealth is not verified.",
        "Source of funds is not verified.",
      ]);
    });
  });

  describe("the block Level of due diligence (ED7)", () => {
    it("shows the level, the circumstances, the reason, what the firm examines and the indicators, after Relationship", async () => {
      renderDueDiligence(admin(), tabPath, world({ record: enhancedRecord({ enhanced: { ...enhancedPart, circumstances: ["HighRiskCountry", "AssessedRisk"] } }) }));

      const block = (await screen.findByRole("heading", { name: "Level of due diligence" })).closest("section") as HTMLElement;
      const headings = screen.getAllByRole("heading", { level: 2 }).map((heading) => heading.textContent);
      expect(headings.indexOf("Level of due diligence")).toBe(headings.indexOf("Relationship") + 1);
      const row = rows(block);
      expect(Object.keys(row)).toEqual(["Level", "Circumstances", "Why it applies", "The firm examines", "The platform holds"]);
      expect(row.Level).toHaveTextContent("Enhanced due diligence");
      expect(within(row.Circumstances).getAllByText(/./).map((line) => line.textContent)).toEqual([
        "A non-resident from a country with insufficient anti-money laundering measures",
        "The level of risk, as your firm assessed it",
      ]);
      expect(row["Why it applies"]).toHaveTextContent(enhancedPart.reason);
      expect(within(row["The firm examines"]).getAllByText(/./).map((line) => line.textContent)).toEqual([
        "Source of wealth",
        "Source of funds",
      ]);
      expect(within(row["The platform holds"]).getAllByText(/./).map((line) => line.textContent)).toEqual([
        "The address is outside New Zealand",
        "The tax profile says tax residency overseas",
        "These are facts, not a decision.",
      ]);
    });

    it("shows only the level and the indicators at the standard level, and an indicator it does not know by its name", async () => {
      renderDueDiligence(admin(), tabPath, world({ record: record({ indicators: ["HighRiskRating", "SomeLaterIndicator"] }) }));

      const block = (await screen.findByRole("heading", { name: "Level of due diligence" })).closest("section") as HTMLElement;
      const row = rows(block);
      expect(Object.keys(row)).toEqual(["Level", "The platform holds"]);
      expect(row.Level).toHaveTextContent("Standard due diligence");
      expect(within(row["The platform holds"]).getAllByText(/./).map((line) => line.textContent)).toEqual([
        "The approved record has a risk rating of the band High",
        "SomeLaterIndicator",
        "These are facts, not a decision.",
      ]);
    });

    it("says Nothing that the platform looks at with no indicator", async () => {
      renderDueDiligence(adviserMe(), tabPath);

      const block = (await screen.findByRole("heading", { name: "Level of due diligence" })).closest("section") as HTMLElement;
      expect(rows(block)["The platform holds"]).toHaveTextContent("Nothing that the platform looks at.");
    });

    it("shows only the indicators for a Customer with no record, and no block when there is none", async () => {
      const { unmount } = renderDueDiligence(admin(), tabPath, world({ record: { ...noRecord, indicators: ["TaxResidencyOverseas"] }, evidence: noEvidence }));

      const block = (await screen.findByRole("heading", { name: "Level of due diligence" })).closest("section") as HTMLElement;
      expect(Object.keys(rows(block))).toEqual(["The platform holds"]);
      expect(block).toHaveTextContent("The tax profile says tax residency overseas");
      unmount();

      renderDueDiligence(admin(), tabPath, world({ record: noRecord, evidence: noEvidence }));
      await screen.findByText("No due diligence record yet.");
      expect(screen.queryByRole("heading", { name: "Level of due diligence" })).not.toBeInTheDocument();
    });
  });

  it("shows the source of wealth after the source of funds in Relationship, and Not provided for null", async () => {
    const { unmount } = renderDueDiligence(admin(), tabPath, world({ record: enhancedRecord() }));

    const relationship = (await screen.findByRole("heading", { name: "Relationship" })).closest("section") as HTMLElement;
    const terms = within(relationship).getAllByRole("term").map((term) => term.textContent);
    expect(terms.indexOf("Source of wealth")).toBe(terms.indexOf("Source of funds") + 1);
    expect(rows(relationship)["Source of wealth"]).toHaveTextContent(enhancedRecord().relationship.sourceOfWealth!);
    unmount();

    renderDueDiligence(admin(), tabPath);
    const standard = (await screen.findByRole("heading", { name: "Relationship" })).closest("section") as HTMLElement;
    expect(rows(standard)["Source of wealth"]).toHaveTextContent("Not provided");
  });
});

describe("the documents by group on the tab (adviser-portal-due-diligence-enhanced ED9)", () => {
  beforeEach(() => {
    stubBrowser(tabPath);
  });

  const newPath = `${tabPath}/documents/new`;

  it("lists the identity documents and the supporting documents in two tables, each with its button", async () => {
    renderDueDiligence(admin(), tabPath, world({ evidence: evidence([passport(), saleAgreement()]) }));

    const identity = (await screen.findByRole("heading", { name: "Identity documents" })).closest("section") as HTMLElement;
    expect(within(identity).getByRole("link", { name: "Record an identity document" })).toHaveAttribute("href", `${newPath}?group=identity`);
    const identityRows = within(identity.querySelector("table")!).getAllByRole("row").slice(1);
    expect(identityRows).toHaveLength(1);
    expect(within(identityRows[0]).getByRole("link", { name: "Passport" })).toBeInTheDocument();

    const supporting = card("Supporting documents");
    expect(within(supporting).getByRole("link", { name: "Record a supporting document" })).toHaveAttribute(
      "href",
      `${newPath}?group=supporting`,
    );
    const table = supporting.querySelector("table")!;
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Document",
      "Issued by",
      "Issued",
      "Copies",
      "In evidence",
    ]);
    const rows = within(table).getAllByRole("row").slice(1);
    expect(rows).toHaveLength(1);
    expect(within(rows[0]).getByRole("link", { name: "Sale agreement" })).toHaveAttribute(
      "href",
      `/customers/${customerId}/due-diligence/documents/${saleAgreementId}`,
    );
    expect(within(rows[0]).getByText("Agreement for the sale of the shares of Tan Freight Pty Ltd, 3 March 2026")).toBeInTheDocument();
    expect(within(rows[0]).getByText("Australia")).toBeInTheDocument();
    expect(within(rows[0]).getByText("2026-03-03")).toBeInTheDocument();
    expect(within(rows[0]).getByText("0")).toBeInTheDocument();
    expect(within(rows[0]).getByText("Yes")).toBeInTheDocument();
  });

  it("says No supporting document under its title and button", async () => {
    renderDueDiligence(admin(), tabPath);

    await screen.findByRole("heading", { name: "Supporting documents" });
    const supporting = card("Supporting documents");
    expect(within(supporting).getByRole("link", { name: "Record a supporting document" })).toBeInTheDocument();
    expect(within(supporting).getByText("No supporting document.")).toBeInTheDocument();
    expect(supporting.querySelector("table")).toBeNull();
  });

  it("puts the sentence of the limit in the place of both buttons at 20 documents of both groups", async () => {
    const ten = (make: typeof passport, group: string) =>
      Array.from({ length: 10 }, (_, index) =>
        make({ id: `d0c00000-0000-0000-0000-0000000${group}${String(index).padStart(2, "0")}`, inEvidence: false }),
      );
    renderDueDiligence(admin(), tabPath, world({ evidence: evidence([...ten(passport, "101"), ...ten(saleAgreement, "201")], []) }));

    await screen.findByRole("heading", { name: "Supporting documents" });
    expect(within(card("Identity documents")).getByText("A party holds at most 20 documents.")).toBeInTheDocument();
    expect(within(card("Supporting documents")).getByText("A party holds at most 20 documents.")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /^Record an? (identity|supporting) document$/ })).not.toBeInTheDocument();
  });
});

describe("the verification of the address and of the sources on the tab (adviser-portal-due-diligence-enhanced ED8, ED9)", () => {
  beforeEach(() => {
    stubBrowser(tabPath);
  });

  function noteOf(section: HTMLElement, label: string) {
    const term = within(section).getAllByRole("term").find((item) => item.textContent === label)!;
    return term.nextElementSibling as HTMLElement;
  }

  it("says Not verified beside the address and each source that unverified names", async () => {
    renderDueDiligence(admin(), tabPath, world({ record: enhancedRecord(), evidence: evidence([passport(), saleAgreement()], [verification()], ["Address", "SourceOfWealth", "SourceOfFunds"]) }));

    await screen.findByRole("heading", { name: "Relationship" });
    expect(within(noteOf(card("Particulars"), "Address")).getByText("Not verified")).toHaveClass("text-status-attention-foreground");
    expect(within(noteOf(card("Relationship"), "Source of wealth")).getByText("Not verified")).toBeInTheDocument();
    expect(within(noteOf(card("Relationship"), "Source of funds")).getByText("Not verified")).toBeInTheDocument();
  });

  it("names who verified the address and each source when the newest verification in force kept what the record holds now", async () => {
    const older = sourceVerification({ id: "7e700000-0000-0000-0000-000000000004", verifiedOn: "2026-12-10", verifiedBy: { id: "x", name: "Morgan Admin" } });
    const base = enhancedRecord();
    renderDueDiligence(
      admin(),
      tabPath,
      world({
        record: enhancedRecord({ parties: [{ ...base.parties[0], unverified: [] }], ready: true }),
        evidence: evidence([passport(), saleAgreement()], [verification(), older, addressVerification(), sourceVerification()]),
      }),
    );

    await screen.findByRole("heading", { name: "Relationship" });
    expect(noteOf(card("Particulars"), "Address")).toHaveTextContent("verified by Alex Adviser on 2026-12-16");
    expect(noteOf(card("Relationship"), "Source of wealth")).toHaveTextContent("verified by Alex Adviser on 2026-12-16");
    expect(noteOf(card("Relationship"), "Source of funds")).toHaveTextContent("verified by Alex Adviser on 2026-12-16");
  });

  it("shows no line at the standard level for a verification that kept another text, or that was withdrawn", async () => {
    renderDueDiligence(
      admin(),
      tabPath,
      world({
        record: record({ relationship: { ...record().relationship, sourceOfWealth, sourceOfFunds: "Another text." } }),
        evidence: evidence(
          [passport(), saleAgreement()],
          [
            verification(),
            sourceVerification(),
            addressVerification({ verified: { ...addressVerification().verified, address: { ...sydney, country: "NZ", countryName: "New Zealand" } } }),
            addressVerification({
              id: "7e700000-0000-0000-0000-000000000005",
              verified: { ...addressVerification().verified, address: person.address },
              withdrawn: { by: alex, at: "2026-12-17T00:00:00Z", reason: "Wrong." },
            }),
          ],
        ),
      }),
    );

    await screen.findByRole("heading", { name: "Relationship" });
    expect(noteOf(card("Relationship"), "Source of wealth")).toHaveTextContent("verified by Alex Adviser on 2026-12-16");
    expect(noteOf(card("Relationship"), "Source of funds")).toHaveTextContent(/^Another text\.$/);
    expect(noteOf(card("Particulars"), "Address")).not.toHaveTextContent(/verified/i);
  });

  it("lists in the verifications table the address and the sources that a verification kept", async () => {
    renderDueDiligence(admin(), tabPath, world({ record: enhancedRecord(), evidence: evidence([passport(), saleAgreement()], [addressVerification(), sourceVerification()]) }));

    const table = (await screen.findByRole("heading", { name: "Verifications" })).closest("section")!.querySelector("table")!;
    const rows = within(table).getAllByRole("row").slice(1) as HTMLTableRowElement[];
    expect(rows[0].cells[0]).toHaveTextContent("Address: 12 Example StreetSydney NSW 2000Australia");
    expect(rows[1].cells[0]).toHaveTextContent(`Source of wealth: ${sourceOfWealth}Source of funds: ${sourceOfFunds}`);
    expect(within(rows[0]).getByRole("link", { name: "Sale agreement" })).toBeInTheDocument();
  });
});

describe("a decision and the submissions at a level (adviser-portal-due-diligence-enhanced ED15, ED16)", () => {
  beforeEach(() => {
    stubBrowser(tabPath);
  });

  const enhancedApproval = { ...approval, level: "Enhanced", indicators: ["AddressOverseas", "TaxResidencyOverseas"] };

  it("shows the level of the decision and what the platform held at it (ED15)", async () => {
    renderDueDiligence(admin(), tabPath, world({ record: approved(enhancedApproval) }));

    await screen.findByRole("heading", { name: "Status" });
    const section = card("Status");
    expect(within(section).getByText("Enhanced due diligence")).toBeInTheDocument();
    expect(section).toHaveTextContent(
      "What the platform held at the decision:The address is outside New ZealandThe tax profile says tax residency overseas",
    );
  });

  it("says Nothing. for an empty list, and draws no row for a decision from before KY5 (ED15)", async () => {
    const { unmount } = renderDueDiligence(admin(), tabPath, world({ record: approved({ ...approval, indicators: [] }) }));

    await screen.findByRole("heading", { name: "Status" });
    expect(card("Status")).toHaveTextContent("What the platform held at the decision:Nothing.");
    unmount();

    renderDueDiligence(admin(), tabPath, world({ record: approved({ ...approval, indicators: null }) }));
    await screen.findByRole("heading", { name: "Status" });
    expect(within(card("Status")).queryByText(/What the platform held/)).not.toBeInTheDocument();
  });

  it("shows what the platform held at a decline too (ED15)", async () => {
    const base = declined();
    renderDueDiligence(
      adviserMe(),
      tabPath,
      world({ record: { ...base, submission: { ...base.submission!, decision: { ...base.submission!.decision!, indicators: ["AddressOverseas"] } } } }),
    );

    await screen.findByRole("heading", { name: "Status" });
    expect(card("Status")).toHaveTextContent("What the platform held at the decision:The address is outside New Zealand");
  });

  it("has the column Level after Status in the submissions table (ED16)", async () => {
    renderDueDiligence(
      admin(),
      tabPath,
      world({
        record: approved(enhancedApproval),
        submissions: [submissionLine({ number: 2, level: "Enhanced", decision: enhancedApproval }), submissionLine()],
      }),
    );

    const table = (await screen.findByRole("heading", { name: "Submissions" })).closest("section")!.querySelector("table")!;
    const headers = within(table).getAllByRole("columnheader").map((cell) => cell.textContent);
    expect(headers.slice(0, 3)).toEqual(["Number", "Status", "Level"]);
    const rows = within(table).getAllByRole("row").slice(1) as HTMLTableRowElement[];
    expect(rows[0].cells[2]).toHaveTextContent("Enhanced due diligence");
    expect(rows[1].cells[2]).toHaveTextContent("Standard due diligence");
  });
});

describe("the screening on the tab Due diligence (adviser-portal-due-diligence-screening SC4, SC17)", () => {
  beforeEach(() => {
    stubBrowser(tabPath);
  });

  describe("the status card (SC4)", () => {
    it.each([
      ["a TenantAdmin", admin(), holderScreening()],
      ["an Adviser", adviserMe(), { state: "Answered", approvalWaits: true }],
    ])("says the state of the screening to %s, under the level", async (_who, me, screening) => {
      renderDueDiligence(me, tabPath, world({ record: submitted({ screening }) }));

      await screen.findByRole("heading", { name: "Status" });
      const section = card("Status");
      expect(within(section).getByText("Screening: an answer is there")).toBeInTheDocument();
      expect(section.textContent!.indexOf("Level:")).toBeLessThan(section.textContent!.indexOf("Screening:"));
    });

    it.each([
      ["NotAsked", "Screening: not asked for"],
      ["Waiting", "Screening: waiting for an answer"],
    ])("says the state %s in its words", async (state, line) => {
      renderDueDiligence(adviserMe(), tabPath, world({ record: submitted({ screening: { state, approvalWaits: true } }) }));

      await screen.findByRole("heading", { name: "Status" });
      expect(within(card("Status")).getByText(line)).toBeInTheDocument();
    });

    it("shows a holder the hits to decide, the kinds marked as a match and the link Screening", async () => {
      renderDueDiligence(
        admin(),
        tabPath,
        world({
          record: submitted({
            screening: holderScreening({ screened: false, hitsToDecide: 2, matches: ["PoliticallyExposedPerson", "Sanctions"] }),
          }),
        }),
      );

      await screen.findByRole("heading", { name: "Status" });
      const section = card("Status");
      expect(within(section).getByText("2 hits to decide")).toHaveClass("text-status-attention-foreground");
      expect(within(section).getByText("Marked as a match: Politically exposed person, Sanctions")).toBeInTheDocument();
      expect(within(section).getByRole("link", { name: "Screening" })).toHaveAttribute("href", `${tabPath}/screening`);
    });

    it("says 1 hit to decide, and no count and no kinds when there are none", async () => {
      const { unmount } = renderDueDiligence(admin(), tabPath, world({ record: submitted({ screening: holderScreening({ hitsToDecide: 1 }) }) }));

      await screen.findByRole("heading", { name: "Status" });
      expect(within(card("Status")).getByText("1 hit to decide")).toBeInTheDocument();
      unmount();

      renderDueDiligence(admin(), tabPath, world({ record: submitted({ screening: holderScreening() }) }));
      await screen.findByRole("heading", { name: "Status" });
      expect(within(card("Status")).queryByText(/to decide/)).not.toBeInTheDocument();
      expect(within(card("Status")).queryByText(/Marked as a match/)).not.toBeInTheDocument();
      expect(within(card("Status")).getByRole("link", { name: "Screening" })).toBeInTheDocument();
    });

    it("shows an Adviser no count, no kind and no link, and no placeholder for them", async () => {
      renderDueDiligence(adviserMe(), tabPath, world({ record: submitted({ screening: { state: "Answered", approvalWaits: true } }) }));

      await screen.findByRole("heading", { name: "Status" });
      const section = card("Status");
      expect(within(section).queryByRole("link", { name: "Screening" })).not.toBeInTheDocument();
      expect(within(section).queryByText(/to decide|Marked as a match/)).not.toBeInTheDocument();
      expect(within(section).getByText("Screening: an answer is there").textContent).toBe("Screening: an answer is there");
    });

    it("shows a TenantAdmin of a Tenant that reserves compliance what an Adviser sees", async () => {
      renderDueDiligence(admin({ compliancePermissions: false }), tabPath, world({ record: submitted({ screening: { state: "Answered", approvalWaits: true } }) }));

      await screen.findByRole("heading", { name: "Status" });
      expect(within(card("Status")).queryByRole("link", { name: "Screening" })).not.toBeInTheDocument();
    });

    it("says that the answer comes within a few minutes while it waits", async () => {
      renderDueDiligence(adviserMe(), tabPath, world({ record: submitted({ screening: { state: "Waiting", approvalWaits: true } }) }));

      await screen.findByRole("heading", { name: "Status" });
      expect(within(card("Status")).getByText("The answer comes within a few minutes. Open this tab again to see it.")).toBeInTheDocument();
    });

    it("tells a holder of a firm with no provider to record an own search, and not an Adviser", async () => {
      const noProvider = { ...tenant, screening: { connection: null, approvalWaits: true, repeatDays: 30, country: null, countryName: null } };
      const w = world({ record: submitted({ screening: holderScreening({ state: "NotAsked", screened: false }) }) });
      const sentence = "Your firm has no screening provider. Record your own search on the Screening page.";
      const { unmount } = renderPortal(admin(), customerRoutes, tabPath, readsOf(w), noProvider);

      await screen.findByRole("heading", { name: "Status" });
      expect(within(card("Status")).getByText(sentence)).toBeInTheDocument();
      unmount();

      renderPortal(adviserMe(), customerRoutes, tabPath, readsOf({ ...w, record: submitted({ screening: { state: "NotAsked", approvalWaits: true } }) }), noProvider);
      await screen.findByRole("heading", { name: "Status" });
      expect(within(card("Status")).queryByText(sentence)).not.toBeInTheDocument();
    });

    it("draws no row with no record", async () => {
      renderDueDiligence(admin(), tabPath, world({ record: noRecord, evidence: noEvidence }));

      await screen.findByRole("heading", { name: "Status" });
      expect(within(card("Status")).queryByText(/^Screening:/)).not.toBeInTheDocument();
    });
  });

  describe("a decision and the indicators (SC17)", () => {
    it.each([
      [true, "Screened at the decision: yes"],
      [false, "Screened at the decision: no"],
    ])("says whether the record was screened at the decision (%s)", async (screened, line) => {
      renderDueDiligence(adviserMe(), tabPath, world({ record: approved({ ...approvalForAdviser, screened }) }));

      await screen.findByRole("heading", { name: "Status" });
      expect(within(card("Status")).getByText(line)).toBeInTheDocument();
    });

    it("draws no row for a decision from before KY6, and says it of a decline too", async () => {
      const { unmount } = renderDueDiligence(admin(), tabPath, world({ record: approved({ ...approval, screened: null }) }));

      await screen.findByRole("heading", { name: "Status" });
      expect(within(card("Status")).queryByText(/Screened at the decision/)).not.toBeInTheDocument();
      unmount();

      const base = declined();
      renderDueDiligence(
        admin(),
        tabPath,
        world({ record: { ...base, submission: { ...base.submission!, decision: { ...base.submission!.decision!, screened: false } } } }),
      );
      await screen.findByRole("heading", { name: "Status" });
      expect(within(card("Status")).getByText("Screened at the decision: no")).toBeInTheDocument();
    });

    it("reads the two indicators of a match with their words, at the decision", async () => {
      renderDueDiligence(
        admin(),
        tabPath,
        world({ record: approved({ ...approval, indicators: ["PoliticallyExposedPersonMatch", "SanctionsMatch"] }) }),
      );

      await screen.findByRole("heading", { name: "Status" });
      expect(card("Status")).toHaveTextContent(
        "What the platform held at the decision:A hit as a politically exposed person is marked as a matchA hit on a sanctions list is marked as a match",
      );
    });

    it("reads the two indicators in the block Level of due diligence, with the sentence under the match as a politically exposed person", async () => {
      renderDueDiligence(admin(), tabPath, world({ record: record({ indicators: ["PoliticallyExposedPersonMatch", "SanctionsMatch"] }) }));

      const block = (await screen.findByRole("heading", { name: "Level of due diligence" })).closest("section") as HTMLElement;
      expect(block).toHaveTextContent(
        "A hit as a politically exposed person is marked as a match" +
          "This one is more than a fact to look at: the record is approved only at the enhanced level with the circumstance of a politically exposed person." +
          "A hit on a sanctions list is marked as a match",
      );
    });
  });
});

describe("the review on the status card (adviser-portal-due-diligence-review RV5)", () => {
  const reviewRecord = (review: Parameters<typeof approved>[1]) => approved(approval, review);

  beforeEach(() => {
    stubBrowser(tabPath);
  });

  it("shows a record that is due: the badge, since, the reasons, the last and the next review, the link and the sentence", async () => {
    renderDueDiligence(
      admin(),
      tabPath,
      world({ record: reviewRecord(staffReview({ reasons: ["TaxResidencyChanged", "RaisedByPerson"], nextReviewOn: "2028-02-03" })) }),
    );

    await screen.findByRole("heading", { name: "Status" });
    const section = card("Status");
    const badges = Array.from(section.querySelectorAll("[data-tone]")).map((badge) => badge.textContent);
    expect(badges).toEqual(["Approved", "Due for review"]);
    expect(within(section).getByText("Due for review")).toHaveAttribute("data-tone", "attention");
    expect(within(section).getByText("since 2027-05-04 04:00")).toBeInTheDocument();
    expect(within(section).getByText("Review reasons: Tax residency, Raised by a person")).toBeInTheDocument();
    expect(within(section).getByText("Last reviewed 2027-02-03 15:15")).toBeInTheDocument();
    expect(within(section).getByText("Next review on 2028-02-03")).toBeInTheDocument();
    expect(within(section).getByRole("link", { name: "Review" })).toHaveAttribute("href", `${tabPath}/review`);
    expect(within(section).getByText("Being due stops nothing. A person of the firm decides what follows.")).toBeInTheDocument();
  });

  it("names each of the nine kinds by its short name, and a kind it does not know by its name", async () => {
    const kinds = [
      "ScheduledReview",
      "TaxResidencyChanged",
      "BankAccountName",
      "ScreeningMatch",
      "EvidenceWithdrawn",
      "RiskRatingNotOnList",
      "RaisedByPerson",
      "MonitoringAlert",
      "RelianceEnded",
      "SomethingNew",
    ];
    renderDueDiligence(admin(), tabPath, world({ record: reviewRecord(staffReview({ reasons: kinds })) }));

    await screen.findByRole("heading", { name: "Status" });
    expect(
      within(card("Status")).getByText(
        "Review reasons: Review date, Tax residency, Bank account name, Screening match, Evidence withdrawn, Risk rating, Raised by a person, Monitoring alert, Reliance ended, SomethingNew",
      ),
    ).toBeInTheDocument();
  });

  it("says that the people who decide read the reasons when the record is due and the read gives none", async () => {
    renderDueDiligence(adviserMe(), tabPath, world({ record: reviewRecord({ ...notDueForAdviser, due: true, dueSince: "2027-05-03T16:00:04Z" }) }));

    await screen.findByRole("heading", { name: "Status" });
    const section = card("Status");
    expect(within(section).getByText("The reasons are read by the people of your firm who decide.")).toBeInTheDocument();
    expect(within(section).queryByText(/^Review reasons:/)).not.toBeInTheDocument();
  });

  it("shows a record that is not due with no badge, no since, no reasons and no sentence, and the last review and the link", async () => {
    renderDueDiligence(admin(), tabPath, world({ record: approved() }));

    await screen.findByRole("heading", { name: "Status" });
    const section = card("Status");
    expect(within(section).queryByText("Due for review")).not.toBeInTheDocument();
    expect(within(section).queryByText(/^since /)).not.toBeInTheDocument();
    expect(within(section).queryByText(/Review reasons|read by the people/)).not.toBeInTheDocument();
    expect(within(section).queryByText(/Being due stops nothing/)).not.toBeInTheDocument();
    expect(within(section).getByText("Last reviewed 2026-12-17 14:20")).toBeInTheDocument();
    expect(within(section).getByText("Next review on 2027-12-17")).toBeInTheDocument();
    expect(within(section).getByRole("link", { name: "Review" })).toBeInTheDocument();
  });

  it("says that the rating has no interval for a null next review", async () => {
    renderDueDiligence(admin(), tabPath, world({ record: reviewRecord(staffReview({ nextReviewOn: null })) }));

    await screen.findByRole("heading", { name: "Status" });
    expect(within(card("Status")).getByText("No review date: the rating has no interval.")).toBeInTheDocument();
  });

  it("shows no next review, and no placeholder for it, when the read leaves it out", async () => {
    renderDueDiligence(adviserMe(), tabPath, world({ record: reviewRecord(notDueForAdviser) }));

    await screen.findByRole("heading", { name: "Status" });
    const section = card("Status");
    expect(within(section).getByText("Last reviewed 2026-12-17 14:20")).toBeInTheDocument();
    expect(within(section).queryByText(/Next review|No review date/)).not.toBeInTheDocument();
  });

  it("shows no row of the review for a record whose review is null", async () => {
    renderDueDiligence(admin(), tabPath, world({ record: submitted() }));

    await screen.findByRole("heading", { name: "Status" });
    const section = card("Status");
    expect(within(section).queryByText(/Last reviewed|Due for review|Next review/)).not.toBeInTheDocument();
    expect(within(section).queryByRole("link", { name: "Review" })).not.toBeInTheDocument();
  });
});

describe("a company or a trust on the tab (adviser-portal-due-diligence-entities)", () => {
  beforeEach(() => {
    stubBrowser(tabPath);
  });

  const partyPath = (id: string) => `${tabPath}/parties/${id}`;

  it("lists what the record lacks but RelatedParty, then what each party lacks, with its name first (EN9)", async () => {
    renderDueDiligence(
      admin(),
      tabPath,
      world({
        record: trustRecord({
          missing: ["BeneficialOwner", "RelatedParty"],
          parties: trustRecord().parties.map((party) => (party.id === robinId ? { ...party, missing: ["Address"] } : party)),
        }),
        evidence: trustEvidence(),
      }),
    );

    const status = (await screen.findByRole("heading", { name: "Status" })).closest("section") as HTMLElement;
    await within(status).findByText("Before this record can be submitted:");
    expect(within(status).getAllByRole("listitem").map((item) => item.textContent)).toEqual([
      "A beneficial owner is missing.",
      "Harper Family Trust: name is not verified.",
      "Harper Family Trust: structure is not verified.",
      "Robin Harper: address is missing.",
      "Robin Harper: name is not verified.",
      "Robin Harper: date of birth is not verified.",
      "Robin Harper: authority to act is not verified.",
      "Jamie Harper: name is not verified.",
      "Jamie Harper: date of birth is not verified.",
    ]);
  });

  it("shows the kind of holder and the trust as an entity, with the lines of the name, the structure and the address (EN10)", async () => {
    renderDueDiligence(admin(), tabPath, world({ record: trustRecord(), evidence: trustEvidence() }));

    const particulars = (await screen.findByRole("heading", { name: "Particulars" })).closest("section") as HTMLElement;
    const item = (label: string) => within(particulars).getByText(label).parentElement as HTMLElement;
    expect(item("Kind of holder")).toHaveTextContent("Trust");
    expect(item("Legal name")).toHaveTextContent("Harper Family TrustNot verified");
    expect(item("Legal form")).toHaveTextContent("Discretionary family trust");
    expect(item("Formed under the law of")).toHaveTextContent("New Zealand");
    expect(item("Registration number")).toHaveTextContent("Not provided");
    expect(item("Formed on")).toHaveTextContent("2015-06-02");
    expect(item("Registered office or address")).toHaveTextContent("18 Example RoadKaroriWellington 6012New Zealand");
    expect(item("Ownership and control structure")).toHaveTextContent(`${trustStructure}Not verified`);
    expect(item("Classes of beneficiaries")).toHaveTextContent("The children and grandchildren of Robin and Jamie Harper.");
    expect(item("Charitable objects")).toHaveTextContent("Not provided");
    expect(within(particulars).queryByText("Date of birth")).not.toBeInTheDocument();
  });

  it("names who verified the name and the structure when a verification in force kept what the record holds now (EN10)", async () => {
    const changed = trustRecord();
    changed.parties[0] = { ...changed.parties[0], unverified: [], entity: { ...trustEntity, structure: `${trustStructure} Amended.` } };
    const { unmount } = renderDueDiligence(
      admin(),
      tabPath,
      world({ record: trustRecord({ parties: [{ ...trustRecord().parties[0], unverified: [] }] }), evidence: trustEvidence({ unverified: [], verifications: [entityVerification()] }) }),
    );
    const particulars = (await screen.findByRole("heading", { name: "Particulars" })).closest("section") as HTMLElement;
    expect(within(particulars).getAllByText("verified by Alex Adviser on 2027-02-01")).toHaveLength(2);
    unmount();

    renderDueDiligence(admin(), tabPath, world({ record: changed, evidence: trustEvidence({ unverified: [], verifications: [entityVerification()] }) }));
    const again = (await screen.findByRole("heading", { name: "Particulars" })).closest("section") as HTMLElement;
    // The name is covered; the structure changed since, and the line of a structure compares what was kept.
    expect(within(again).getAllByText("verified by Alex Adviser on 2027-02-01")).toHaveLength(1);
  });

  it("shows a company without the fields of a trust", async () => {
    renderDueDiligence(admin(), tabPath, world({ record: companyRecord(), evidence: noEvidence }));

    const particulars = (await screen.findByRole("heading", { name: "Particulars" })).closest("section") as HTMLElement;
    expect(within(particulars).getByText("Company")).toBeInTheDocument();
    expect(within(particulars).getByText("Example Joinery Limited")).toBeInTheDocument();
    expect(within(particulars).getByText("1234567")).toBeInTheDocument();
    expect(within(particulars).queryByText("Classes of beneficiaries")).not.toBeInTheDocument();
    expect(within(particulars).queryByText("Charitable objects")).not.toBeInTheDocument();
  });

  it("lists the related parties with what each is, under due diligence or named only, and what is still to do (EN11)", async () => {
    renderDueDiligence(admin(), tabPath, world({ record: trustRecord(), evidence: trustEvidence() }));

    const section = (await screen.findByRole("heading", { name: "Related parties" })).closest("section") as HTMLElement;
    expect(within(section).getByRole("link", { name: "Add a person" })).toHaveAttribute("href", `${tabPath}/parties/new?kind=person`);
    expect(within(section).getByRole("link", { name: "Add an entity" })).toHaveAttribute("href", `${tabPath}/parties/new?kind=entity`);
    const table = section.querySelector("table")!;
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual(["Name", "What it is", "Due diligence", "Still to do"]);
    const rows = within(table).getAllByRole("row").slice(1);
    expect(rows.map((row) => within(row).getAllByRole("cell").map((cell) => cell.textContent))).toEqual([
      [
        "Robin HarperPerson",
        "TrusteeSettlorBeneficial owner, by effective controlActs on behalf of the customerHolds the customer's login",
        "Under due diligence",
        "0 missing, 3 not verified",
      ],
      ["Jamie HarperPerson", "TrusteeSettlorBeneficial owner, by effective control", "Under due diligence", "0 missing, 2 not verified"],
      ["Example Trustees (2015) LimitedEntity", "Trustee", "Named only", ""],
    ]);
    expect(within(rows[0]).getByRole("link", { name: "Robin Harper" })).toHaveAttribute("href", partyPath(robinId));
    expect(within(rows[2]).getByRole("link", { name: "Example Trustees (2015) Limited" })).toHaveAttribute("href", partyPath(trusteeCompanyId));
    expect(within(rows[0]).getByText("0 missing, 3 not verified")).toHaveClass("text-status-attention-foreground");
    expect(within(rows[2]).getByText("Named only")).not.toHaveAttribute("data-tone");
  });

  it("says that a company or a trust has no related party yet, and that an individual has none", async () => {
    const { unmount } = renderDueDiligence(admin(), tabPath, world({ record: companyRecord({ parties: [companyRecord().parties[0]] }), evidence: noEvidence }));
    expect(
      await screen.findByText("No related party yet. Add the trustees, the directors, the people who own or control the customer, and the person who acts for it."),
    ).toBeInTheDocument();
    unmount();

    renderDueDiligence(admin(), tabPath);
    expect(
      await screen.findByText("No related party. Add one when someone else acts for this customer, or owns or controls what the customer holds."),
    ).toBeInTheDocument();
    const section = screen.getByRole("heading", { name: "Related parties" }).closest("section") as HTMLElement;
    expect(within(section).getByRole("link", { name: "Add a person" })).toBeInTheDocument();
  });

  it("disables the buttons with no record, and shows none once the submission is not in preparation", async () => {
    const { unmount } = renderDueDiligence(admin(), tabPath, world({ record: noRecord, evidence: noEvidence }));
    const section = (await screen.findByRole("heading", { name: "Related parties" })).closest("section") as HTMLElement;
    expect(within(section).getByRole("button", { name: "Add a person" })).toBeDisabled();
    expect(within(section).getByRole("button", { name: "Add an entity" })).toBeDisabled();
    expect(within(section).getByText("Record the particulars first.")).toBeInTheDocument();
    unmount();

    renderDueDiligence(admin(), tabPath, world({ record: submitted({ ...trustRecord(), submission: submitted().submission }), evidence: trustEvidence() }));
    const closed = (await screen.findByRole("heading", { name: "Related parties" })).closest("section") as HTMLElement;
    expect(within(closed).queryByRole("link", { name: "Add a person" })).not.toBeInTheDocument();
    expect(within(closed).queryByRole("button", { name: "Add a person" })).not.toBeInTheDocument();
  });

  it("shows the evidence of the Customer party only, the entity table first and no identity table for an entity without one", async () => {
    renderDueDiligence(admin(), tabPath, world({ record: trustRecord(), evidence: trustEvidence() }));

    const entity = (await screen.findByRole("heading", { name: "Entity and authority documents" })).closest("section") as HTMLElement;
    expect(within(entity).getByRole("link", { name: "Record an entity document" })).toHaveAttribute("href", `${tabPath}/documents/new?group=entity`);
    const rows = within(entity.querySelector("table")!).getAllByRole("row").slice(1);
    expect(rows).toHaveLength(1);
    expect(within(rows[0]).getByRole("link", { name: "Trust deed" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Identity documents" })).not.toBeInTheDocument();
    // Robin's passport is on Robin's page, not on the tab.
    expect(screen.queryByRole("link", { name: "Passport" })).not.toBeInTheDocument();
    const headings = screen.getAllByRole("heading").map((heading) => heading.textContent);
    expect(headings.indexOf("Entity and authority documents")).toBeLessThan(headings.indexOf("Supporting documents"));
  });

  it("lists the former parties after the evidence, by the name of the evidence read (EN16)", async () => {
    renderDueDiligence(
      admin(),
      tabPath,
      world({
        record: trustRecord(),
        evidence: trustEvidence({}, [
          { id: formerPartyId, kind: "Person", role: "Related", former: true, name: "Sam Harper", unverified: [], documents: [passport()], verifications: [verification()] },
          { id: "f0f00000-0000-0000-0000-000000000002", kind: "Entity", role: "Related", former: true, unverified: [], documents: [trustDeed()], verifications: [] },
        ]),
      }),
    );

    const section = (await screen.findByRole("heading", { name: "Former parties" })).closest("section") as HTMLElement;
    expect(within(section).getByText("These parties were in an earlier submission. Their evidence stays on the record.")).toBeInTheDocument();
    const table = section.querySelector("table")!;
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual(["Name", "Kind", "Documents", "Verifications"]);
    expect(within(table).getAllByRole("row").slice(1).map((row) => within(row).getAllByRole("cell").map((cell) => cell.textContent))).toEqual([
      ["Sam Harper", "Person", "1", "1"],
      ["Former party", "Entity", "1", "0"],
    ]);
    expect(within(table).getByRole("link", { name: "Sam Harper" })).toHaveAttribute("href", partyPath(formerPartyId));
    const headings = screen.getAllByRole("heading").map((heading) => heading.textContent);
    expect(headings.indexOf("Former parties")).toBeGreaterThan(headings.indexOf("Verifications"));
  });

  it("shows no section of former parties when there is none (EN16)", async () => {
    renderDueDiligence(admin(), tabPath, world({ record: trustRecord(), evidence: trustEvidence() }));

    await screen.findByRole("heading", { name: "Related parties" });
    expect(screen.queryByRole("heading", { name: "Former parties" })).not.toBeInTheDocument();
  });

  it("shows Satisfied without verification with its text and sentence when riskMitigated is not null (EN18)", async () => {
    const { unmount } = renderDueDiligence(admin(), tabPath, world({ record: trustRecord(), evidence: trustEvidence() }));
    const level = (await screen.findByRole("heading", { name: "Level of due diligence" })).closest("section") as HTMLElement;
    const item = within(level).getByText("Satisfied without verification").parentElement as HTMLElement;
    expect(item).toHaveTextContent(trustEnhanced.riskMitigated);
    expect(item).toHaveTextContent("The record asks for no verification of an address or of a source while this stands.");
    unmount();

    renderDueDiligence(admin(), tabPath, world({ record: trustRecord({ enhanced: { ...trustEnhanced, riskMitigated: null } }), evidence: trustEvidence() }));
    await screen.findByRole("heading", { name: "Level of due diligence" });
    expect(screen.queryByText("Satisfied without verification")).not.toBeInTheDocument();
  });
});
