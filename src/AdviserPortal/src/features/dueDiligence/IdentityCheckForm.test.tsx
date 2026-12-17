import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  admin,
  adviserMe,
  checksEvidence,
  customerId,
  formerPartyId,
  identityCheck,
  identityCheckProvider,
  licence,
  passport,
  partyId,
  passportId,
  record,
  renderDueDiligence,
  robinId,
  saleAgreement,
  trustEvidence,
  trustPartyId,
  trustRecord,
  world,
  type World,
} from "@/test/dueDiligence";
import { json, problem, requestsTo, stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

const tabPath = `/customers/${customerId}/due-diligence`;
const formPath = `${tabPath}/identity-checks/new`;
const dd = `/users/customers/${customerId}/due-diligence`;

const jordanWorld = (overrides: Partial<World> = {}) =>
  world({ evidence: checksEvidence([], { documents: [passport(), licence({ number: null }), saleAgreement()] }), ...overrides });

function renderForm(path = formPath, w: World = jordanWorld(), handler: (request: Request) => Response | undefined = () => undefined) {
  stubBrowser(path);
  return renderDueDiligence(adviserMe(), path, w, handler);
}

function fill(day = "2026-12-16", how = "Signed application form, section 4.") {
  fireEvent.change(screen.getByLabelText("Consent given on"), { target: { value: day } });
  fireEvent.change(screen.getByLabelText("How the person agreed"), { target: { value: how } });
}

describe("the form of a check (adviser-portal-due-diligence-identity-checks IC6)", () => {
  beforeEach(() => undefined);

  it("lists No document and the identity documents of the party that hold a number, with the masked number", async () => {
    renderForm();
    const documents = (await screen.findByRole("group", { name: "Document" })) as HTMLElement;
    expect(within(documents).getAllByRole("radio").map((radio) => radio.closest("div")?.textContent)).toEqual([
      "No document",
      "Passport, New Zealand, *****4567",
    ]);
    expect(within(documents).getByLabelText("No document")).toBeChecked();
  });

  it("says what is sent, to which connection and in which country, with the values of the record read", async () => {
    renderForm();
    expect(
      await screen.findByText(
        "To simulator, which holds what it is sent in New Zealand: the name Jordan Mere Lee and the date of birth 1984-03-17. No address, no copy of a document and nothing else is sent.",
      ),
    ).toBeInTheDocument();

    fireEvent.click(screen.getByLabelText("Passport, New Zealand, *****4567"));
    expect(
      screen.getByText(
        "To simulator, which holds what it is sent in New Zealand: the name Jordan Mere Lee and the date of birth 1984-03-17, and the type, the country, the number and the expiry date of the Passport. No address, no copy of a document and nothing else is sent.",
      ),
    ).toBeInTheDocument();
  });

  it("opens with no date of consent, states the consent and sends the body with the row version", async () => {
    const { requests, router } = renderForm(formPath, jordanWorld(), (request) =>
      request.method === "POST" ? json({ id: "c41a0000-0000-0000-0000-0000000000aa" }, 201) : undefined,
    );
    expect(await screen.findByLabelText("Consent given on")).toHaveValue("");
    fireEvent.click(screen.getByLabelText("Passport, New Zealand, *****4567"));
    fill();

    expect(
      screen.getByText("You are stating that Jordan Mere Lee agreed on 2026-12-16 that their details are compared with electronic sources."),
    ).toBeInTheDocument();
    expect(screen.getByText("The platform records your statement. It holds no form and asks the customer nothing.")).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Ask for the check" }));

    await waitFor(() => expect(requestsTo(requests, "POST", `${dd}/parties/${partyId}/identity-checks`)).toHaveLength(1));
    expect(await requestsTo(requests, "POST", `${dd}/parties/${partyId}/identity-checks`)[0].json()).toEqual({
      document: passportId,
      consent: { givenOn: "2026-12-16", how: "Signed application form, section 4." },
      rowVersion: record().rowVersion,
    });
    await waitFor(() => expect(router.state.location.pathname).toBe(tabPath));
    expect(await screen.findByText("The answer comes within a few minutes. Open this page again to see it.")).toBeInTheDocument();
  });

  it("sends document null for No document, and returns to the page of a related party", async () => {
    const evidence = trustEvidence();
    evidence.identityCheckProvider = identityCheckProvider;
    const { requests, router } = renderForm(`${formPath}?party=${robinId}`, world({ record: trustRecord(), evidence }), (request) =>
      request.method === "POST" ? json({ id: "c41a0000-0000-0000-0000-0000000000ab" }, 201) : undefined,
    );
    expect(await screen.findByText(/the name Robin Harper and the date of birth 1971-09-04\./)).toBeInTheDocument();
    fill();
    fireEvent.click(screen.getByRole("button", { name: "Ask for the check" }));

    await waitFor(() => expect(requestsTo(requests, "POST", `${dd}/parties/${robinId}/identity-checks`)).toHaveLength(1));
    expect((await requestsTo(requests, "POST", `${dd}/parties/${robinId}/identity-checks`)[0].json()).document).toBeNull();
    await waitFor(() => expect(router.state.location.pathname).toBe(`${tabPath}/parties/${robinId}`));
  });

  it("is opened for a TenantAdmin too", async () => {
    stubBrowser(formPath);
    renderDueDiligence(admin(), formPath, jordanWorld());
    expect(await screen.findByRole("button", { name: "Ask for the check" })).toBeInTheDocument();
  });
});

describe("the refusals and the cases with no form (adviser-portal-due-diligence-identity-checks IC7)", () => {
  it("shows a 400 at its field and errors.Party and errors.IdentityCheck over the form", async () => {
    renderForm(formPath, jordanWorld(), (request) =>
      request.method === "POST"
        ? problem(400, {
            title: "Bad Request",
            errors: {
              Document: ["Choose an identity document of the party with a number."],
              Consent: ["Give the day and how the person agreed."],
              IdentityCheck: ["A check of the same details waits."],
            },
          })
        : undefined,
    );
    await screen.findByLabelText("Consent given on");
    fill();
    fireEvent.click(screen.getByRole("button", { name: "Ask for the check" }));

    expect(await screen.findByText("Choose an identity document of the party with a number.")).toBeInTheDocument();
    expect(screen.getByText("Give the day and how the person agreed.")).toBeInTheDocument();
    expect(screen.getByText("A check of the same details waits.")).toBeInTheDocument();
  });

  it("reads the record again on a 409, keeps what was typed and sends nothing by itself", async () => {
    const { requests } = renderForm(formPath, jordanWorld(), (request) =>
      request.method === "POST" ? problem(409, { title: "Conflict", code: "stale_row_version" }) : undefined,
    );
    await screen.findByLabelText("Consent given on");
    fill();
    fireEvent.click(screen.getByRole("button", { name: "Ask for the check" }));

    expect(await screen.findByText("The record changed. Check the particulars below, then save again.")).toBeInTheDocument();
    await waitFor(() => expect(requestsTo(requests, "GET", dd).length).toBeGreaterThan(1));
    expect(screen.getByLabelText("Consent given on")).toHaveValue("2026-12-16");
    expect(screen.getByLabelText("How the person agreed")).toHaveValue("Signed application form, section 4.");
    expect(requestsTo(requests, "POST", `${dd}/parties/${partyId}/identity-checks`)).toHaveLength(1);
  });

  it("shows the sentence and no form for a firm with no provider", async () => {
    renderForm(formPath, jordanWorld({ evidence: checksEvidence([], {}, null) }));
    expect(
      await screen.findByText(
        "Your firm has no identity check provider. Record a check you made elsewhere as a verification by electronic check, with its source.",
      ),
    ).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Ask for the check" })).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Back to Due diligence" })).toHaveAttribute("href", tabPath);
  });

  it("shows the sentence and no form for an entity", async () => {
    const evidence = trustEvidence();
    evidence.identityCheckProvider = identityCheckProvider;
    renderForm(`${formPath}?party=${trustPartyId}`, world({ record: trustRecord(), evidence }));
    expect(await screen.findByText("An identity check is of a person. An entity has none.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Ask for the check" })).not.toBeInTheDocument();
  });

  it("shows the sentence and no form for a former party", async () => {
    const evidence = trustEvidence({}, [
      { id: formerPartyId, kind: "Person", role: "Related", former: true, name: "Sam Harper", unverified: [], documents: [], verifications: [], identityChecks: [identityCheck()] },
    ]);
    evidence.identityCheckProvider = identityCheckProvider;
    renderForm(`${formPath}?party=${formerPartyId}`, world({ record: trustRecord(), evidence }));
    expect(await screen.findByText("This party is not in the current submission.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Ask for the check" })).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Back to the party" })).toHaveAttribute("href", `${tabPath}/parties/${formerPartyId}`);
  });
});
