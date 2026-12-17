import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  admin,
  alex as alexRef,
  approved,
  approvedWithChange,
  customerId,
  declined,
  enhancedPart,
  enhancedRecord,
  evidence,
  karori,
  noEvidence,
  noRecord,
  partyId,
  passport,
  record,
  renderDueDiligence,
  robin,
  robinId,
  saleAgreement,
  sourceOfWealth,
  sourceVerification,
  submitted,
  verification,
  world,
  type World,
  companyRecord,
  jamieId,
  trustEnhanced,
  trustEvidence,
  trustPartyId,
  trustRecord,
  trustStructure,
  entityVerification,
} from "@/test/dueDiligence";
import { bodyFromRead } from "@/features/dueDiligence/recordWrite";
import { chooseOption, openSelect } from "@/test/chooseOption";
import { problem, requestsTo, stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

const tabPath = `/customers/${customerId}/due-diligence`;
const formPath = `${tabPath}/edit`;
const dd = `/users/customers/${customerId}/due-diligence`;

function renderForm(w: World = world(), answer: () => Response = () => new Response(null, { status: 204 })) {
  return renderDueDiligence(admin(), formPath, w, (request) =>
    request.method === "PUT" && new URL(request.url).pathname === `/api${dd}` ? answer() : undefined,
  );
}

async function sentBody(requests: Request[]) {
  await waitFor(() => expect(requestsTo(requests, "PUT", dd)).toHaveLength(1));
  return JSON.parse(await requestsTo(requests, "PUT", dd)[0].clone().text());
}

describe("the form of the record (adviser-portal-due-diligence DD13, DD14)", () => {
  beforeEach(() => {
    stubBrowser(formPath);
  });

  it("opens with the read under the header, and sends the whole document with the id of the party and the row version", async () => {
    const { requests, router } = renderForm();

    expect(await screen.findByLabelText("First name")).toHaveValue("Jordan");
    expect(screen.getByRole("heading", { level: 1, name: "Jordan Lee" })).toBeInTheDocument();
    expect(screen.getByText("Individual")).toBeInTheDocument();
    expect(screen.getByLabelText("Middle names")).toHaveValue("Mere");
    expect(screen.getByLabelText("Family name")).toHaveValue("Lee");
    expect(screen.getByLabelText("Date of birth")).toHaveValue("1984-03-17");
    expect(screen.getByLabelText("Address line 1")).toHaveValue("12 Kelburn Parade");
    expect(screen.getByLabelText("Address line 4")).toHaveValue("");
    await waitFor(() => expect(screen.getByLabelText("Country")).toHaveTextContent("New Zealand"));
    expect(screen.getByLabelText("Purpose of the relationship")).toHaveValue("Savings for retirement in a managed portfolio.");
    expect(screen.getByLabelText("Expected deposits in a year")).toHaveValue("60000");
    for (const input of screen.getAllByRole("textbox")) {
      expect(input).not.toBeRequired();
    }

    fireEvent.change(screen.getByLabelText("Middle names"), { target: { value: "" } });
    fireEvent.change(screen.getByLabelText("Source of funds"), { target: { value: "  " } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await sentBody(requests)).toEqual({
      holderKind: "Individual",
      parties: [
        {
          id: partyId,
          role: "Customer",
          person: {
            firstName: "Jordan",
            middleNames: null,
            familyName: "Lee",
            dateOfBirth: "1984-03-17",
            address: { lines: ["12 Kelburn Parade", "Kelburn", "Wellington 6012"], country: "NZ" },
          },
        },
      ],
      relationship: {
        purpose: "Savings for retirement in a managed portfolio.",
        sourceOfFunds: null,
        expectedDeposits: { amount: 60000, currency: "NZD" },
        expectedActivity: "Monthly deposits and a rebalance each quarter.",
        sourceOfWealth: null,
      },
      enhanced: null,
      rowVersion: "AAAAAAAAB9E=",
    });
    await waitFor(() => expect(router.state.location.pathname).toBe(tabPath));
  });

  it("starts empty for a Customer with no record, and sends no party id, a null address and a null row version", async () => {
    const { requests } = renderForm(world({ record: noRecord, evidence: noEvidence }));

    expect(await screen.findByLabelText("First name")).toHaveValue("");
    expect(screen.getByText("You can save a part and add the rest later.")).toBeInTheDocument();
    expect(screen.getByText("As the identity document shows it. A person with one name has it in Family name.")).toBeInTheDocument();
    expect(
      screen.queryByText("Changing the name or the date of birth means it has to be verified again."),
    ).not.toBeInTheDocument();
    fireEvent.change(screen.getByLabelText("Family name"), { target: { value: "Lee" } });
    fireEvent.change(screen.getByLabelText("Expected deposits in a year"), { target: { value: "" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    const body = await sentBody(requests);
    expect(body.parties).toEqual([
      {
        role: "Customer",
        person: { firstName: null, middleNames: null, familyName: "Lee", dateOfBirth: null, address: null },
      },
    ]);
    expect(body.relationship).toEqual({
      purpose: null,
      sourceOfFunds: null,
      expectedDeposits: null,
      expectedActivity: null,
      sourceOfWealth: null,
    });
    expect(body.enhanced).toBeNull();
    expect(body.rowVersion).toBeNull();
  });

  it("says that a change of a verified name or date of birth has to be verified again", async () => {
    renderForm();

    expect(
      await screen.findByText("Changing the name or the date of birth means it has to be verified again."),
    ).toBeInTheDocument();
  });

  it("lists the countries by name and sends the code; lists the enabled currencies (DD14)", async () => {
    const { requests } = renderForm(world({ record: noRecord, evidence: noEvidence }));

    await screen.findByLabelText("First name");
    await openSelect("Country");
    // "None" first, so that a country chosen can be cleared: an address with no line and no country is null.
    expect(screen.getAllByRole("option").map((option) => option.textContent)).toEqual(["None", "Australia", "New Zealand"]);
    fireEvent.keyDown(document.activeElement ?? document.body, { key: "Escape" });
    await chooseOption("Country", "Australia");
    fireEvent.change(screen.getByLabelText("Address line 1"), { target: { value: "1 George Street" } });
    await openSelect("Currency");
    expect(screen.getAllByRole("option").map((option) => option.textContent)).toEqual(["JPY", "NZD", "USD"]);
    fireEvent.keyDown(document.activeElement ?? document.body, { key: "Escape" });
    await chooseOption("Currency", "USD");
    fireEvent.change(screen.getByLabelText("Expected deposits in a year"), { target: { value: "1500.5" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    const body = await sentBody(requests);
    expect(body.parties[0].person.address).toEqual({ lines: ["1 George Street"], country: "AU" });
    expect(body.relationship.expectedDeposits).toEqual({ amount: 1500.5, currency: "USD" });
  });

  it("shows each 400 at its field and errors.Status over the form with a link to the tab", async () => {
    renderForm(world(), () =>
      problem(400, {
        title: "Bad Request",
        errors: { FamilyName: ["The family name is at most 100 characters."], Status: ["The record is submitted."] },
      }),
    );

    await screen.findByLabelText("First name");
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText("The family name is at most 100 characters.")).toBeInTheDocument();
    expect(screen.getByText("The record is submitted.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Back to Due diligence" })).toHaveAttribute("href", tabPath);
  });

  it("shows the conflict notice on a 409 and keeps what was typed", async () => {
    renderForm(world(), () => problem(409, { title: "Conflict", code: "stale_row_version" }));

    await screen.findByLabelText("First name");
    fireEvent.change(screen.getByLabelText("First name"), { target: { value: "Jordy" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText("This row changed. Reload and try again.")).toBeInTheDocument();
    expect(screen.getByLabelText("First name")).toHaveValue("Jordy");
  });

  it("returns to the tab on Cancel and sends nothing", async () => {
    const { requests, router } = renderForm();

    await screen.findByLabelText("First name");
    fireEvent.click(screen.getByRole("link", { name: "Cancel" }));

    await waitFor(() => expect(router.state.location.pathname).toBe(tabPath));
    expect(requestsTo(requests, "PUT", dd)).toHaveLength(0);
  });

  it("sends every related party of an individual as it was read, after the Customer entry (adviser-portal-due-diligence-entities EN2, EN20)", async () => {
    const attorney = { ...robin, positions: [], beneficialOwner: null, authority: "Enduring power of attorney of 3 March 2028." };
    const { requests } = renderForm(world({ record: record({ parties: [record().parties[0], attorney] }) }));

    fireEvent.change(await screen.findByLabelText("First name"), { target: { value: "Jordy" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    const body = await sentBody(requests);
    expect(body.parties.map((party: { id: string }) => party.id)).toEqual([partyId, robinId]);
    expect(body.parties[0].person.firstName).toBe("Jordy");
    expect(body.parties[1]).toEqual({
      id: robinId,
      role: "Related",
      person: { firstName: "Robin", middleNames: null, familyName: "Harper", dateOfBirth: "1971-09-04", address: { lines: karori.lines, country: "NZ" } },
      positions: [],
      beneficialOwner: null,
      actsOnBehalf: true,
      authority: "Enduring power of attorney of 3 March 2028.",
      holdsLogin: true,
      note: null,
    });
  });

  it.each([
    ["submitted", submitted(), "The record is submitted. Return it to preparation to change it."],
    ["approved", approved(), "The record is approved. Start a change on the Due diligence tab."],
    ["declined", declined(), "The record is declined. Start a change on the Due diligence tab."],
  ])("shows the sentence of a record that is %s and no form", async (_state, current, sentence) => {
    renderForm(world({ record: current }));

    expect(await screen.findByText(sentence)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Back to Due diligence" })).toHaveAttribute("href", tabPath);
    expect(screen.queryByLabelText("First name")).not.toBeInTheDocument();
  });
});

describe("the level and the source of wealth on the form of the record (adviser-portal-due-diligence-enhanced ED1 to ED5)", () => {
  beforeEach(() => {
    stubBrowser(formPath);
  });

  const circumstanceWords = [
    "A non-resident from a country with insufficient anti-money laundering measures",
    "A politically exposed person",
    "A complex or unusually large transaction, or an unusual pattern of transactions",
    "The level of risk, as your firm assessed it",
  ];

  function wealthText() {
    return screen.getByRole("textbox", { name: "Source of wealth" });
  }

  it("has the source of wealth after the source of funds, with the sentence under the two (ED1)", async () => {
    renderForm();

    expect(await screen.findByRole("textbox", { name: "Source of wealth" })).toHaveValue("");
    const boxes = screen.getAllByRole("textbox").map((box) => box.getAttribute("id"));
    expect(boxes.indexOf("dd-source-of-wealth")).toBe(boxes.indexOf("dd-source-of-funds") + 1);
    expect(
      screen.getByText(
        "Source of funds: where the money the customer will pay in comes from. Source of wealth: where the whole of the customer's wealth comes from, and how it was acquired.",
      ),
    ).toBeInTheDocument();
  });

  it("opens at the standard level with none of the enhanced fields (ED1)", async () => {
    renderForm();

    const section = (await screen.findByRole("heading", { name: "Level of due diligence" })).closest("section") as HTMLElement;
    expect(within(section).getByRole("radio", { name: "Standard due diligence" })).toBeChecked();
    expect(within(section).getByRole("radio", { name: "Enhanced due diligence" })).not.toBeChecked();
    for (const word of circumstanceWords) {
      expect(screen.queryByRole("checkbox", { name: word })).not.toBeInTheDocument();
    }
    expect(screen.queryByLabelText("Why the enhanced level applies (required)")).not.toBeInTheDocument();
    expect(screen.queryByRole("checkbox", { name: "Source of funds" })).not.toBeInTheDocument();
  });

  it("opens at the enhanced level with the four circumstances, the reason and what the firm examines, as read (ED1)", async () => {
    renderForm(world({ record: enhancedRecord(), evidence: evidence([passport(), saleAgreement()], [verification()]) }));

    expect(await screen.findByRole("radio", { name: "Enhanced due diligence" })).toBeChecked();
    expect(wealthText()).toHaveValue(sourceOfWealth);
    expect(screen.getByRole("group", { name: "Circumstances (required)" })).toBeInTheDocument();
    expect(circumstanceWords.map((word) => (screen.getByRole("checkbox", { name: word }) as HTMLInputElement).checked)).toEqual([
      false,
      false,
      false,
      true,
    ]);
    expect(screen.getByLabelText("Why the enhanced level applies (required)")).toHaveValue(enhancedPart.reason);
    expect(screen.getByLabelText("Why the enhanced level applies (required)")).toHaveAttribute("maxLength", "1000");
    expect(screen.getByRole("group", { name: "What your firm examines (required)" })).toBeInTheDocument();
    expect(screen.getByRole("checkbox", { name: "Source of wealth" })).toBeChecked();
    expect(screen.getByRole("checkbox", { name: "Source of funds" })).toBeChecked();
    expect(screen.getByText("Everyone who reads this record reads the reason. Do not write a suspicion here.")).toBeInTheDocument();
    expect(
      screen.getByText(
        "Each one you tick has to be stated above and verified before the record can be submitted. The address has to be verified too.",
      ),
    ).toBeInTheDocument();
  });

  it("sends enhanced null and the source of wealth at the standard level (ED2)", async () => {
    const { requests } = renderForm();

    await screen.findByRole("textbox", { name: "Source of wealth" });
    fireEvent.change(wealthText(), { target: { value: "  Savings from a salary.  " } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    const body = await sentBody(requests);
    expect(body.enhanced).toBeNull();
    expect(body.relationship.sourceOfWealth).toBe("Savings from a salary.");
  });

  it("sends a record read with an enhanced part and saved with nothing changed with the same part and source (ED2)", async () => {
    const { requests } = renderForm(world({ record: enhancedRecord() }));

    await screen.findByRole("radio", { name: "Enhanced due diligence" });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    const body = await sentBody(requests);
    expect(body.enhanced).toEqual(enhancedPart);
    expect(body.relationship.sourceOfWealth).toBe(sourceOfWealth);
  });

  it("sends the enhanced part chosen, the circumstances and the sources in the order of the form (ED2)", async () => {
    const { requests } = renderForm();

    fireEvent.click(await screen.findByRole("radio", { name: "Enhanced due diligence" }));
    fireEvent.click(screen.getByRole("checkbox", { name: circumstanceWords[1] }));
    fireEvent.click(screen.getByRole("checkbox", { name: circumstanceWords[0] }));
    fireEvent.change(screen.getByLabelText("Why the enhanced level applies (required)"), { target: { value: " Lives abroad. " } });
    fireEvent.click(screen.getByRole("checkbox", { name: "Source of funds" }));
    fireEvent.click(screen.getByRole("checkbox", { name: "Source of wealth" }));
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect((await sentBody(requests)).enhanced).toEqual({
      circumstances: ["HighRiskCountry", "PoliticallyExposedPerson"],
      reason: "Lives abroad.",
      examines: ["SourceOfWealth", "SourceOfFunds"],
    });
  });

  it("removes the enhanced part when the standard level is chosen, keeps the source of wealth, and keeps what was typed (ED2, ED3)", async () => {
    const { requests } = renderForm(world({ record: enhancedRecord() }));

    fireEvent.click(await screen.findByRole("radio", { name: "Standard due diligence" }));
    const sentence = "The enhanced part is removed when you save. The source of wealth, the documents and the verifications stay.";
    expect(screen.getByText(sentence)).toBeInTheDocument();
    expect(screen.queryByLabelText("Why the enhanced level applies (required)")).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("radio", { name: "Enhanced due diligence" }));
    expect(screen.queryByText(sentence)).not.toBeInTheDocument();
    expect(screen.getByLabelText("Why the enhanced level applies (required)")).toHaveValue(enhancedPart.reason);
    fireEvent.click(screen.getByRole("radio", { name: "Standard due diligence" }));
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    const body = await sentBody(requests);
    expect(body.enhanced).toBeNull();
    expect(body.relationship.sourceOfWealth).toBe(sourceOfWealth);
  });

  it("does not say that the enhanced part is removed for a record read at the standard level (ED3)", async () => {
    renderForm();

    fireEvent.click(await screen.findByRole("radio", { name: "Enhanced due diligence" }));
    fireEvent.click(screen.getByRole("radio", { name: "Standard due diligence" }));
    expect(screen.queryByText(/The enhanced part is removed when you save/)).not.toBeInTheDocument();
  });

  it("lists the indicators over the level as facts, and an indicator it does not know by its name (ED3)", async () => {
    renderForm(world({ record: record({ indicators: ["AddressOverseas", "TaxResidencyOverseas", "HighRiskRating", "SomeLaterIndicator"] }) }));

    const section = (await screen.findByRole("heading", { name: "Level of due diligence" })).closest("section") as HTMLElement;
    expect(within(section).getByText("The platform holds:")).toBeInTheDocument();
    expect(within(section).getAllByRole("listitem").map((item) => item.textContent)).toEqual([
      "The address is outside New Zealand",
      "The tax profile says tax residency overseas",
      "The approved record has a risk rating of the band High",
      "SomeLaterIndicator",
    ]);
    expect(within(section).getByText("These are facts, not a decision. Your firm decides which level applies.")).toBeInTheDocument();
  });

  it("shows nothing over the level with no indicator (ED3)", async () => {
    renderForm();

    await screen.findByRole("heading", { name: "Level of due diligence" });
    expect(screen.queryByText("The platform holds:")).not.toBeInTheDocument();
    expect(screen.queryByText(/These are facts, not a decision/)).not.toBeInTheDocument();
  });

  it("says that a change of a source that a verification in force verified has to be verified again", async () => {
    const sentence = "Changing the text of a source means it has to be verified again.";
    const { unmount } = renderForm(world({ record: enhancedRecord(), evidence: evidence([passport(), saleAgreement()], [verification(), sourceVerification()]) }));
    expect(await screen.findByText(sentence)).toBeInTheDocument();
    unmount();

    renderForm(
      world({
        record: enhancedRecord(),
        evidence: evidence([passport(), saleAgreement()], [verification(), sourceVerification({ withdrawn: { by: alexRef, at: "2026-12-17T00:00:00Z", reason: "Wrong." } })]),
      }),
    );
    await screen.findByRole("radio", { name: "Enhanced due diligence" });
    expect(screen.queryByText(sentence)).not.toBeInTheDocument();
  });

  it("shows each 400 of the enhanced part at its field (ED4)", async () => {
    renderForm(world(), () =>
      problem(400, {
        title: "Bad Request",
        errors: {
          Circumstances: ["Circumstances must name one or more of HighRiskCountry, PoliticallyExposedPerson, UnusualTransactions and AssessedRisk, without a repeat."],
          Reason: ["Reason must be 1 to 1000 characters."],
          Examines: ["Examines must name SourceOfWealth, SourceOfFunds or both."],
          SourceOfWealth: ["Source of wealth must be 1 to 1000 characters."],
        },
      }),
    );

    fireEvent.click(await screen.findByRole("radio", { name: "Enhanced due diligence" }));
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(
      await within(screen.getByRole("group", { name: "Circumstances (required)" })).findByText(/^Circumstances must name/),
    ).toBeInTheDocument();
    expect(within(screen.getByRole("group", { name: "What your firm examines (required)" })).getByText(/^Examines must name/)).toBeInTheDocument();
    expect(screen.getByText("Reason must be 1 to 1000 characters.")).toBeInTheDocument();
    expect(screen.getByText("Source of wealth must be 1 to 1000 characters.")).toBeInTheDocument();
  });

});

describe("the kind of holder and the entity on the form of the record (adviser-portal-due-diligence-entities EN1 to EN4)", () => {
  beforeEach(() => {
    stubBrowser(formPath);
  });

  const trustForm = () => world({ record: trustRecord(), evidence: trustEvidence() });
  const fourCircumstances = [
    "A non-resident from a country with insufficient anti-money laundering measures",
    "A politically exposed person",
    "A complex or unusually large transaction, or an unusual pattern of transactions",
    "The level of risk, as your firm assessed it",
  ];
  const vehicle = "A trust or another vehicle for holding personal assets";
  const nominee = "A company with a nominee shareholder, shares in bearer form, or a nominee director";
  const statement = "Why your firm is satisfied without verifying the address and the source";

  it("offers the kind of holder while the record has no decision, and the kind as text with its sentence after (EN1)", async () => {
    const { unmount } = renderForm();
    await openSelect("Kind of holder");
    expect(screen.getAllByRole("option").map((option) => option.textContent)).toEqual(["Individual", "Company", "Trust"]);
    fireEvent.keyDown(document.activeElement ?? document.body, { key: "Escape" });
    unmount();

    renderForm(world({ record: approvedWithChange("InPreparation") }));
    expect(await screen.findByText("The kind cannot change once the record has a decision. A different holder is a different customer.")).toBeInTheDocument();
    expect(screen.queryByLabelText("Kind of holder")).not.toBeInTheDocument();
    expect(screen.getByText("Individual")).toBeInTheDocument();
  });

  it("shows the fields of an entity in the place of the name and the date of birth, and those of a trust for a trust (EN1)", async () => {
    renderForm();

    await chooseOption("Kind of holder", "Company");
    expect(screen.queryByLabelText("First name")).not.toBeInTheDocument();
    expect(screen.queryByLabelText("Date of birth")).not.toBeInTheDocument();
    expect(screen.getByLabelText("Legal name")).toHaveAttribute("maxLength", "200");
    expect(screen.getByLabelText("Legal form")).toHaveAttribute("maxLength", "200");
    expect(screen.getByLabelText("Formed under the law of")).toBeInTheDocument();
    expect(screen.getByLabelText("Registration number")).toHaveAttribute("maxLength", "50");
    expect(screen.getByLabelText("Formed on")).toHaveAttribute("type", "date");
    expect(screen.getByLabelText("Address line 1")).toBeInTheDocument();
    expect(screen.getByLabelText("Ownership and control structure")).toHaveAttribute("maxLength", "2000");
    expect(screen.getByText("What it is in law: New Zealand limited company, discretionary family trust.")).toBeInTheDocument();
    expect(screen.getByText("A company number or a New Zealand Business Number.")).toBeInTheDocument();
    expect(screen.getByText("The day it was incorporated, or the day its deed was signed.")).toBeInTheDocument();
    expect(screen.getByText("Who owns it, who controls it, and the powers that bind it.")).toBeInTheDocument();
    expect(screen.queryByLabelText("Classes of beneficiaries")).not.toBeInTheDocument();

    await chooseOption("Kind of holder", "Trust");
    expect(screen.getByLabelText("Classes of beneficiaries")).toHaveAttribute("maxLength", "2000");
    expect(screen.getByLabelText("Charitable objects")).toHaveAttribute("maxLength", "2000");
    expect(screen.getByText("A description of each class or type of beneficiary.")).toBeInTheDocument();
    expect(
      screen.getByText("A beneficiary your firm names is added as a related party with the position Beneficiary. The record takes named beneficiaries, classes, or both."),
    ).toBeInTheDocument();
  });

  it("sends a company with the id of the Customer party and its entity, and nothing of a person (EN1, EN2)", async () => {
    const { requests } = renderForm();

    await chooseOption("Kind of holder", "Company");
    fireEvent.change(screen.getByLabelText("Legal name"), { target: { value: " Lee Joinery Limited " } });
    fireEvent.change(screen.getByLabelText("Registration number"), { target: { value: "1234567" } });
    fireEvent.change(screen.getByLabelText("Formed on"), { target: { value: "2010-04-01" } });
    await chooseOption("Formed under the law of", "New Zealand");
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    const body = await sentBody(requests);
    expect(body.holderKind).toBe("Company");
    expect(body.parties).toEqual([
      {
        id: partyId,
        role: "Customer",
        entity: {
          legalName: "Lee Joinery Limited",
          legalForm: null,
          country: "NZ",
          registrationNumber: "1234567",
          formedOn: "2010-04-01",
          address: { lines: ["12 Kelburn Parade", "Kelburn", "Wellington 6012"], country: "NZ" },
          structure: null,
        },
      },
    ]);
  });

  it("sends a trust with four parties saved with nothing changed as it was read (EN2)", async () => {
    const { requests } = renderForm(trustForm());

    expect(await screen.findByLabelText("Legal name")).toHaveValue("Harper Family Trust");
    expect(screen.getByLabelText("Ownership and control structure")).toHaveValue(trustStructure);
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await sentBody(requests)).toEqual(bodyFromRead(trustRecord()));
  });

  it("says that a change of the kind leaves the positions of the related parties (EN1)", async () => {
    renderForm(trustForm());

    const sentence = "The related parties keep their positions. Change them before you save, or the save is refused.";
    await screen.findByLabelText("Legal name");
    expect(screen.queryByText(sentence)).not.toBeInTheDocument();
    await chooseOption("Kind of holder", "Company");
    expect(screen.getByText(sentence)).toBeInTheDocument();
  });

  it("shows errors.HolderKind under the select and each field of an entity at its field (EN1)", async () => {
    renderForm(trustForm(), () =>
      problem(400, {
        title: "Bad Request",
        errors: {
          HolderKind: ["HolderKind cannot change once the record has a decision."],
          LegalName: ["LegalName must be 1 to 200 characters."],
          Structure: ["Structure must be 1 to 2000 characters."],
          BeneficiaryClasses: ["BeneficiaryClasses must be 1 to 2000 characters."],
          RiskMitigated: ["RiskMitigated is taken for a trust whose only circumstance is PersonalAssetVehicle."],
        },
      }),
    );

    await screen.findByLabelText("Legal name");
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText("HolderKind cannot change once the record has a decision.")).toBeInTheDocument();
    expect(screen.getByText("LegalName must be 1 to 200 characters.")).toBeInTheDocument();
    expect(screen.getByText("Structure must be 1 to 2000 characters.")).toBeInTheDocument();
    expect(screen.getByText("BeneficiaryClasses must be 1 to 2000 characters.")).toBeInTheDocument();
    expect(screen.getByText("RiskMitigated is taken for a trust whose only circumstance is PersonalAssetVehicle.")).toBeInTheDocument();
  });

  it("says that a change of a covered name or structure has to be verified again", async () => {
    renderForm(world({ record: trustRecord(), evidence: trustEvidence({ unverified: [], verifications: [entityVerification()] }) }));

    expect(
      await screen.findByText(
        "Changing the legal name, the registration number, the legal form, the country, the day it was formed or the structure means it has to be verified again.",
      ),
    ).toBeInTheDocument();
  });

  it("offers four circumstances for an individual, five for a trust and six for a company (EN3)", async () => {
    renderForm();

    fireEvent.click(await screen.findByRole("radio", { name: "Enhanced due diligence" }));
    const offered = () =>
      within(screen.getByRole("group", { name: "Circumstances (required)" }))
        .getAllByRole("checkbox")
        .map((box) => box.getAttribute("aria-label") ?? box.parentElement?.textContent);
    expect(offered()).toEqual(fourCircumstances);
    await chooseOption("Kind of holder", "Trust");
    expect(offered()).toEqual([...fourCircumstances, vehicle]);
    await chooseOption("Kind of holder", "Company");
    expect(offered()).toEqual([...fourCircumstances, vehicle, nominee]);
  });

  it("says what a trust asks for and ticks nothing by itself (EN3)", async () => {
    renderForm();

    await chooseOption("Kind of holder", "Trust");
    expect(
      screen.getByText(
        "A trust is prepared at the enhanced level, with the circumstance of a trust or another vehicle for holding personal assets. Until then the record cannot be submitted.",
      ),
    ).toBeInTheDocument();
    expect(screen.getByRole("radio", { name: "Standard due diligence" })).toBeChecked();
  });

  it("says what a company with a nominee asks for (EN3)", async () => {
    const withNominee = companyRecord();
    withNominee.parties = [withNominee.parties[0], { ...withNominee.parties[1], positions: ["Director", "NomineeShareholder"] }];
    const { unmount } = renderForm(world({ record: withNominee, evidence: noEvidence }));
    const sentence =
      "A company with a nominee is prepared at the enhanced level, with the circumstance of a company with a nominee shareholder, shares in bearer form, or a nominee director. Until then the record cannot be submitted.";
    expect(await screen.findByText(sentence)).toBeInTheDocument();
    unmount();

    renderForm(world({ record: companyRecord(), evidence: noEvidence }));
    await screen.findByLabelText("Legal name");
    expect(screen.queryByText(sentence)).not.toBeInTheDocument();
  });

  it("shows the statement of a trust only with the one circumstance of a vehicle, and sends it (EN4)", async () => {
    const { requests } = renderForm(trustForm());

    const box = await screen.findByLabelText(statement);
    expect(box).toHaveValue(trustEnhanced.riskMitigated);
    expect(box).toHaveAttribute("maxLength", "1000");
    expect(
      screen.getByText(
        "Leave this empty when your firm verifies the address and the source. With a text here, the record asks for no such verification. The sources are still stated.",
      ),
    ).toBeInTheDocument();
    fireEvent.change(box, { target: { value: " Seen the deed. " } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect((await sentBody(requests)).enhanced.riskMitigated).toBe("Seen the deed.");
  });

  it("does not show or send the statement with a second circumstance, and sends null when it is empty (EN4)", async () => {
    const { requests, unmount } = renderForm(trustForm());

    fireEvent.click(await screen.findByRole("checkbox", { name: fourCircumstances[3] }));
    expect(screen.queryByLabelText(statement)).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Save" }));
    const body = await sentBody(requests);
    expect(body.enhanced.circumstances).toEqual(["AssessedRisk", "PersonalAssetVehicle"]);
    expect(body.enhanced.riskMitigated).toBeNull();
    unmount();

    const again = renderForm(trustForm());
    fireEvent.change(await screen.findByLabelText(statement), { target: { value: "  " } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));
    expect((await sentBody(again.requests)).enhanced.riskMitigated).toBeNull();
  });

  it("sends no statement for an individual (EN20)", async () => {
    const { requests } = renderForm(world({ record: enhancedRecord() }));

    await screen.findByRole("radio", { name: "Enhanced due diligence" });
    expect(screen.queryByLabelText(statement)).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Save" }));
    expect((await sentBody(requests)).enhanced).toEqual(enhancedPart);
  });

  it("keeps the ids of every party of a trust after a change of the Customer entry (EN2)", async () => {
    const { requests } = renderForm(trustForm());

    fireEvent.change(await screen.findByLabelText("Legal form"), { target: { value: "Family trust" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    const body = await sentBody(requests);
    expect(body.parties.map((party: { id: string }) => party.id)).toEqual(trustRecord().parties.map((party) => party.id));
    expect(body.parties[0].id).toBe(trustPartyId);
    expect(body.parties[0].entity.legalForm).toBe("Family trust");
    expect(body.parties[2].id).toBe(jamieId);
  });
});
