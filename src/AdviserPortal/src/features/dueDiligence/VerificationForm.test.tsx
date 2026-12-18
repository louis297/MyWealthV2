import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  adviserMe,
  cancelledCheck,
  checkId,
  checksEvidence,
  customerId,
  identityCheck,
  pendingCheck,
  staleCheckId,
  enhancedRecord,
  enhancedRelationship,
  evidence,
  licence,
  partyId,
  passport,
  passportId,
  person,
  record,
  renderDueDiligence,
  saleAgreement,
  saleAgreementId,
  sourceOfFunds,
  sourceOfWealth,
  submitted,
  verification,
  verificationId,
  world,
  type World,
  entityVerification,
  formerPartyId,
  jamieId,
  robinId,
  trusteeCompanyId,
  trustEvidence,
  trustPartyId,
  trustRecord,
  trustStructure,
} from "@/test/dueDiligence";
import { json, problem, requestsTo, stubBrowser } from "@/test/fees";
import { admin, renderDueDiligence as renderAs } from "@/test/dueDiligence";
import { endedOnboarding, harbour, kauri, kauriId } from "@/test/reliance";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

const tabPath = `/customers/${customerId}/due-diligence`;
const formPath = `${tabPath}/verifications/new`;
const dd = `/users/customers/${customerId}/due-diligence`;
const postPath = `${dd}/parties/${partyId}/verifications`;

function today() {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, "0")}-${String(now.getDate()).padStart(2, "0")}`;
}

function renderAt(path: string, w: World, handler: (request: Request) => Response | undefined = () => undefined) {
  stubBrowser(path);
  return renderDueDiligence(adviserMe(), path, w, handler);
}

describe("verifications (adviser-portal-due-diligence DD12, DD20)", () => {
  beforeEach(() => {
    vi.spyOn(window, "confirm").mockReturnValue(true);
  });

  describe("on the tab (DD12)", () => {
    it("offers Record a verification and Withdraw for a verification in force", async () => {
      const withdrawn = verification({
        id: "7e700000-0000-0000-0000-000000000002",
        withdrawn: { by: { id: "x", name: "Taylor Admin" }, at: "2026-12-18T00:00:00Z", reason: "Wrong Customer." },
      });
      renderAt(tabPath, world({ evidence: evidence([passport()], [verification(), withdrawn]) }));

      expect(await screen.findByRole("link", { name: "Record a verification" })).toHaveAttribute("href", formPath);
      expect(screen.getAllByRole("button", { name: "Withdraw" })).toHaveLength(1);
    });

    it("offers neither while the record is submitted, says why, and still offers to record a document", async () => {
      renderAt(tabPath, world({ record: submitted() }));

      expect(
        await screen.findByText("The record is submitted. Return it to preparation to change its verifications."),
      ).toBeInTheDocument();
      expect(screen.queryByRole("link", { name: "Record a verification" })).not.toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "Withdraw" })).not.toBeInTheDocument();
      expect(screen.getByRole("link", { name: "Record an identity document" })).toBeInTheDocument();
      expect(screen.getByRole("link", { name: "Record a supporting document" })).toBeInTheDocument();
    });

    it("withdraws a verification with a required reason", async () => {
      const { requests } = renderAt(tabPath, world(), (request) =>
        request.method === "POST" ? new Response(null, { status: 204 }) : undefined,
      );

      fireEvent.click(await screen.findByRole("button", { name: "Withdraw" }));
      const dialog = await screen.findByRole("dialog");
      expect(within(dialog).getByText("A withdrawn verification stays on the record and cannot be put back.")).toBeInTheDocument();
      fireEvent.click(within(dialog).getByRole("button", { name: "Withdraw" }));
      expect(await within(dialog).findByText("Enter a reason.")).toBeInTheDocument();
      fireEvent.change(within(dialog).getByLabelText("Reason"), { target: { value: "The passport was of another person." } });
      fireEvent.click(within(dialog).getByRole("button", { name: "Withdraw" }));

      const path = `${dd}/verifications/${verificationId}/withdraw`;
      await waitFor(() => expect(requestsTo(requests, "POST", path)).toHaveLength(1));
      expect(JSON.parse(await requestsTo(requests, "POST", path)[0].clone().text())).toEqual({
        reason: "The passport was of another person.",
      });
    });
  });

  describe("the form (DD20)", () => {
    it("has the particulars, the four methods with their sentences, the documents, and today's date", async () => {
      renderAt(formPath, world({ evidence: evidence([passport(), licence()], []) }));

      expect(await screen.findByLabelText("Name")).not.toBeDisabled();
      expect(screen.getByLabelText("Date of birth")).not.toBeDisabled();
      expect(screen.getByLabelText("In person")).toBeInTheDocument();
      expect(screen.getByText("You saw the documents with the person present. Choose at least one document.")).toBeInTheDocument();
      expect(screen.getByLabelText("Certified copy")).toBeInTheDocument();
      expect(
        screen.getByText("Your firm received a certified copy. Choose at least one document that is recorded as a certified copy."),
      ).toBeInTheDocument();
      expect(screen.getByLabelText("Electronic check")).toBeInTheDocument();
      expect(
        screen.getByText("An electronic source or an identity service answered. Tick the identity checks, or name the source of a check made outside the platform."),
      ).toBeInTheDocument();
      expect(screen.getByLabelText("Other")).toBeInTheDocument();
      expect(screen.getByText("Anything else your firm's programme allows. Say in the note what was done.")).toBeInTheDocument();
      expect(screen.getByLabelText("Passport, New Zealand, *****4567")).toBeInTheDocument();
      expect(screen.getByLabelText("Driver licence, New Zealand, ****1234, certified copy")).toBeInTheDocument();
      expect(screen.getByLabelText("Verified on")).toHaveValue(today());
      expect(screen.queryByLabelText(/^Source( \(required\))?$/)).not.toBeInTheDocument();
      expect(
        screen.getByText("The platform records your statement. It does not check whether this is enough under your firm's programme."),
      ).toBeInTheDocument();
    });

    it("disables a particular the record does not hold yet", async () => {
      const base = record();
      renderAt(
        formPath,
        world({ record: record({ parties: [{ ...base.parties[0], person: { ...person, dateOfBirth: null } }], missing: ["DateOfBirth"] }) }),
      );

      expect(await screen.findByLabelText("Date of birth")).toBeDisabled();
      // The date of birth, and the source of wealth that the fixture does not state (adviser-portal-due-diligence-enhanced ED12).
      expect(screen.getAllByText("Not on the record yet.")).toHaveLength(2);
      expect(screen.getByLabelText("Name")).not.toBeDisabled();
    });

    it("shows the source fields for an electronic check and marks the note required for Other", async () => {
      renderAt(formPath, world());

      fireEvent.click(await screen.findByLabelText("Electronic check"));
      expect(screen.getByLabelText("Source (required)")).toBeInTheDocument();
      expect(screen.getByLabelText("Source reference")).toBeInTheDocument();
      expect(screen.getByLabelText("Note")).toBeInTheDocument();
      fireEvent.click(screen.getByLabelText("Other"));
      expect(screen.queryByLabelText(/^Source( \(required\))?$/)).not.toBeInTheDocument();
      expect(screen.getByLabelText("Note (required)")).toBeInTheDocument();
    });

    it("states what is ticked with the values of the record, and sends no name and no date of birth", async () => {
      const { requests, router } = renderAt(formPath, world(), (request) =>
        request.method === "POST" ? json({ id: "7e700000-0000-0000-0000-0000000000aa" }, 201) : undefined,
      );

      fireEvent.click(await screen.findByLabelText("Name"));
      expect(screen.getByText("You are stating that you verified: the name Jordan Mere Lee.")).toBeInTheDocument();
      fireEvent.click(screen.getByLabelText("Date of birth"));
      expect(
        screen.getByText("You are stating that you verified: the name Jordan Mere Lee; the date of birth 1984-03-17."),
      ).toBeInTheDocument();
      fireEvent.click(screen.getByLabelText("In person"));
      fireEvent.click(screen.getByLabelText("Passport, New Zealand, *****4567"));
      fireEvent.change(screen.getByLabelText("Verified on"), { target: { value: "2026-12-16" } });
      fireEvent.click(screen.getByRole("button", { name: "Save" }));

      await waitFor(() => expect(requestsTo(requests, "POST", postPath)).toHaveLength(1));
      expect(JSON.parse(await requestsTo(requests, "POST", postPath)[0].clone().text())).toEqual({
        verifies: ["Name", "DateOfBirth"],
        method: "InPerson",
        documents: [passportId],
        verifiedOn: "2026-12-16",
        source: null,
        sourceReference: null,
        note: null,
        rowVersion: "AAAAAAAAB9E=",
      });
      await waitFor(() => expect(router.state.location.pathname).toBe(tabPath));
    });

    it("shows a 400 at its field and errors.Status over the form", async () => {
      renderAt(formPath, world(), (request) =>
        request.method === "POST"
          ? problem(400, { title: "Bad Request", errors: { Documents: ["Choose at least one document."], Status: ["The record is submitted."] } })
          : undefined,
      );

      fireEvent.click(await screen.findByLabelText("Name"));
      fireEvent.click(screen.getByLabelText("In person"));
      fireEvent.click(screen.getByRole("button", { name: "Save" }));

      expect(await screen.findByText("Choose at least one document.")).toBeInTheDocument();
      expect(screen.getByText("The record is submitted.")).toBeInTheDocument();
    });

    it("reads the record again on a 409, keeps the choices, shows the new values and sends nothing by itself", async () => {
      let reads = 0;
      const changed = record({ parties: [{ ...record().parties[0], person: { ...person, familyName: "Lee-Smith" } }], rowVersion: "AAAAAAAAB9F=" });
      const { requests } = renderAt(formPath, world(), (request) => {
        const path = new URL(request.url).pathname;
        if (request.method === "GET" && path === `/api${dd}`) {
          reads += 1;
          return json(reads === 1 ? record() : changed);
        }
        return request.method === "POST" ? problem(409, { title: "Conflict", code: "stale_row_version" }) : undefined;
      });

      fireEvent.click(await screen.findByLabelText("Name"));
      fireEvent.click(screen.getByLabelText("Electronic check"));
      fireEvent.change(screen.getByLabelText("Source (required)"), { target: { value: "Example Identity Service" } });
      fireEvent.click(screen.getByRole("button", { name: "Save" }));

      expect(await screen.findByText("The record changed. Check the particulars below, then save again.")).toBeInTheDocument();
      expect(await screen.findByText("You are stating that you verified: the name Jordan Mere Lee-Smith.")).toBeInTheDocument();
      expect(screen.getByLabelText("Name")).toBeChecked();
      expect(screen.getByLabelText("Source (required)")).toHaveValue("Example Identity Service");
      expect(requestsTo(requests, "POST", postPath)).toHaveLength(1);
    });

    it("shows no form while the record is submitted", async () => {
      renderAt(formPath, world({ record: submitted() }));

      expect(
        await screen.findByText("The record is submitted. Return it to preparation to change its verifications."),
      ).toBeInTheDocument();
      expect(screen.queryByLabelText("Name")).not.toBeInTheDocument();
    });
  });
});

describe("a verification of an address or of a source (adviser-portal-due-diligence-enhanced ED12)", () => {
  const enhancedWorld = () => world({ record: enhancedRecord(), evidence: evidence([passport(), saleAgreement()], [verification()]) });

  it("offers the five particulars, at either level", async () => {
    renderAt(formPath, world());

    const group = (await screen.findByText("What you verified")).closest("fieldset") as HTMLElement;
    expect(within(group).getAllByRole("checkbox").map((box) => box.getAttribute("id"))).toEqual([
      "dd-verifies-Name",
      "dd-verifies-DateOfBirth",
      "dd-verifies-Address",
      "dd-verifies-SourceOfWealth",
      "dd-verifies-SourceOfFunds",
    ]);
    expect(screen.getByLabelText("Address")).not.toBeDisabled();
    expect(screen.getByLabelText("Source of funds")).not.toBeDisabled();
    // The record of the fixture states no source of wealth.
    expect(screen.getByLabelText("Source of wealth")).toBeDisabled();
    expect(within(group).getAllByText("Not on the record yet.")).toHaveLength(1);
  });

  it("disables an address the record does not hold", async () => {
    const base = record();
    renderAt(formPath, world({ record: record({ parties: [{ ...base.parties[0], person: { ...person, address: null } }] }) }));

    expect(await screen.findByLabelText("Address")).toBeDisabled();
  });

  it("offers no source on a party that is not the Customer party", async () => {
    const base = enhancedRecord();
    // adviser-portal-due-diligence-entities EN13: a related party is named in the address.
    renderAt(`${formPath}?party=${partyId}`, world({ record: enhancedRecord({ parties: [{ ...base.parties[0], role: "Related" }] }) }));

    expect(await screen.findByLabelText("Address")).toBeInTheDocument();
    expect(screen.queryByLabelText("Source of wealth")).not.toBeInTheDocument();
    expect(screen.queryByLabelText("Source of funds")).not.toBeInTheDocument();
  });

  it("lists the identity documents first, then the supporting documents by type and description", async () => {
    renderAt(formPath, world({ record: enhancedRecord(), evidence: evidence([saleAgreement(), passport()], [verification()]) }));

    const group = (await screen.findByText("Documents")).closest("fieldset") as HTMLElement;
    expect(within(group).getAllByRole("checkbox").map((box) => ((box as HTMLInputElement).labels?.[0]?.textContent ?? ""))).toEqual([
      "Passport, New Zealand, *****4567",
      "Sale agreement, Agreement for the sale of the shares of Tan Freight Pty Ltd, 3 March 2026",
    ]);
  });

  it("marks the note required when a source is ticked, with its sentence", async () => {
    renderAt(formPath, enhancedWorld());

    fireEvent.click(await screen.findByLabelText("Address"));
    expect(screen.getByLabelText("Note")).toBeInTheDocument();
    expect(screen.queryByText("Say what the documents showed and what you concluded.")).not.toBeInTheDocument();
    fireEvent.click(screen.getByLabelText("Source of funds"));
    expect(screen.getByLabelText("Note (required)")).toBeInTheDocument();
    expect(screen.getByText("Say what the documents showed and what you concluded.")).toBeInTheDocument();
  });

  it("states the address and the text of each source ticked, and sends no address and no text", async () => {
    const { requests } = renderAt(formPath, enhancedWorld(), (request) =>
      request.method === "POST" ? json({ id: "7e700000-0000-0000-0000-0000000000ab" }, 201) : undefined,
    );

    fireEvent.click(await screen.findByLabelText("Address"));
    expect(
      screen.getByText("You are stating that you verified: the address 12 Example Street, Sydney NSW 2000, Australia."),
    ).toBeInTheDocument();
    fireEvent.click(screen.getByLabelText("Source of wealth"));
    fireEvent.click(screen.getByLabelText("Source of funds"));
    expect(
      screen.getByText(
        `You are stating that you verified: the address 12 Example Street, Sydney NSW 2000, Australia; the source of wealth "${sourceOfWealth}"; the source of funds "${sourceOfFunds}".`,
      ),
    ).toBeInTheDocument();
    fireEvent.click(screen.getByLabelText("Certified copy"));
    fireEvent.click(screen.getByLabelText(/^Sale agreement/));
    fireEvent.change(screen.getByLabelText("Note (required)"), { target: { value: "A sale to an unrelated buyer." } });
    fireEvent.change(screen.getByLabelText("Verified on"), { target: { value: "2026-12-16" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(requestsTo(requests, "POST", postPath)).toHaveLength(1));
    expect(JSON.parse(await requestsTo(requests, "POST", postPath)[0].clone().text())).toEqual({
      verifies: ["Address", "SourceOfWealth", "SourceOfFunds"],
      method: "CertifiedCopy",
      documents: [saleAgreementId],
      verifiedOn: "2026-12-16",
      source: null,
      sourceReference: null,
      note: "A sale to an unrelated buyer.",
      rowVersion: "AAAAAAAAB9E=",
    });
  });

  it("shows errors.Verifies and errors.Note at their fields", async () => {
    renderAt(formPath, enhancedWorld(), (request) =>
      request.method === "POST"
        ? problem(400, {
            title: "Bad Request",
            errors: {
              Verifies: ["Verifies names something the record does not hold."],
              Note: ["Note is required when a source of wealth or of funds is verified."],
            },
          })
        : undefined,
    );

    fireEvent.click(await screen.findByLabelText("Source of wealth"));
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    const group = (await screen.findByText("What you verified")).closest("fieldset") as HTMLElement;
    expect(await within(group).findByText("Verifies names something the record does not hold.")).toBeInTheDocument();
    expect(screen.getByText("Note is required when a source of wealth or of funds is verified.")).toBeInTheDocument();
  });

  it("on a 409 shows the new values, and unticks and disables a particular the record no longer holds", async () => {
    let reads = 0;
    const changed = enhancedRecord({ relationship: { ...enhancedRelationship, sourceOfWealth: "Inherited a farm in 2019." , sourceOfFunds: null }, rowVersion: "AAAAAAAAB9F=" });
    renderAt(formPath, enhancedWorld(), (request) => {
      const path = new URL(request.url).pathname;
      if (request.method === "GET" && path === `/api${dd}`) {
        reads += 1;
        return json(reads === 1 ? enhancedRecord() : changed);
      }
      return request.method === "POST" ? problem(409, { title: "Conflict", code: "stale_row_version" }) : undefined;
    });

    fireEvent.click(await screen.findByLabelText("Source of wealth"));
    fireEvent.click(screen.getByLabelText("Source of funds"));
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText("The record changed. Check the particulars below, then save again.")).toBeInTheDocument();
    expect(
      await screen.findByText('You are stating that you verified: the source of wealth "Inherited a farm in 2019.".'),
    ).toBeInTheDocument();
    expect(screen.getByLabelText("Source of wealth")).toBeChecked();
    expect(screen.getByLabelText("Source of funds")).not.toBeChecked();
    expect(screen.getByLabelText("Source of funds")).toBeDisabled();
  });
});

describe("a verification of a party (adviser-portal-due-diligence-entities EN13, EN15)", () => {
  const trustWorld = (evidenceOverride = trustEvidence()) => world({ record: trustRecord(), evidence: evidenceOverride });
  const respond = (request: Request) => (request.method === "POST" ? json({ id: "7e700000-0000-0000-0000-0000000000cc" }, 201) : undefined);
  const offered = () =>
    within(screen.getByRole("group", { name: "What you verified" }))
      .getAllByRole("checkbox")
      .map((box) => box.parentElement?.querySelector("label")?.textContent);

  async function sent(requests: Request[], partyId: string) {
    const path = `${dd}/parties/${partyId}/verifications`;
    await waitFor(() => expect(requestsTo(requests, "POST", path)).toHaveLength(1));
    return JSON.parse(await requestsTo(requests, "POST", path)[0].clone().text());
  }

  it("offers the name and the structure of the trust, its address and the sources, and states what is copied (EN15)", async () => {
    const { requests, router } = renderAt(formPath, trustWorld(), respond);

    expect(await screen.findByRole("heading", { name: "Record a verification" })).toBeInTheDocument();
    expect(offered()).toEqual(["Legal name and registration number", "Structure", "Address", "Source of wealth", "Source of funds"]);
    fireEvent.click(screen.getByRole("checkbox", { name: "Legal name and registration number" }));
    fireEvent.click(screen.getByRole("checkbox", { name: "Structure" }));
    expect(screen.getByLabelText("Note (required)")).toBeInTheDocument();
    expect(screen.getByText("Say what the documents showed about who owns and controls the entity.")).toBeInTheDocument();
    expect(
      screen.getByText(
        "You are stating that you verified: the legal name Harper Family Trust, with no registration number; the structure: Discretionary family trust, New Zealand, formed on 2015-06-02, and the text of the structure.",
      ),
    ).toBeInTheDocument();
    fireEvent.click(screen.getByRole("radio", { name: "Certified copy" }));
    fireEvent.click(screen.getByRole("checkbox", { name: "Trust deed, Deed of the Harper Family Trust, 2 June 2015" }));
    fireEvent.change(screen.getByLabelText("Note (required)"), { target: { value: "The deed names three trustees." } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect((await sent(requests, trustPartyId)).verifies).toEqual(["Name", "Structure"]);
    await waitFor(() => expect(router.state.location.pathname).toBe(tabPath));
  });

  it("offers a related person who acts on behalf the authority and no source, names the person and returns to its page (EN13, EN15)", async () => {
    const { requests, router } = renderAt(`${formPath}?party=${robinId}`, trustWorld(), respond);

    expect(await screen.findByRole("heading", { name: "Record a verification for Robin Harper" })).toBeInTheDocument();
    expect(offered()).toEqual(["Name", "Date of birth", "Address", "Authority to act"]);
    expect(screen.getByRole("link", { name: "Cancel" })).toHaveAttribute("href", `${tabPath}/parties/${robinId}`);
    fireEvent.click(screen.getByRole("checkbox", { name: "Authority to act" }));
    expect(
      screen.getByText(
        'You are stating that you verified: the authority "Trustee under the deed. Gives instructions for the trust with one other trustee.".',
      ),
    ).toBeInTheDocument();
    fireEvent.click(screen.getByRole("radio", { name: "Other" }));
    fireEvent.change(screen.getByLabelText("Note (required)"), { target: { value: "Read the deed." } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect((await sent(requests, robinId)).verifies).toEqual(["Authority"]);
    await waitFor(() => expect(router.state.location.pathname).toBe(`${tabPath}/parties/${robinId}`));
  });

  it("offers no authority to a party that does not act on behalf, and no date of birth to an entity (EN15)", async () => {
    const { unmount } = renderAt(`${formPath}?party=${jamieId}`, trustWorld());
    await screen.findByRole("heading", { name: "Record a verification for Jamie Harper" });
    expect(offered()).toEqual(["Name", "Date of birth", "Address"]);
    unmount();

    renderAt(`${formPath}?party=${trusteeCompanyId}`, trustWorld());
    await screen.findByRole("heading", { name: "Record a verification for Example Trustees (2015) Limited" });
    expect(offered()).toEqual(["Legal name and registration number", "Structure", "Address"]);
    // The record holds no structure and no address of the trustee company.
    expect(screen.getByRole("checkbox", { name: "Structure" })).toBeDisabled();
    expect(screen.getByRole("checkbox", { name: "Address" })).toBeDisabled();
  });

  it("shows no form for a former party (EN15)", async () => {
    renderAt(
      `${formPath}?party=${formerPartyId}`,
      trustWorld(trustEvidence({}, [{ id: formerPartyId, kind: "Person", role: "Related", former: true, name: "Sam Harper", unverified: [], documents: [], verifications: [] }])),
    );

    expect(await screen.findByText("This party is not in the current submission.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Save" })).not.toBeInTheDocument();
  });

  it("lists what a verification of an entity kept in the verifications table", async () => {
    renderAt(tabPath, world({ record: trustRecord(), evidence: trustEvidence({ unverified: [], verifications: [entityVerification()] }) }));

    const table = (await screen.findByRole("heading", { name: "Verifications" })).closest("section")!.querySelector("table")!;
    const cell = within(table).getAllByRole("row")[1].querySelector("td") as HTMLElement;
    expect(within(cell).getByText("Name: Harper Family Trust")).toBeInTheDocument();
    expect(within(cell).getByText("Structure: Discretionary family trust, New Zealand, formed on 2015-06-02")).toBeInTheDocument();
    expect(within(cell).getByText(trustStructure)).toBeInTheDocument();
  });
});

describe("the identity checks a verification rests on (adviser-portal-due-diligence-identity-checks IC8, IC9)", () => {
  const checksWorld = () =>
    world({
      evidence: checksEvidence(
        [
          cancelledCheck(),
          identityCheck(),
          identityCheck({ id: staleCheckId, matchesParticulars: false, inEvidence: false }),
          pendingCheck(),
        ],
        { verifications: [] },
      ),
    });

  function checksList() {
    return screen.getByRole("group", { name: "Identity checks this rests on" });
  }

  it("lists the answered checks of the particulars while Name or Date of birth is ticked, for every method", async () => {
    renderAt(formPath, checksWorld());

    await screen.findByLabelText("Name");
    expect(screen.queryByRole("group", { name: "Identity checks this rests on" })).not.toBeInTheDocument();

    fireEvent.click(screen.getByLabelText("Date of birth"));
    const list = checksList();
    expect(within(list).getAllByRole("checkbox")).toHaveLength(1);
    expect(within(list).getByLabelText("Asked 2026-12-16 15:10, Passport, New Zealand")).not.toBeChecked();
    expect(within(list).getByText("Sample credit file: name Matched, date of birth Matched, document Not checked")).toBeInTheDocument();
    expect(within(list).getByText("Sample passport register: name Matched, date of birth Not matched, document Matched")).toBeInTheDocument();
    expect(
      screen.getByText("The platform reads no result. Tick the checks you read, and say in your statement what you verified."),
    ).toBeInTheDocument();

    fireEvent.click(screen.getByLabelText("In person"));
    expect(checksList()).toBeInTheDocument();
    fireEvent.click(screen.getByLabelText("Date of birth"));
    expect(screen.queryByRole("group", { name: "Identity checks this rests on" })).not.toBeInTheDocument();
  });

  it("sends the ticked checks as identityChecks, and leaves the field out when none is ticked", async () => {
    const { requests } = renderAt(formPath, checksWorld(), (request) =>
      request.method === "POST" ? json({ id: "7e700000-0000-0000-0000-0000000000ab" }, 201) : undefined,
    );

    fireEvent.click(await screen.findByLabelText("Name"));
    fireEvent.click(screen.getByLabelText("Asked 2026-12-16 15:10, Passport, New Zealand"));
    fireEvent.click(screen.getByLabelText("Electronic check"));
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(requestsTo(requests, "POST", postPath)).toHaveLength(1));
    const body = JSON.parse(await requestsTo(requests, "POST", postPath)[0].clone().text());
    expect(body.identityChecks).toEqual([checkId]);
    expect(body.source).toBeNull();
  });

  it("leaves identityChecks out of a body with none ticked", async () => {
    const { requests } = renderAt(formPath, checksWorld(), (request) =>
      request.method === "POST" ? json({ id: "7e700000-0000-0000-0000-0000000000ac" }, 201) : undefined,
    );

    fireEvent.click(await screen.findByLabelText("Name"));
    fireEvent.click(screen.getByLabelText("In person"));
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(requestsTo(requests, "POST", postPath)).toHaveLength(1));
    expect(JSON.parse(await requestsTo(requests, "POST", postPath)[0].clone().text())).not.toHaveProperty("identityChecks");
  });

  it("marks Source required for an electronic check only while no check is ticked (IC9)", async () => {
    renderAt(formPath, checksWorld());

    fireEvent.click(await screen.findByLabelText("Name"));
    fireEvent.click(screen.getByLabelText("Electronic check"));
    expect(screen.getByLabelText("Source (required)")).toBeInTheDocument();
    expect(screen.queryByText("The results name their sources. Add a source only for a check made outside the platform.")).not.toBeInTheDocument();

    fireEvent.click(screen.getByLabelText("Asked 2026-12-16 15:10, Passport, New Zealand"));
    expect(screen.getByLabelText("Source")).toBeInTheDocument();
    expect(screen.getByLabelText("Source reference")).toBeInTheDocument();
    expect(screen.getByText("The results name their sources. Add a source only for a check made outside the platform.")).toBeInTheDocument();
  });

  it("shows errors.IdentityChecks and errors.Source at their fields", async () => {
    renderAt(formPath, checksWorld(), (request) =>
      request.method === "POST"
        ? problem(400, {
            title: "Bad Request",
            errors: { IdentityChecks: ["Choose answered checks of these particulars."], Source: ["Name the source, or tick an identity check."] },
          })
        : undefined,
    );

    fireEvent.click(await screen.findByLabelText("Name"));
    fireEvent.click(screen.getByLabelText("Electronic check"));
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await within(checksList()).findByText("Choose answered checks of these particulars.")).toBeInTheDocument();
    expect(screen.getByText("Name the source, or tick an identity check.")).toBeInTheDocument();
  });
});

describe("a verification by reliance (adviser-portal-due-diligence-reliance RL6 to RL8)", () => {
  const inForce = [kauri(), harbour(), endedOnboarding()];
  const responsible = "Your firm stays responsible. A second person of your firm still decides on this record and rates the customer.";

  it("offers the method Another firm verified with its sentence, and the select of the inward arrangements in force", async () => {
    const { requests } = renderAt(formPath, world({ arrangements: inForce }));

    fireEvent.click(await screen.findByLabelText("Another firm verified"));
    expect(
      screen.getByText("Another firm did the due diligence, and your firm relies on it. Choose the arrangement. No document is needed: the other firm holds the evidence."),
    ).toBeInTheDocument();
    fireEvent.click(await screen.findByLabelText("Arrangement"));
    const options = await screen.findAllByRole("option");
    expect(options.map((option) => option.textContent)).toEqual(["Kauri Wealth Limited, Reporting entity"]);
    const read = requests.find((request) => new URL(request.url).pathname === "/api/reliance-arrangements")!;
    const params = new URL(read.url).searchParams;
    expect(params.get("direction")).toBe("Inward");
    expect(params.get("status")).toBe("InForce");
    expect(params.get("pageSize")).toBe("100");
  });

  it("reads no arrangement until the method is chosen", async () => {
    const { requests } = renderAt(formPath, world({ arrangements: inForce }));

    fireEvent.click(await screen.findByLabelText("In person"));
    expect(requests.filter((request) => new URL(request.url).pathname === "/api/reliance-arrangements")).toEqual([]);
  });

  it("shows Source reference and no Source, no link, the documents with none required, and the date as Information received on", async () => {
    renderAt(formPath, world({ arrangements: inForce, evidence: evidence([passport()], []) }));

    fireEvent.click(await screen.findByLabelText("Another firm verified"));
    expect(await screen.findByLabelText("Source reference")).toBeInTheDocument();
    expect(screen.getByText("The reference the other firm uses for this customer or for its check.")).toBeInTheDocument();
    expect(screen.queryByLabelText(/^Source( \(required\))?$/)).not.toBeInTheDocument();
    expect(screen.queryByText("What binds the person to the identity")).not.toBeInTheDocument();
    expect(screen.getByLabelText("Passport, New Zealand, *****4567")).toBeInTheDocument();
    expect(screen.getByLabelText("Information received on")).toHaveValue(today());
    expect(screen.queryByLabelText("Verified on")).not.toBeInTheDocument();
  });

  it("states the party, the firm and what is ticked, says the firm stays responsible, and sends Reliance with the arrangement", async () => {
    const { requests, router } = renderAt(formPath, world({ arrangements: inForce }), (request) =>
      request.method === "POST" ? json({ id: "7e700000-0000-0000-0000-0000000000aa" }, 201) : undefined,
    );

    fireEvent.click(await screen.findByLabelText("Name"));
    fireEvent.click(screen.getByLabelText("Date of birth"));
    fireEvent.click(screen.getByLabelText("Another firm verified"));
    fireEvent.click(await screen.findByLabelText("Arrangement"));
    const option = await screen.findByRole("option", { name: "Kauri Wealth Limited, Reporting entity" });
    fireEvent.pointerDown(option, { pointerType: "mouse", button: 0 });
    fireEvent.click(option);
    expect(
      await screen.findByText(
        "You are stating that your firm received the identity information of Jordan Mere Lee from Kauri Wealth Limited and relies on that firm for the verification of: the name Jordan Mere Lee; the date of birth 1984-03-17.",
      ),
    ).toBeInTheDocument();
    expect(screen.getByText(responsible)).toBeInTheDocument();
    expect(screen.queryByText(/^You are stating that you verified/)).not.toBeInTheDocument();
    fireEvent.change(screen.getByLabelText("Information received on"), { target: { value: "2027-03-08" } });
    fireEvent.change(screen.getByLabelText("Source reference"), { target: { value: "KW-004417" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(requestsTo(requests, "POST", postPath)).toHaveLength(1));
    expect(JSON.parse(await requestsTo(requests, "POST", postPath)[0].clone().text())).toEqual({
      verifies: ["Name", "DateOfBirth"],
      method: "Reliance",
      relianceArrangement: kauriId,
      documents: [],
      verifiedOn: "2027-03-08",
      source: null,
      sourceReference: "KW-004417",
      note: null,
      rowVersion: "AAAAAAAAB9E=",
    });
    await waitFor(() => expect(router.state.location.pathname).toBe(tabPath));
  });

  it("sends no relianceArrangement with another method", async () => {
    const { requests } = renderAt(formPath, world({ arrangements: inForce }), (request) =>
      request.method === "POST" ? json({ id: "7e700000-0000-0000-0000-0000000000aa" }, 201) : undefined,
    );

    fireEvent.click(await screen.findByLabelText("Name"));
    fireEvent.click(screen.getByLabelText("Other"));
    fireEvent.change(screen.getByLabelText("Note (required)"), { target: { value: "Sample data." } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(requestsTo(requests, "POST", postPath)).toHaveLength(1));
    expect(JSON.parse(await requestsTo(requests, "POST", postPath)[0].clone().text())).not.toHaveProperty("relianceArrangement");
  });

  it("replaces the select for an Adviser with no inward arrangement in force by the sentence, and disables Save (RL7)", async () => {
    renderAt(formPath, world({ arrangements: [harbour(), endedOnboarding()] }));

    fireEvent.click(await screen.findByLabelText("Another firm verified"));
    expect(await screen.findByText("Your firm has no arrangement in force under which it relies on another firm.")).toBeInTheDocument();
    expect(screen.getByText("A person of your firm who decides records one.")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Record one" })).not.toBeInTheDocument();
    expect(screen.queryByLabelText("Arrangement")).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Save" })).toBeDisabled();
  });

  it("offers a holder of the compliance permissions Record one (RL7)", async () => {
    stubBrowser(formPath);
    renderAs(admin(), formPath, world({ arrangements: [] }));

    fireEvent.click(await screen.findByLabelText("Another firm verified"));
    expect(await screen.findByText("Your firm has no arrangement in force under which it relies on another firm.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Record one" })).toHaveAttribute("href", "/reliance-arrangements/new");
    expect(screen.getByRole("button", { name: "Save" })).toBeDisabled();
  });

  it("shows errors.RelianceArrangement at the select and reads the arrangements again", async () => {
    const { requests } = renderAt(formPath, world({ arrangements: inForce }), (request) =>
      request.method === "POST"
        ? problem(400, { title: "Bad Request", errors: { RelianceArrangement: ["Choose an inward arrangement in force."] } })
        : undefined,
    );

    fireEvent.click(await screen.findByLabelText("Name"));
    fireEvent.click(screen.getByLabelText("Another firm verified"));
    await screen.findByLabelText("Arrangement");
    const reads = () => requests.filter((request) => new URL(request.url).pathname === "/api/reliance-arrangements").length;
    const before = reads();
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText("Choose an inward arrangement in force.")).toBeInTheDocument();
    await waitFor(() => expect(reads()).toBeGreaterThan(before));
  });
});
