import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  admin,
  adviserMe,
  checksEvidence,
  completedFirstPayment,
  customerId,
  electronicVerification,
  electronicVerificationId,
  identityCheck,
  partyId,
  receiptTransactionId,
  renderDueDiligence,
  robinId,
  submissionItem,
  submitted,
  trustEvidence,
  trustRecord,
  verification,
  world,
  type World,
} from "@/test/dueDiligence";
import { json, problem, requestsTo, stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

const tabPath = `/customers/${customerId}/due-diligence`;
const formPath = `${tabPath}/verifications/new`;
const dd = `/users/customers/${customerId}/due-diligence`;
const postPath = `${dd}/parties/${partyId}/verifications`;

function renderAt(path: string, w: World, handler: (request: Request) => Response | undefined = () => undefined) {
  stubBrowser(path);
  return renderDueDiligence(adviserMe(), path, w, handler);
}

const linkWorld = (verifications = [electronicVerification()]) => world({ evidence: checksEvidence([identityCheck()], { verifications }) });

function linkSection() {
  return screen.getByRole("group", { name: "What binds the person to the identity" });
}

async function postedBody(requests: Request[]) {
  await waitFor(() => expect(requestsTo(requests, "POST", postPath)).toHaveLength(1));
  return JSON.parse(await requestsTo(requests, "POST", postPath)[0].clone().text());
}

describe("the link on the form of a verification (adviser-portal-due-diligence-identity-checks IC10)", () => {
  it("is shown for an electronic check only, with Not stated and the four mechanisms and their sentences", async () => {
    renderAt(formPath, world());

    fireEvent.click(await screen.findByLabelText("In person"));
    expect(screen.queryByRole("group", { name: "What binds the person to the identity" })).not.toBeInTheDocument();
    fireEvent.click(screen.getByLabelText("Electronic check"));

    const link = linkSection();
    expect(within(link).getAllByRole("radio").map((radio) => (radio as HTMLInputElement).labels?.[0]?.textContent)).toEqual([
      "Not stated",
      "A comparison of the face with the document",
      "A first payment from a bank account in the person's name",
      "A visit in person with the original document",
      "Something else",
    ]);
    expect(within(link).getByLabelText("Not stated")).toBeChecked();
    expect(
      within(link).getByText(
        "The person's face was compared with the photograph of their document, with a test that a live person was present, by a provider or a tool outside this platform.",
      ),
    ).toBeInTheDocument();
    expect(within(link).getByText("The person visits your firm and shows the original document.")).toBeInTheDocument();
    expect(screen.getByText("A link is your firm's statement. The platform compares no face and matches no payer.")).toBeInTheDocument();
  });

  it("sends link null for Not stated", async () => {
    const { requests } = renderAt(formPath, world(), (request) => (request.method === "POST" ? json({ id: "x" }, 201) : undefined));
    fireEvent.click(await screen.findByLabelText("Name"));
    fireEvent.click(screen.getByLabelText("Electronic check"));
    fireEvent.change(screen.getByLabelText("Source (required)"), { target: { value: "Example Identity Service" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect((await postedBody(requests)).link).toBeNull();
  });

  it("sends the mechanism, the note and the day, with completedOn null when the day is empty", async () => {
    const { requests } = renderAt(formPath, world(), (request) => (request.method === "POST" ? json({ id: "x" }, 201) : undefined));
    fireEvent.click(await screen.findByLabelText("Name"));
    fireEvent.click(screen.getByLabelText("Electronic check"));
    fireEvent.change(screen.getByLabelText("Source (required)"), { target: { value: "Example Identity Service" } });
    fireEvent.click(within(linkSection()).getByLabelText("A visit in person with the original document"));

    expect(screen.getByLabelText("Done on")).toHaveValue("");
    expect(
      screen.getByText(
        "Leave it empty when it has not happened yet. The link is then open, and you complete it later. An open link stops nothing: the record can be submitted and approved with it.",
      ),
    ).toBeInTheDocument();
    fireEvent.change(screen.getByLabelText("Note of the link"), { target: { value: "Booked for Friday." } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect((await postedBody(requests)).link).toEqual({ mechanism: "InPersonVisit", note: "Booked for Friday.", completedOn: null });
  });

  it("sends the day a comparison of the face was done", async () => {
    const { requests } = renderAt(formPath, world(), (request) => (request.method === "POST" ? json({ id: "x" }, 201) : undefined));
    fireEvent.click(await screen.findByLabelText("Name"));
    fireEvent.click(screen.getByLabelText("Electronic check"));
    fireEvent.change(screen.getByLabelText("Source (required)"), { target: { value: "Example Identity Service" } });
    fireEvent.click(within(linkSection()).getByLabelText("A comparison of the face with the document"));
    fireEvent.change(screen.getByLabelText("Done on"), { target: { value: "2026-12-15" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect((await postedBody(requests)).link).toEqual({ mechanism: "Biometric", note: null, completedOn: "2026-12-15" });
  });

  it("shows no day for a first payment, and marks the note required for Something else", async () => {
    renderAt(formPath, world());
    fireEvent.click(await screen.findByLabelText("Electronic check"));
    fireEvent.click(within(linkSection()).getByLabelText("A first payment from a bank account in the person's name"));
    expect(screen.queryByLabelText("Done on")).not.toBeInTheDocument();
    expect(screen.getByLabelText("Note of the link")).toBeInTheDocument();

    fireEvent.click(within(linkSection()).getByLabelText("Something else"));
    expect(screen.getByLabelText("Note of the link (required)")).toBeInTheDocument();
    expect(screen.getByLabelText("Done on")).toBeInTheDocument();
  });

  it("sends no link for another method", async () => {
    const { requests } = renderAt(formPath, world(), (request) => (request.method === "POST" ? json({ id: "x" }, 201) : undefined));
    fireEvent.click(await screen.findByLabelText("Name"));
    fireEvent.click(screen.getByLabelText("Electronic check"));
    fireEvent.click(within(linkSection()).getByLabelText("Something else"));
    fireEvent.click(screen.getByLabelText("In person"));
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await postedBody(requests)).not.toHaveProperty("link");
  });

  it("shows errors.Link at the section", async () => {
    renderAt(formPath, world(), (request) =>
      request.method === "POST" ? problem(400, { title: "Bad Request", errors: { Link: ["Say what in the note."] } }) : undefined,
    );
    fireEvent.click(await screen.findByLabelText("Name"));
    fireEvent.click(screen.getByLabelText("Electronic check"));
    fireEvent.click(within(linkSection()).getByLabelText("Something else"));
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await within(linkSection()).findByText("Say what in the note.")).toBeInTheDocument();
  });
});

describe("the checks and the link under a verification (adviser-portal-due-diligence-identity-checks IC11)", () => {
  beforeEach(() => stubBrowser(tabPath));

  async function verifications(w: World) {
    renderAt(tabPath, w);
    await screen.findByRole("heading", { name: "Verifications" });
    return screen.getByRole("heading", { name: "Verifications" }).closest("section") as HTMLElement;
  }

  it("shows the checks it rests on and an open link with Complete the link", async () => {
    const table = await verifications(linkWorld());

    expect(within(table).getByText("Rests on 1 identity check, asked 2026-12-16.")).toBeInTheDocument();
    expect(within(table).getByText("A first payment from a bank account in the person's name")).toBeInTheDocument();
    const open = within(table).getByText("Open");
    expect(open.closest("[data-tone]")).toHaveAttribute("data-tone", "attention");
    expect(within(table).getByText("An open link stops nothing.")).toBeInTheDocument();
    expect(within(table).getByRole("link", { name: "Complete the link" })).toHaveAttribute(
      "href",
      `${tabPath}/verifications/${electronicVerificationId}/link`,
    );
    expect(within(table).getByText("Jordan was told that the first deposit must come from a bank account in their own name.")).toBeInTheDocument();
  });

  it("shows a complete link with its day, who recorded it, and the receipt of the first payment", async () => {
    const table = await verifications(linkWorld([electronicVerification({ link: completedFirstPayment })]));

    expect(within(table).getByText("Complete: done on 2026-12-21, recorded by Alex Adviser on 2026-12-22 13:15")).toBeInTheDocument();
    expect(within(table).queryByRole("link", { name: "Complete the link" })).not.toBeInTheDocument();
    expect(within(table).getByRole("link", { name: "Deposit of 2026-12-21 from LEE J M, account ****7788" })).toHaveAttribute(
      "href",
      `/transactions/${receiptTransactionId}`,
    );
    expect(within(table).getByText("As the bank gave it on the day the link was completed.")).toBeInTheDocument();
  });

  it("offers no completion for a withdrawn verification, and shows nothing for a method with no link", async () => {
    const withdrawn = electronicVerification({ withdrawn: { by: { id: "x", name: "Taylor Admin" }, at: "2026-12-18T00:00:00Z", reason: "Wrong person." } });
    const table = await verifications(linkWorld([withdrawn, verification()]));

    expect(within(table).queryByRole("link", { name: "Complete the link" })).not.toBeInTheDocument();
    expect(within(table).getAllByText("A first payment from a bank account in the person's name")).toHaveLength(1);
  });
});

describe("the checks and the link of a verification a submission rests on (adviser-portal-due-diligence-identity-checks IC16)", () => {
  it("shows them under the verification, with no action", async () => {
    const path = `${tabPath}/submissions/1`;
    stubBrowser(path);
    renderDueDiligence(adviserMe(), path, {
      ...linkWorld(),
      items: [submissionItem({ restsOn: [electronicVerificationId] })],
    });

    const restsOn = (await screen.findByRole("heading", { name: "It rests on" })).closest("section") as HTMLElement;
    expect(await within(restsOn).findByText("Rests on 1 identity check, asked 2026-12-16.")).toBeInTheDocument();
    expect(within(restsOn).getByText("A first payment from a bank account in the person's name")).toBeInTheDocument();
    expect(within(restsOn).getByText("Open")).toBeInTheDocument();
    expect(within(restsOn).queryByRole("link", { name: "Complete the link" })).not.toBeInTheDocument();
  });
});

describe("an open link, where a person decides (adviser-portal-due-diligence-identity-checks IC14)", () => {
  const openLinkSentence = "A link of an electronic verification is open.";

  it("says so beside the Customer party, on the status card, and on the decision card, which it does not disable", async () => {
    stubBrowser(tabPath);
    const jordan = { ...submitted().parties[0], linkOpen: true };
    renderDueDiligence(admin(), tabPath, {
      ...linkWorld(),
      record: submitted({ parties: [jordan] }),
    });

    const card = (await screen.findByRole("heading", { name: "Decision" })).closest("section") as HTMLElement;
    expect(
      within(card).getByText(
        "Jordan Mere Lee: a link of an electronic verification is open. The person is not yet bound to the identity that was verified. An approval is not held by it.",
      ),
    ).toBeInTheDocument();
    expect(within(card).getByRole("button", { name: "Approve" })).not.toBeDisabled();

    const status = screen.getByRole("heading", { name: "Status" }).closest("section") as HTMLElement;
    expect(within(status).getByText("1 open link of an electronic verification. An open link stops nothing.")).toBeInTheDocument();

    const particulars = screen.getByRole("heading", { name: "Particulars" }).closest("section") as HTMLElement;
    const beside = within(particulars).getByText(openLinkSentence);
    expect(beside.className).toContain("text-status-attention-foreground");
  });

  it("says so beside a related party in the table of related parties", async () => {
    stubBrowser(tabPath);
    const record = trustRecord();
    record.parties = record.parties.map((party) => (party.id === robinId ? { ...party, linkOpen: true } : party));
    renderDueDiligence(admin(), tabPath, world({ record, evidence: trustEvidence() }));

    const related = (await screen.findByRole("heading", { name: "Related parties" })).closest("section") as HTMLElement;
    expect(within(related).getAllByText(openLinkSentence)).toHaveLength(1);
    const status = screen.getByRole("heading", { name: "Status" }).closest("section") as HTMLElement;
    expect(within(status).getByText("1 open link of an electronic verification. An open link stops nothing.")).toBeInTheDocument();
  });

  it("draws none of the lines with no open link", async () => {
    stubBrowser(tabPath);
    renderDueDiligence(admin(), tabPath, world({ record: submitted() }));

    await screen.findByRole("heading", { name: "Decision" });
    expect(screen.queryByText(openLinkSentence)).not.toBeInTheDocument();
    expect(screen.queryByText(/open link of an electronic verification/)).not.toBeInTheDocument();
    expect(screen.queryByText(/a link of an electronic verification is open/)).not.toBeInTheDocument();
  });
});
