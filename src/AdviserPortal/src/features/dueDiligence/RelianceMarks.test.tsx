import { screen, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import {
  admin,
  customerId,
  evidence,
  partyId,
  passport,
  renderDueDiligence,
  robinId,
  submitted,
  trustEvidence,
  trustRecord,
  world,
} from "@/test/dueDiligence";
import { stubBrowser } from "@/test/fees";
import { relianceVerification } from "@/test/reliance";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

// adviser-portal-due-diligence-reliance "A party that rests on another firm" (RL11).

const tabPath = `/customers/${customerId}/due-diligence`;
const restsOn = "Rests on another firm's due diligence";
const awaited = "Verification records awaited";

function section(name: string) {
  return screen.getByRole("heading", { name }).closest("section") as HTMLElement;
}

describe("a party that rests on another firm (adviser-portal-due-diligence-reliance RL11)", () => {
  it("says so beside the Customer party and on the decision card, with the records awaited, in no tone of attention, and disables nothing", async () => {
    stubBrowser(tabPath);
    const jordan = { ...submitted().parties[0], reliedOn: true, relianceRecordsAwaited: true };
    renderDueDiligence(admin(), tabPath, world({ record: submitted({ parties: [jordan] }), evidence: evidence([passport()], [relianceVerification("Requested")]) }));

    const card = (await screen.findByRole("heading", { name: "Decision" })).closest("section") as HTMLElement;
    expect(
      within(card).getByText(
        "Jordan Mere Lee: a person of your firm recorded that another firm verified this party. Your firm decides and rates this customer itself. Its verification records were requested and have not come.",
      ),
    ).toBeInTheDocument();
    expect(within(card).getByRole("button", { name: "Approve" })).not.toBeDisabled();
    expect(within(card).getByText(/^Jordan Mere Lee: a person of your firm/).className).not.toContain("attention");

    const particulars = section("Particulars");
    expect(within(particulars).getByText(restsOn)).toHaveAttribute("data-tone", "neutral");
    expect(within(particulars).getByText(awaited)).toHaveAttribute("data-tone", "neutral");
  });

  it("says no records awaited when the flag is false, and no sentence of them on the card", async () => {
    stubBrowser(tabPath);
    const jordan = { ...submitted().parties[0], reliedOn: true, relianceRecordsAwaited: false };
    renderDueDiligence(admin(), tabPath, world({ record: submitted({ parties: [jordan] }) }));

    const card = (await screen.findByRole("heading", { name: "Decision" })).closest("section") as HTMLElement;
    expect(
      within(card).getByText("Jordan Mere Lee: a person of your firm recorded that another firm verified this party. Your firm decides and rates this customer itself."),
    ).toBeInTheDocument();
    expect(within(section("Particulars")).getByText(restsOn)).toBeInTheDocument();
    expect(screen.queryByText(awaited)).not.toBeInTheDocument();
  });

  it("says so beside a related party in the table of related parties and on its page", async () => {
    stubBrowser(tabPath);
    const record = trustRecord();
    record.parties = record.parties.map((party) => (party.id === robinId ? { ...party, reliedOn: true, relianceRecordsAwaited: true } : party));
    renderDueDiligence(admin(), tabPath, world({ record, evidence: trustEvidence() }));

    const related = (await screen.findByRole("heading", { name: "Related parties" })).closest("section") as HTMLElement;
    expect(within(related).getAllByText(restsOn)).toHaveLength(1);
    expect(within(related).getAllByText(awaited)).toHaveLength(1);
  });

  it("says so on the page of a party", async () => {
    const path = `${tabPath}/parties/${robinId}`;
    stubBrowser(path);
    const record = trustRecord();
    record.parties = record.parties.map((party) => (party.id === robinId ? { ...party, reliedOn: true, relianceRecordsAwaited: false } : party));
    renderDueDiligence(admin(), path, world({ record, evidence: trustEvidence() }));

    expect(await screen.findByText(restsOn)).toHaveAttribute("data-tone", "neutral");
    expect(screen.queryByText(awaited)).not.toBeInTheDocument();
  });

  it("draws none of the marks for a party that rests on no other firm", async () => {
    stubBrowser(tabPath);
    renderDueDiligence(admin(), tabPath, world({ record: submitted() }));

    await screen.findByRole("heading", { name: "Decision" });
    expect(screen.queryByText(restsOn)).not.toBeInTheDocument();
    expect(screen.queryByText(/a person of your firm recorded that another firm verified/)).not.toBeInTheDocument();
    void partyId;
  });
});
