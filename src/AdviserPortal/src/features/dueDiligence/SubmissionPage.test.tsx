import { screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  admin,
  adviserMe,
  approvalForAdviser,
  approvedWithChange,
  addressVerification,
  approval,
  customerId,
  enhancedPart,
  enhancedRelationship,
  evidence,
  passport,
  saleAgreement,
  sourceOfWealth,
  sourceVerification,
  sourceVerificationId,
  addressVerificationId,
  renderDueDiligence,
  submissionItem,
  verification,
  verificationId,
  world,
  formerPartyId,
  robin,
  robinId,
  trustEntity,
  trustEvidence,
  trustPartyId,
  trustRecord,
  trustRelationship,
} from "@/test/dueDiligence";
import { stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

const path = (number: number) => `/customers/${customerId}/due-diligence/submissions/${number}`;

describe("one submission (adviser-portal-due-diligence DD21, DD8, DD1)", () => {
  beforeEach(() => {
    stubBrowser(path(1));
  });

  it("shows the submission as it was, under the header with the tab Due diligence current", async () => {
    renderDueDiligence(admin(), path(1), world({ record: approvedWithChange("InPreparation"), items: [submissionItem()] }));

    expect(await screen.findByRole("heading", { name: "Submission 1" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { level: 1, name: "Jordan Lee" })).toBeInTheDocument();
    const nav = screen.getByRole("navigation", { name: "Customer pages" });
    expect(within(nav).getByRole("link", { name: "Due diligence" })).toHaveAttribute("aria-current", "page");

    expect(screen.getAllByText("Approved")[0]).toHaveAttribute("data-tone", "done");
    expect(screen.getByText("Submitted by Alex Adviser on 2026-12-16 16:00")).toBeInTheDocument();
    expect(screen.getByText("Approved by Taylor Admin on 2026-12-17 14:20")).toBeInTheDocument();
    expect(screen.getByText("Risk rating: Low")).toBeInTheDocument();
    const particulars = screen.getByRole("heading", { name: "Particulars" }).closest("section") as HTMLElement;
    expect(within(particulars).getByText("Jordan Mere Lee")).toBeInTheDocument();
    expect(within(particulars).queryByText(/verified by/)).not.toBeInTheDocument();
    expect(within(particulars).queryByText("Not verified")).not.toBeInTheDocument();
    expect(screen.getByText("Savings for retirement in a managed portfolio.")).toBeInTheDocument();
    // No action: the buttons are those of the header of the customer page, with Tell the firm
    // (adviser-portal-account-monitoring AM7).
    expect(screen.getAllByRole("button").map((button) => button.getAttribute("aria-label") ?? button.textContent)).toEqual([
      "Tell the firm",
      "Disable",
      "Copy id",
    ]);
  });

  it("shows the verifications it rests on in their state of today", async () => {
    renderDueDiligence(
      admin(),
      path(1),
      world({
        items: [submissionItem()],
        evidence: evidence(
          [passport()],
          [
            verification({ withdrawn: { by: { id: "x", name: "Taylor Admin" }, at: "2026-12-18T00:00:00Z", reason: "Wrong Customer." } }),
            verification({ id: "7e700000-0000-0000-0000-000000000009", verifiedOn: "2026-12-19" }),
          ],
        ),
      }),
    );

    const restsOn = (await screen.findByRole("heading", { name: "It rests on" })).closest("section") as HTMLElement;
    expect(within(restsOn).getByText("Withdrawn by Taylor Admin on 2026-12-18 13:00: Wrong Customer.")).toBeInTheDocument();
    expect(within(restsOn).queryByText("2026-12-19")).not.toBeInTheDocument();
    expect(verificationId).toBe(submissionItem().restsOn[0]);
  });

  it("leaves the rating, its reason and the note out for an Adviser", async () => {
    renderDueDiligence(adviserMe(), path(1), world({ items: [submissionItem({ decision: approvalForAdviser })] }));

    await screen.findByRole("heading", { name: "Submission 1" });
    expect(screen.getByText("Approved by Taylor Admin on 2026-12-17 14:20")).toBeInTheDocument();
    expect(screen.queryByText(/Risk rating/)).not.toBeInTheDocument();
    expect(screen.queryByText(/Reason for the rating/)).not.toBeInTheDocument();
  });

  it("says a discarded submission was discarded and shows no block", async () => {
    renderDueDiligence(
      admin(),
      path(2),
      world({
        items: [
          submissionItem({
            number: 2,
            status: "Discarded",
            submittedBy: null,
            submittedAt: null,
            decision: null,
            discarded: { by: { id: "x", name: "Alex Adviser" }, at: "2026-12-19T00:00:00Z" },
          }),
        ],
      }),
    );

    expect(await screen.findByText("This submission was discarded. What it held was not kept.")).toBeInTheDocument();
    expect(screen.getByText("Discarded by Alex Adviser on 2026-12-19 13:00")).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Particulars" })).not.toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "It rests on" })).not.toBeInTheDocument();
  });

  it("shows Not found under the header for a number the record does not have", async () => {
    renderDueDiligence(admin(), path(7), world({ items: [submissionItem()] }));

    expect(await screen.findByText("Not found")).toBeInTheDocument();
    expect(screen.getByRole("heading", { level: 1, name: "Jordan Lee" })).toBeInTheDocument();
  });
});

describe("the level of one submission (adviser-portal-due-diligence-enhanced ED16)", () => {
  beforeEach(() => {
    stubBrowser(path(1));
  });

  const enhancedItem = () =>
    submissionItem({
      level: "Enhanced",
      enhanced: enhancedPart,
      relationship: enhancedRelationship,
      decision: { ...approval, level: "Enhanced", indicators: ["AddressOverseas", "TaxResidencyOverseas"] },
      restsOn: [verificationId, addressVerificationId, sourceVerificationId],
    });

  it("shows the level, the source of wealth, the enhanced part without the indicators of today, and the decision's level and indicators", async () => {
    renderDueDiligence(
      admin(),
      path(1),
      world({
        items: [enhancedItem()],
        evidence: evidence([passport(), saleAgreement()], [verification(), addressVerification(), sourceVerification()]),
      }),
    );

    const top = (await screen.findByRole("heading", { name: "Submission 1" })).closest("section") as HTMLElement;
    expect(within(top).getByText("Level: Enhanced due diligence")).toBeInTheDocument();
    expect(within(top).getByText("Enhanced due diligence")).toBeInTheDocument();
    expect(top).toHaveTextContent("What the platform held at the decision:The address is outside New ZealandThe tax profile says tax residency overseas");

    const relationship = screen.getByRole("heading", { name: "Relationship" }).closest("section") as HTMLElement;
    expect(within(relationship).getByText(sourceOfWealth)).toBeInTheDocument();

    const block = screen.getByRole("heading", { name: "Level of due diligence" }).closest("section") as HTMLElement;
    expect(within(block).getAllByRole("term").map((term) => term.textContent)).toEqual([
      "Level",
      "Circumstances",
      "Why it applies",
      "The firm examines",
    ]);
    expect(block).toHaveTextContent(enhancedPart.reason);

    const restsOn = screen.getByRole("heading", { name: "It rests on" }).closest("section") as HTMLElement;
    expect(within(restsOn).getByText(`Source of wealth: ${sourceOfWealth}`)).toBeInTheDocument();
    expect(within(restsOn).getByText(/^Address:/)).toBeInTheDocument();
  });

  it("shows Standard due diligence for a submission at the standard level, with no enhanced row", async () => {
    renderDueDiligence(admin(), path(1), world({ items: [submissionItem()] }));

    const top = (await screen.findByRole("heading", { name: "Submission 1" })).closest("section") as HTMLElement;
    expect(within(top).getByText("Level: Standard due diligence")).toBeInTheDocument();
    const block = screen.getByRole("heading", { name: "Level of due diligence" }).closest("section") as HTMLElement;
    expect(within(block).getAllByRole("term").map((term) => term.textContent)).toEqual(["Level"]);
  });
});

describe("a submission and the screening (adviser-portal-due-diligence-screening SC17)", () => {
  beforeEach(() => {
    stubBrowser(path(1));
  });

  it("says whether the record was screened at the decision, and the indicators of a match", async () => {
    renderDueDiligence(
      admin(),
      path(1),
      world({ items: [submissionItem({ decision: { ...approval, screened: false, indicators: ["SanctionsMatch"] } })] }),
    );

    const top = (await screen.findByRole("heading", { name: "Submission 1" })).closest("section") as HTMLElement;
    expect(within(top).getByText("Screened at the decision: no")).toBeInTheDocument();
    expect(top).toHaveTextContent("What the platform held at the decision:A hit on a sanctions list is marked as a match");
  });

  it("draws no row for a decision from before KY6", async () => {
    renderDueDiligence(adviserMe(), path(1), world({ items: [submissionItem({ decision: { ...approvalForAdviser, screened: null } })] }));

    const top = (await screen.findByRole("heading", { name: "Submission 1" })).closest("section") as HTMLElement;
    expect(within(top).queryByText(/Screened at the decision/)).not.toBeInTheDocument();
  });
});

describe("what a submission answers (adviser-portal-due-diligence-review RV13)", () => {
  beforeEach(() => {
    stubBrowser(path(2));
  });

  it("says how many review reasons it answers, beside It rests on, with a link to the Review page", async () => {
    renderDueDiligence(admin(), path(2), world({ record: approvedWithChange("Submitted"), items: [submissionItem({ number: 2, status: "Submitted", decision: null, answers: ["a1", "a2"] })] }));

    const restsOn = (await screen.findByRole("heading", { name: "It rests on" })).closest("section") as HTMLElement;
    expect(within(restsOn).getByText(/It answers/).textContent).toBe("It answers 2 review reasons. Review");
    expect(within(restsOn).getByRole("link", { name: "Review" })).toHaveAttribute("href", `/customers/${customerId}/due-diligence/review`);
  });

  it("says 1 review reason in the singular", async () => {
    renderDueDiligence(admin(), path(2), world({ record: approvedWithChange("Submitted"), items: [submissionItem({ number: 2, status: "Submitted", decision: null, answers: ["a1"] })] }));

    await screen.findByRole("heading", { name: "It rests on" });
    expect(screen.getByText(/It answers/).textContent).toBe("It answers 1 review reason. Review");
  });

  it("shows nothing for a submission that answers none", async () => {
    renderDueDiligence(admin(), path(2), world({ record: approvedWithChange("Submitted"), items: [submissionItem({ number: 2 })] }));

    await screen.findByRole("heading", { name: "It rests on" });
    expect(screen.queryByText(/It answers/)).not.toBeInTheDocument();
  });
});

describe("the parties of a submission (adviser-portal-due-diligence-entities EN17)", () => {
  beforeEach(() => {
    stubBrowser(path(1));
  });

  const { kind: _kind, underDueDiligence: _under, unverified: _unverified, missing: _missing, ...robinAsKept } = robin;
  const trustItem = submissionItem({
    parties: [
      { id: trustPartyId, kind: "Entity", role: "Customer", entity: trustEntity },
      { ...robinAsKept, kind: "Person", note: "Gives instructions with Jamie." },
      {
        id: formerPartyId,
        kind: "Person",
        role: "Related",
        person: { firstName: "Sam", middleNames: null, familyName: "Harper", dateOfBirth: null, address: null },
        positions: ["Beneficiary"],
        beneficialOwner: null,
        actsOnBehalf: false,
        authority: null,
        holdsLogin: false,
        note: null,
      },
    ],
    relationship: trustRelationship,
  });

  it("shows the kind, the trust as an entity and the related parties as they were, a link for a party still on the record", async () => {
    renderDueDiligence(admin(), path(1), world({ record: trustRecord(), evidence: trustEvidence(), items: [trustItem] }));

    const particulars = (await screen.findByRole("heading", { name: "Particulars" })).closest("section") as HTMLElement;
    expect(within(particulars).getByText("Kind of holder").parentElement).toHaveTextContent("Trust");
    expect(within(particulars).getByText("Harper Family Trust")).toBeInTheDocument();
    expect(within(particulars).queryByText("Not verified")).not.toBeInTheDocument();
    const section = screen.getByRole("heading", { name: "Related parties" }).closest("section") as HTMLElement;
    const table = section.querySelector("table")!;
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual(["Name", "What it is"]);
    expect(within(table).getAllByRole("row").slice(1).map((row) => within(row).getAllByRole("cell").map((cell) => cell.textContent))).toEqual([
      [
        "Robin HarperPerson",
        "TrusteeSettlorBeneficial owner, by effective controlActs on behalf of the customerHolds the customer's loginGives instructions with Jamie.",
      ],
      ["Sam HarperPerson", "Beneficiary"],
    ]);
    expect(within(table).getByRole("link", { name: "Robin Harper" })).toHaveAttribute(
      "href",
      `/customers/${customerId}/due-diligence/parties/${robinId}`,
    );
    // Sam is on the record no longer: the evidence read does not list Sam.
    expect(within(table).queryByRole("link", { name: "Sam Harper" })).not.toBeInTheDocument();
  });

  it("shows an individual's submission as before, with no table of related parties", async () => {
    renderDueDiligence(admin(), path(1), world({ items: [submissionItem()] }));

    const particulars = (await screen.findByRole("heading", { name: "Particulars" })).closest("section") as HTMLElement;
    expect(within(particulars).getByText("Kind of holder").parentElement).toHaveTextContent("Individual");
    expect(screen.queryByRole("heading", { name: "Related parties" })).not.toBeInTheDocument();
  });
});
