import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { Party } from "@/features/dueDiligence/dueDiligenceApi";
import { bodyFromRead } from "@/features/dueDiligence/recordWrite";
import { chooseOption } from "@/test/chooseOption";
import {
  admin,
  approved,
  companyRecord,
  customerId,
  jamie,
  jamieId,
  noEvidence,
  noRecord,
  record,
  renderDueDiligence,
  robinId,
  trustEvidence,
  trustRecord,
  world,
  type World,
} from "@/test/dueDiligence";
import { problem, requestsTo, stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

const tabPath = `/customers/${customerId}/due-diligence`;
const newPath = (kind: string) => `${tabPath}/parties/new?kind=${kind}`;
const editPath = (id: string) => `${tabPath}/parties/${id}/edit`;
const dd = `/users/customers/${customerId}/due-diligence`;

function renderForm(path: string, w: World = world({ record: trustRecord(), evidence: trustEvidence() }), answer: () => Response = () => new Response(null, { status: 204 })) {
  return renderDueDiligence(admin(), path, w, (request) =>
    request.method === "PUT" && new URL(request.url).pathname === `/api${dd}` ? answer() : undefined,
  );
}

async function sentBody(requests: Request[]) {
  await waitFor(() => expect(requestsTo(requests, "PUT", dd)).toHaveLength(1));
  return JSON.parse(await requestsTo(requests, "PUT", dd)[0].clone().text());
}

const trustPositions = ["Trustee", "Settlor", "Protector", "Beneficiary"];
const ownership = "Owns more than 25 %, directly or through others";
const control = "Has effective control, directly or through others";

function standing() {
  return screen.getByRole("heading", { name: "What this party is to the customer" }).closest("section") as HTMLElement;
}

describe("the form of a party (adviser-portal-due-diligence-entities EN5 to EN7)", () => {
  beforeEach(() => {
    stubBrowser(newPath("person"));
  });

  it("opens for a person, with the particulars of a person and the positions of a trust (EN5)", async () => {
    renderForm(newPath("person"));

    expect(await screen.findByRole("heading", { name: "Add a person" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { level: 1, name: "Jordan Lee" })).toBeInTheDocument();
    for (const label of ["First name", "Middle names", "Family name", "Date of birth", "Address line 1", "Country"]) {
      expect(screen.getByLabelText(label)).toBeInTheDocument();
    }
    expect(screen.queryByLabelText("Legal name")).not.toBeInTheDocument();
    const section = standing();
    expect(
      within(section).getByText("Your firm says what this party is. The platform works out no ownership and marks no one as a beneficial owner."),
    ).toBeInTheDocument();
    expect(within(within(section).getByRole("group", { name: "Positions" })).getAllByRole("checkbox").map((box) => box.parentElement?.textContent)).toEqual(
      trustPositions,
    );
    expect(within(section).getByRole("checkbox", { name: ownership })).toBeInTheDocument();
    expect(within(section).getByRole("checkbox", { name: control })).toBeInTheDocument();
    expect(
      within(section).getByText(
        "A beneficial owner and a party that acts on behalf are under due diligence: the record asks for a date of birth and an address, a verification and, for a person, a screening. Any other party is named only.",
      ),
    ).toBeInTheDocument();
    expect(within(section).getByText("Gives instructions, signs, or uses the customer's login.")).toBeInTheDocument();
    expect(within(section).queryByLabelText("On what authority")).not.toBeInTheDocument();
    expect(within(section).queryByRole("checkbox", { name: "Holds the customer's login" })).not.toBeInTheDocument();
    expect(within(section).getByLabelText("Note")).toHaveAttribute("maxLength", "1000");
    expect(within(section).getByText("Everyone who reads this record reads the note. Do not write a suspicion here.")).toBeInTheDocument();

    fireEvent.click(within(section).getByRole("checkbox", { name: "Acts on behalf of the customer" }));
    expect(within(section).getByLabelText("On what authority")).toHaveAttribute("maxLength", "500");
    expect(within(section).getByText("Trustee under the deed. Enduring power of attorney of 3 March 2028.")).toBeInTheDocument();
    expect(within(section).getByRole("checkbox", { name: "Holds the customer's login" })).toBeInTheDocument();
  });

  it("opens for an entity with the particulars of an entity, no beneficial owner and no login, and the positions of a company (EN5)", async () => {
    renderForm(newPath("entity"), world({ record: companyRecord(), evidence: noEvidence }));

    expect(await screen.findByRole("heading", { name: "Add an entity" })).toBeInTheDocument();
    for (const label of ["Legal name", "Legal form", "Formed under the law of", "Registration number", "Formed on", "Address line 1", "Ownership and control structure"]) {
      expect(screen.getByLabelText(label)).toBeInTheDocument();
    }
    expect(screen.queryByLabelText("Classes of beneficiaries")).not.toBeInTheDocument();
    expect(screen.queryByLabelText("First name")).not.toBeInTheDocument();
    const section = standing();
    expect(within(within(section).getByRole("group", { name: "Positions" })).getAllByRole("checkbox").map((box) => box.parentElement?.textContent)).toEqual([
      "Director",
      "Shareholder",
      "Nominee director",
      "Nominee shareholder",
    ]);
    expect(within(section).queryByRole("checkbox", { name: ownership })).not.toBeInTheDocument();
    fireEvent.click(within(section).getByRole("checkbox", { name: "Acts on behalf of the customer" }));
    expect(within(section).getByLabelText("On what authority")).toBeInTheDocument();
    expect(within(section).queryByRole("checkbox", { name: "Holds the customer's login" })).not.toBeInTheDocument();
  });

  it("has no positions for an individual (EN5)", async () => {
    renderForm(newPath("person"), world());

    await screen.findByRole("heading", { name: "Add a person" });
    expect(within(standing()).queryByRole("group", { name: "Positions" })).not.toBeInTheDocument();
    expect(within(standing()).getByRole("checkbox", { name: ownership })).toBeInTheDocument();
  });

  it("sends the whole document with the new person added without an id, and returns to the tab (EN6)", async () => {
    const { requests, router } = renderForm(newPath("person"));

    fireEvent.change(await screen.findByLabelText("First name"), { target: { value: " Sam " } });
    fireEvent.change(screen.getByLabelText("Family name"), { target: { value: "Harper" } });
    fireEvent.change(screen.getByLabelText("Date of birth"), { target: { value: "2001-05-06" } });
    fireEvent.click(screen.getByRole("checkbox", { name: "Beneficiary" }));
    fireEvent.change(screen.getByLabelText("Note"), { target: { value: "A child of Robin and Jamie." } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    const read = bodyFromRead(trustRecord());
    expect(await sentBody(requests)).toEqual({
      ...read,
      parties: [
        ...read.parties,
        {
          role: "Related",
          person: { firstName: "Sam", middleNames: null, familyName: "Harper", dateOfBirth: "2001-05-06", address: null },
          positions: ["Beneficiary"],
          beneficialOwner: null,
          actsOnBehalf: false,
          authority: null,
          holdsLogin: false,
          note: "A child of Robin and Jamie.",
        },
      ],
    });
    await waitFor(() => expect(router.state.location.pathname).toBe(tabPath));
  });

  it("opens a party with what the read holds, sends it changed with its id, and returns to its page (EN6)", async () => {
    const { requests, router } = renderForm(editPath(jamieId));

    expect(await screen.findByLabelText("First name")).toHaveValue("Jamie");
    expect(screen.getByRole("checkbox", { name: "Trustee" })).toBeChecked();
    expect(screen.getByRole("checkbox", { name: "Settlor" })).toBeChecked();
    expect(screen.getByRole("checkbox", { name: control })).toBeChecked();
    expect(screen.getByRole("checkbox", { name: ownership })).not.toBeChecked();
    fireEvent.click(screen.getByRole("checkbox", { name: ownership }));
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    const body = await sentBody(requests);
    const read = bodyFromRead(trustRecord());
    expect(body.parties).toEqual([read.parties[0], read.parties[1], { ...read.parties[2], beneficialOwner: ["Ownership", "Control"] }, read.parties[3]]);
    await waitFor(() => expect(router.state.location.pathname).toBe(`${tabPath}/parties/${jamieId}`));
  });

  it("moves the login: the sentence, and holdsLogin false on the party that held it (EN6)", async () => {
    const { requests } = renderForm(editPath(jamieId));

    fireEvent.click(await screen.findByRole("checkbox", { name: "Acts on behalf of the customer" }));
    fireEvent.change(screen.getByLabelText("On what authority"), { target: { value: "Trustee under the deed." } });
    expect(screen.queryByText(/holds the login now/)).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("checkbox", { name: "Holds the customer's login" }));
    expect(screen.getByText("Robin Harper holds the login now. Saving moves it to this person.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    const body = await sentBody(requests);
    expect(body.parties.find((party: { id: string }) => party.id === robinId).holdsLogin).toBe(false);
    expect(body.parties.find((party: { id: string }) => party.id === jamieId)).toMatchObject({
      actsOnBehalf: true,
      authority: "Trustee under the deed.",
      holdsLogin: true,
    });
  });

  it("disables Save with the sentence when the party is nothing to the customer (EN7)", async () => {
    renderForm(newPath("person"));

    await screen.findByLabelText("First name");
    const sentence = "A related party needs a position, a beneficial ownership or an authority to act.";
    expect(screen.getByText(sentence)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Save" })).toBeDisabled();
    fireEvent.click(screen.getByRole("checkbox", { name: "Protector" }));
    expect(screen.queryByText(sentence)).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Save" })).toBeEnabled();
  });

  it("says that a record holds at most 30 parties, and shows no form (EN7)", async () => {
    const full = trustRecord();
    full.parties = [
      ...full.parties,
      ...Array.from({ length: 26 }, (_, index): Party => ({ ...jamie, id: `aaaa0000-0000-4000-8000-${String(index).padStart(12, "0")}` })),
    ];
    renderForm(newPath("person"), world({ record: full, evidence: trustEvidence() }));

    expect(await screen.findByText("A record holds at most 30 parties.")).toBeInTheDocument();
    expect(screen.queryByLabelText("First name")).not.toBeInTheDocument();
  });

  it("shows each 400 at its field and errors.Parties over the form (EN7)", async () => {
    renderForm(editPath(jamieId), undefined, () =>
      problem(400, {
        title: "Bad Request",
        errors: {
          Positions: ["Positions must name positions of this kind of holder, without a repeat."],
          Note: ["Note must be 1 to 1000 characters."],
          FamilyName: ["The family name is at most 100 characters."],
          Parties: ["A record holds at most 30 parties."],
        },
      }),
    );

    await screen.findByLabelText("First name");
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await within(screen.getByRole("group", { name: "Positions" })).findByText(/^Positions must name/)).toBeInTheDocument();
    expect(screen.getByText("Note must be 1 to 1000 characters.")).toBeInTheDocument();
    expect(screen.getByText("The family name is at most 100 characters.")).toBeInTheDocument();
    expect(screen.getByText("A record holds at most 30 parties.")).toBeInTheDocument();
  });

  it("shows the conflict notice on a 409, keeps what was typed and sends nothing again (EN7)", async () => {
    const { requests } = renderForm(editPath(jamieId), undefined, () => problem(409, { title: "Conflict", code: "stale_row_version" }));

    fireEvent.change(await screen.findByLabelText("Note"), { target: { value: "Lives overseas." } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText("This row changed. Reload and try again.")).toBeInTheDocument();
    expect(screen.getByLabelText("Note")).toHaveValue("Lives overseas.");
    expect(requestsTo(requests, "PUT", dd)).toHaveLength(1);
  });

  it("returns to the page of the party on Cancel and sends nothing", async () => {
    const { requests, router } = renderForm(editPath(jamieId));

    await screen.findByLabelText("First name");
    fireEvent.click(screen.getByRole("link", { name: "Cancel" }));

    await waitFor(() => expect(router.state.location.pathname).toBe(`${tabPath}/parties/${jamieId}`));
    expect(requestsTo(requests, "PUT", dd)).toHaveLength(0);
  });

  it("shows the sentence of a submission that is not in preparation, and no form", async () => {
    renderForm(newPath("person"), world({ record: approved() }));

    expect(await screen.findByText("The record is approved. Start a change on the Due diligence tab.")).toBeInTheDocument();
    expect(screen.queryByLabelText("First name")).not.toBeInTheDocument();
  });

  it("asks for the particulars first with no record, and says Not found for a party the record does not have", async () => {
    const { unmount } = renderForm(newPath("person"), world({ record: noRecord, evidence: noEvidence }));
    expect(await screen.findByText("Record the particulars first.")).toBeInTheDocument();
    unmount();

    renderForm(editPath("99999999-0000-4000-8000-000000000000"), world({ record: record() }));
    expect(await screen.findByText("Not found")).toBeInTheDocument();
  });

  it("sends an entity with its particulars, and null for an empty field", async () => {
    const { requests } = renderForm(newPath("entity"), world({ record: companyRecord(), evidence: noEvidence }));

    fireEvent.change(await screen.findByLabelText("Legal name"), { target: { value: "Carter Holdings Limited" } });
    await chooseOption("Formed under the law of", "New Zealand");
    fireEvent.click(screen.getByRole("checkbox", { name: "Shareholder" }));
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    const added = (await sentBody(requests)).parties[2];
    expect(added).toEqual({
      role: "Related",
      entity: {
        legalName: "Carter Holdings Limited",
        legalForm: null,
        country: "NZ",
        registrationNumber: null,
        formedOn: null,
        address: null,
        structure: null,
      },
      positions: ["Shareholder"],
      beneficialOwner: null,
      actsOnBehalf: false,
      authority: null,
      holdsLogin: false,
      note: null,
    });
  });
});
