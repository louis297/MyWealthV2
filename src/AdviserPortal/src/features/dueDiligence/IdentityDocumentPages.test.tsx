import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  admin,
  adviserMe,
  alex,
  checksEvidence,
  identityCheck,
  pendingCheck,
  copyId,
  customerId,
  evidence,
  licence,
  licenceId,
  partyId,
  passport,
  passportId,
  renderDueDiligence,
  saleAgreement,
  saleAgreementId,
  verification,
  world,
  type World,
  robinId,
  robinPassportId,
  trustDeedId,
  trustEvidence,
  trustPartyId,
  trustRecord,
} from "@/test/dueDiligence";
import { chooseOption, openSelect } from "@/test/chooseOption";
import { json, problem, requestsTo, stubBrowser } from "@/test/fees";
import type { CurrentUser } from "@/features/session/sessionSlice";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

const tabPath = `/customers/${customerId}/due-diligence`;
const dd = `/users/customers/${customerId}/due-diligence`;
const newPath = `${tabPath}/documents/new`;
const pagePath = (documentId: string) => `${tabPath}/documents/${documentId}`;

function renderAt(me: CurrentUser, path: string, w: World, handler: (request: Request) => Response | undefined = () => undefined) {
  stubBrowser(path);
  return renderDueDiligence(me, path, w, handler);
}

describe("an identity document (adviser-portal-due-diligence DD15, DD16, DD19)", () => {
  let confirm: ReturnType<typeof vi.spyOn>;

  beforeEach(() => {
    confirm = vi.spyOn(window, "confirm").mockReturnValue(true);
  });

  describe("the form (DD15)", () => {
    it("is opened by Record an identity document over the identity documents of the tab", async () => {
      renderAt(adviserMe(), tabPath, world());

      expect(await screen.findByRole("link", { name: "Record an identity document" })).toHaveAttribute(
        "href",
        `${newPath}?group=identity`,
      );
    });

    it("is not offered for a party with 20 documents", async () => {
      const twenty = Array.from({ length: 20 }, (_, index) =>
        passport({ id: `d0c00000-0000-0000-0000-0000000001${String(index).padStart(2, "0")}`, inEvidence: false }),
      );
      renderAt(adviserMe(), tabPath, world({ evidence: evidence(twenty, []) }));

      // adviser-portal-due-diligence-enhanced "Evidence": the sentence is in the place of both buttons.
      expect(await screen.findAllByText("A party holds at most 20 documents.")).toHaveLength(2);
      expect(screen.queryByRole("link", { name: /^Record an? (identity|supporting) document$/ })).not.toBeInTheDocument();
    });

    it("offers the eleven types and marks the fields each type requires", async () => {
      renderAt(admin(), newPath, world());

      await openSelect("Type (required)");
      expect(screen.getAllByRole("option").map((option) => option.textContent)).toEqual([
        "Passport",
        "Travel document",
        "National identity card",
        "Driver licence",
        "Firearms licence",
        "Birth certificate",
        "Citizenship certificate",
        "Photo card",
        "Bank document",
        "Government document",
        "Other",
      ]);
      fireEvent.keyDown(document.activeElement ?? document.body, { key: "Escape" });

      await chooseOption("Type (required)", "Passport");
      expect(screen.getByLabelText("Description")).toBeInTheDocument();
      expect(screen.getByLabelText("Issued by (required)")).toBeInTheDocument();
      expect(screen.getByLabelText("Number (required)")).toBeInTheDocument();
      expect(screen.getByLabelText("Expiry date (required)")).toBeInTheDocument();

      await chooseOption("Type (required)", "National identity card");
      expect(screen.getByLabelText("Number (required)")).toBeInTheDocument();
      expect(screen.getByLabelText("Expiry date")).toBeInTheDocument();

      await chooseOption("Type (required)", "Other");
      expect(screen.getByLabelText("Description (required)")).toBeInTheDocument();
      expect(screen.getByLabelText("Issued by")).toBeInTheDocument();
      expect(screen.getByLabelText("Number")).toBeInTheDocument();

      await chooseOption("Type (required)", "Bank document");
      expect(screen.queryByLabelText(/^Number/)).not.toBeInTheDocument();
      expect(screen.getByText("The number of a card or of an account is not recorded.")).toBeInTheDocument();
      expect(
        screen.getByText("A document cannot be changed after it is saved. To correct one, remove it and record it again."),
      ).toBeInTheDocument();
    });

    it("shows the certification behind its checkbox, sends the fields and opens the page of the document after a 201", async () => {
      const { requests, router } = renderAt(admin(), newPath, world(), (request) =>
        request.method === "POST" ? json({ id: licenceId }, 201) : undefined,
      );

      await chooseOption("Type (required)", "Driver licence");
      expect(screen.queryByLabelText("Certified by")).not.toBeInTheDocument();
      fireEvent.click(screen.getByLabelText("This is a certified copy"));
      fireEvent.change(screen.getByLabelText("Certified by"), { target: { value: "Pat Lawyer" } });
      fireEvent.change(screen.getByLabelText("Capacity"), { target: { value: "Lawyer" } });
      fireEvent.change(screen.getByLabelText("Certified on"), { target: { value: "2026-12-10" } });
      await chooseOption("Issued by (required)", "New Zealand");
      fireEvent.change(screen.getByLabelText("Number (required)"), { target: { value: "DL123456" } });
      fireEvent.change(screen.getByLabelText("Expiry date (required)"), { target: { value: "2031-01-10" } });
      fireEvent.click(screen.getByRole("button", { name: "Save" }));

      const path = `${dd}/parties/${partyId}/documents`;
      await waitFor(() => expect(requestsTo(requests, "POST", path)).toHaveLength(1));
      expect(JSON.parse(await requestsTo(requests, "POST", path)[0].clone().text())).toEqual({
        type: "DriverLicence",
        description: null,
        issuingCountry: "NZ",
        number: "DL123456",
        issueDate: null,
        expiryDate: "2031-01-10",
        certification: { certifierName: "Pat Lawyer", capacity: "Lawyer", certifiedOn: "2026-12-10" },
      });
      await waitFor(() => expect(router.state.location.pathname).toBe(pagePath(licenceId)));
    });

    it("shows a 400 at its field", async () => {
      renderAt(admin(), newPath, world(), (request) =>
        request.method === "POST"
          ? problem(400, { title: "Bad Request", errors: { Number: ["The number is required for a passport."] } })
          : undefined,
      );

      await chooseOption("Type (required)", "Passport");
      fireEvent.click(screen.getByRole("button", { name: "Save" }));

      expect(await screen.findByText("The number is required for a passport.")).toBeInTheDocument();
    });
  });

  describe("the page (DD16, DD19)", () => {
    it("shows the fields from the evidence read and sends no recorded call when it opens", async () => {
      const { requests } = renderAt(admin(), pagePath(passportId), world(), (request) =>
        new URL(request.url).pathname.endsWith("/reads") ? json({ items: [], page: 1, pageSize: 20, totalCount: 0 }) : undefined,
      );

      expect(await screen.findByRole("heading", { name: "Passport" })).toBeInTheDocument();
      expect(screen.getByRole("heading", { level: 1, name: "Jordan Lee" })).toBeInTheDocument();
      expect(screen.getByText("*****4567")).toBeInTheDocument();
      expect(screen.getByText("New Zealand")).toBeInTheDocument();
      expect(screen.getByText("2020-05-01")).toBeInTheDocument();
      expect(screen.getByText("2030-05-01")).toBeInTheDocument();
      expect(screen.getByText("Recorded by Alex Adviser on 2026-12-16 15:00")).toBeInTheDocument();
      expect(screen.getByText("A verification rests on this document.")).toBeInTheDocument();
      expect(screen.getByText("Showing the number is recorded with your name.")).toBeInTheDocument();
      expect(requestsTo(requests, "GET", `${dd}/documents/${passportId}`)).toHaveLength(0);
      expect(requests.filter((request) => request.url.includes("/content"))).toHaveLength(0);
    });

    it("shows the full number on each press of Show number, until Hide", async () => {
      const { requests } = renderAt(adviserMe(), pagePath(passportId), world(), (request) =>
        new URL(request.url).pathname === `/api${dd}/documents/${passportId}` ? json(passport({ number: "LA1234567" })) : undefined,
      );

      fireEvent.click(await screen.findByRole("button", { name: "Show number" }));
      expect(await screen.findByText("LA1234567")).toBeInTheDocument();
      expect(requestsTo(requests, "GET", `${dd}/documents/${passportId}`)).toHaveLength(1);

      fireEvent.click(screen.getByRole("button", { name: "Hide" }));
      expect(screen.queryByText("LA1234567")).not.toBeInTheDocument();
      expect(screen.getByText("*****4567")).toBeInTheDocument();

      fireEvent.click(screen.getByRole("button", { name: "Show number" }));
      expect(await screen.findByText("LA1234567")).toBeInTheDocument();
      expect(requestsTo(requests, "GET", `${dd}/documents/${passportId}`)).toHaveLength(2);
    });

    it("says where the same number is recorded, by name when the caller reads that Customer", async () => {
      renderAt(
        adviserMe(),
        pagePath(licenceId),
        world({ evidence: evidence([passport(), licence(), licence({ id: "d0c00000-0000-0000-0000-000000000003", sameNumber: { customers: [], elsewhere: true } })]) }),
      );

      const line = await screen.findByText(/^The same document number is recorded for/);
      expect(line).toHaveTextContent("The same document number is recorded for Morgan Reid.");
      expect(within(line).getByRole("link", { name: "Morgan Reid" })).toHaveAttribute(
        "href",
        "/customers/99999999-9999-9999-9999-999999999999/due-diligence",
      );
      expect(line.closest("[data-tone=attention], .text-status-attention-foreground")).not.toBeNull();
    });

    it("says a number is recorded elsewhere without a name", async () => {
      const other = licence({ sameNumber: { customers: [], elsewhere: true } });
      renderAt(adviserMe(), pagePath(licenceId), world({ evidence: evidence([passport(), other]) }));

      expect(
        await screen.findByText("The same document number is recorded for another customer of the firm."),
      ).toBeInTheDocument();
    });

    it("lists the copies with their kind, size and who added them", async () => {
      renderAt(adviserMe(), pagePath(passportId), world());

      const copies = (await screen.findByRole("heading", { name: "Copies" })).closest("section") as HTMLElement;
      expect(within(copies).getByText("JPEG image")).toBeInTheDocument();
      expect(within(copies).getByText("2.4 MB")).toBeInTheDocument();
      expect(within(copies).getByText(`Added by ${alex.name} on 2026-12-16 15:01`)).toBeInTheDocument();
    });

    it("offers no remove action for a document in evidence, and says why", async () => {
      renderAt(adviserMe(), pagePath(passportId), world());

      expect(await screen.findByText("A verification rests on this document, so it and its copies stay.")).toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "Remove" })).not.toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "Remove document" })).not.toBeInTheDocument();
    });

    it("removes a copy and a document that is not in evidence", async () => {
      const withCopy = licence({ copies: passport().copies });
      const { requests, router } = renderAt(
        adviserMe(),
        pagePath(licenceId),
        world({ evidence: evidence([passport(), withCopy], [verification()]) }),
        (request) => (request.method === "DELETE" ? new Response(null, { status: 204 }) : undefined),
      );

      fireEvent.click(await screen.findByRole("button", { name: "Remove" }));
      await waitFor(() => expect(requestsTo(requests, "DELETE", `${dd}/documents/${licenceId}/files/${copyId}`)).toHaveLength(1));

      fireEvent.click(screen.getByRole("button", { name: "Remove document" }));
      expect(confirm).toHaveBeenCalledWith("The document and its copies are removed. This cannot be undone.");
      await waitFor(() => expect(requestsTo(requests, "DELETE", `${dd}/documents/${licenceId}`)).toHaveLength(1));
      await waitFor(() => expect(router.state.location.pathname).toBe(tabPath));
    });

    it("holds the removal while an identity check of the document waits (adviser-portal-due-diligence-identity-checks IC15)", async () => {
      const waiting = pendingCheck({ document: { id: licenceId, type: "DriverLicence", issuingCountry: "NZ", removed: false } });
      renderAt(adviserMe(), pagePath(licenceId), world({ evidence: checksEvidence([waiting], { documents: [passport(), licence()] }) }));

      expect(await screen.findByText("An identity check of this document waits for its answer. Cancel the check first.")).toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "Remove document" })).not.toBeInTheDocument();
    });

    it("offers the removal when the check of the document was answered or cancelled", async () => {
      const answered = identityCheck({ document: { id: licenceId, type: "DriverLicence", issuingCountry: "NZ", removed: false }, inEvidence: false });
      renderAt(adviserMe(), pagePath(licenceId), world({ evidence: checksEvidence([answered], { documents: [passport(), licence()] }) }));

      expect(await screen.findByRole("button", { name: "Remove document" })).toBeInTheDocument();
      expect(screen.queryByText("An identity check of this document waits for its answer. Cancel the check first.")).not.toBeInTheDocument();
    });

    it("reads the evidence again on document_in_evidence", async () => {
      const { requests } = renderAt(adviserMe(), pagePath(licenceId), world({ evidence: evidence([passport(), licence()]) }), (request) =>
        request.method === "DELETE" ? problem(409, { title: "Conflict", code: "document_in_evidence", detail: "A verification rests on it." }) : undefined,
      );

      fireEvent.click(await screen.findByRole("button", { name: "Remove document" }));

      await waitFor(() => expect(requestsTo(requests, "GET", `${dd}/evidence`).length).toBeGreaterThan(1));
    });

    it("shows a TenantAdmin who read the document", async () => {
      const { requests } = renderAt(admin(), pagePath(passportId), world(), (request) =>
        new URL(request.url).pathname.endsWith("/reads")
          ? json({
              items: [
                { kind: "Copy", fileId: copyId, readBy: { id: "x", name: "Taylor Admin" }, readAt: "2026-12-18T01:00:00Z" },
                { kind: "Number", fileId: null, readBy: { id: "y", name: "Alex Adviser" }, readAt: "2026-12-17T01:00:00Z" },
                { kind: "Copy", fileId: "f1100000-0000-0000-0000-00000000dead", readBy: { id: "y", name: "Alex Adviser" }, readAt: "2026-12-16T05:00:00Z" },
              ],
              page: 1,
              pageSize: 20,
              totalCount: 3,
            })
          : undefined,
      );

      const reads = (await screen.findByRole("heading", { name: "Who read this" })).closest("section") as HTMLElement;
      await within(reads).findByText("Taylor Admin");
      const rows = within(reads).getAllByRole("row").slice(1).map((row) => within(row).getAllByRole("cell").map((cell) => cell.textContent));
      expect(rows).toEqual([
        ["2026-12-18 14:00", "Taylor Admin", "A copy, JPEG image"],
        ["2026-12-17 14:00", "Alex Adviser", "The number"],
        ["2026-12-16 18:00", "Alex Adviser", "A copy"],
      ]);
      const reads20 = requestsTo(requests, "GET", `${dd}/documents/${passportId}/reads`);
      expect(new URL(reads20[0].url).searchParams.get("pageSize")).toBe("20");
    });

    it("shows an Adviser no reads and sends no such call", async () => {
      const { requests } = renderAt(adviserMe(), pagePath(passportId), world());

      await screen.findByRole("heading", { name: "Passport" });
      expect(screen.queryByRole("heading", { name: "Who read this" })).not.toBeInTheDocument();
      expect(requests.filter((request) => request.url.includes("/reads"))).toHaveLength(0);
    });

    it("shows Not found under the header for a document the record does not have", async () => {
      renderAt(adviserMe(), pagePath("d0c00000-0000-0000-0000-0000000000ff"), world());

      expect(await screen.findByText("Not found")).toBeInTheDocument();
      expect(screen.getByRole("heading", { level: 1, name: "Jordan Lee" })).toBeInTheDocument();
    });
  });

  describe("copies (DD17, DD18)", () => {
    const filesPath = (documentId: string) => `${dd}/documents/${documentId}/files`;
    const contentPath = `${dd}/documents/${passportId}/files/${copyId}/content`;

    function file(name: string, type: string, size = 64) {
      return new File([new Uint8Array(size).fill(7)], name, { type });
    }

    function choose(files: File[]) {
      const input = screen.getByLabelText("Add a copy") as HTMLInputElement;
      fireEvent.change(input, { target: { files } });
    }

    it("sends each chosen file in a request of its own, with its bytes, its type and the request header, then reads the evidence", async () => {
      const unproven = licence({ copies: [] });
      const { requests } = renderAt(adviserMe(), pagePath(licenceId), world({ evidence: evidence([passport(), unproven]) }), (request) =>
        request.method === "POST" ? json({ id: "f1100000-0000-0000-0000-0000000000aa" }, 201) : undefined,
      );

      const input = (await screen.findByLabelText("Add a copy")) as HTMLInputElement;
      expect(input).toHaveAttribute("type", "file");
      expect(input).toHaveAttribute("accept", "image/jpeg,image/png,application/pdf");
      expect(input).toHaveAttribute("multiple");
      const evidenceReads = requestsTo(requests, "GET", `${dd}/evidence`).length;
      choose([file("scan-of-my-passport.jpg", "image/jpeg", 100), file("second.pdf", "application/pdf", 50)]);

      await waitFor(() => expect(requestsTo(requests, "POST", filesPath(licenceId))).toHaveLength(2));
      const [first, second] = requestsTo(requests, "POST", filesPath(licenceId));
      expect(first.headers.get("Content-Type")).toBe("image/jpeg");
      expect(first.headers.get("X-MyWealth-Request")).toBe("1");
      expect((await first.clone().arrayBuffer()).byteLength).toBe(100);
      expect(second.headers.get("Content-Type")).toBe("application/pdf");
      expect((await second.clone().arrayBuffer()).byteLength).toBe(50);
      expect(new URL(first.url).search).toBe("");
      await waitFor(() => expect(requestsTo(requests, "GET", `${dd}/evidence`).length).toBeGreaterThan(evidenceReads));
      expect(screen.queryByText("scan-of-my-passport.jpg")).not.toBeInTheDocument();
    });

    it("sends no file of another type or above the limit, and names it", async () => {
      const { requests } = renderAt(adviserMe(), pagePath(licenceId), world({ evidence: evidence([passport(), licence()]) }));

      await screen.findByLabelText("Add a copy");
      choose([file("a.gif", "image/gif")]);
      expect(await screen.findByText("The file is not a JPEG, a PNG or a PDF.")).toBeInTheDocument();
      choose([file("big.png", "image/png", 10485761)]);
      expect(await screen.findByText("The file is larger than 10 MB.")).toBeInTheDocument();
      expect(requestsTo(requests, "POST", filesPath(licenceId))).toHaveLength(0);
    });

    it.each([
      [413, {}, "The file is larger than 10 MB."],
      [415, {}, "The file is not a JPEG, a PNG or a PDF."],
      [400, { errors: { Content: ["The bytes are not a JPEG."] } }, "The file is not what its type says."],
      [409, { code: "document_upload_off", detail: "This site takes no copies." }, "This site takes no copies."],
    ])("shows the sentence of a %s and names the file that was not stored, keeping those stored before", async (status, body, sentence) => {
      let posts = 0;
      renderAt(adviserMe(), pagePath(licenceId), world({ evidence: evidence([passport(), licence()]) }), (request) => {
        if (request.method !== "POST") {
          return undefined;
        }
        posts += 1;
        return posts === 1 ? json({ id: "f1100000-0000-0000-0000-0000000000aa" }, 201) : problem(status, { title: "Refused", ...body });
      });

      await screen.findByLabelText("Add a copy");
      choose([file("one.jpg", "image/jpeg"), file("two.jpg", "image/jpeg")]);

      expect(await screen.findByText(`File 2 was not stored. ${sentence}`)).toBeInTheDocument();
    });

    it("shows the sentence of the site and no control when the upload is off", async () => {
      renderAt(adviserMe(), pagePath(passportId), world({ evidence: { ...evidence(), upload: { enabled: false, maxFileBytes: 0, contentTypes: [] } } }));

      expect(
        await screen.findByText(
          "This site does not take copies of documents. Record the document here and keep the copy in your firm's own files.",
        ),
      ).toBeInTheDocument();
      expect(screen.queryByLabelText("Add a copy")).not.toBeInTheDocument();
    });

    it("shows no control for a document with 10 copies", async () => {
      const ten = Array.from({ length: 10 }, (_, index) => ({ ...passport().copies[0], id: `f1100000-0000-0000-0000-0000000001${index}0` }));
      renderAt(adviserMe(), pagePath(passportId), world({ evidence: evidence([passport({ copies: ten })]) }));

      await screen.findByRole("heading", { name: "Copies" });
      expect(screen.queryByLabelText("Add a copy")).not.toBeInTheDocument();
    });

    describe("viewing a copy (DD18)", () => {
      let created: Blob[];
      let revoke: ReturnType<typeof vi.fn>;

      beforeEach(() => {
        created = [];
        revoke = vi.fn();
        vi.stubGlobal("URL", Object.assign(URL, {
          createObjectURL: vi.fn((blob: Blob) => {
            created.push(blob);
            return `blob:http://localhost:3000/copy-${created.length}`;
          }),
          revokeObjectURL: revoke,
        }));
      });

      it("fetches the content once for each press, with no-store, and shows a JPEG as an image from an object URL of the read's type", async () => {
        const { requests } = renderAt(adviserMe(), pagePath(passportId), world(), (request) =>
          new URL(request.url).pathname === `/api${contentPath}`
            ? new Response(new Uint8Array([0xff, 0xd8, 0xff]), { status: 200, headers: { "Content-Type": "text/html" } })
            : undefined,
        );

        expect(await screen.findByText("Opening a copy is recorded with your name.")).toBeInTheDocument();
        expect(requests.filter((request) => request.url.includes("/content"))).toHaveLength(0);
        fireEvent.click(screen.getByRole("button", { name: "Open" }));

        const dialog = await screen.findByRole("dialog");
        const image = await within(dialog).findByRole("img");
        expect(image).toHaveAttribute("src", "blob:http://localhost:3000/copy-1");
        expect(created[0].type).toBe("image/jpeg");
        const contents = requests.filter((request) => request.url.includes("/content"));
        expect(contents).toHaveLength(1);
        expect(contents[0].cache).toBe("no-store");
        expect(within(dialog).queryByRole("link")).not.toBeInTheDocument();
        expect(within(dialog).queryByRole("button", { name: /download/i })).not.toBeInTheDocument();

        fireEvent.click(within(dialog).getByRole("button", { name: "Close" }));
        await waitFor(() => expect(revoke).toHaveBeenCalledWith("blob:http://localhost:3000/copy-1"));

        fireEvent.click(screen.getByRole("button", { name: "Open" }));
        await screen.findByRole("dialog");
        await waitFor(() => expect(requests.filter((request) => request.url.includes("/content"))).toHaveLength(2));
      });

      it("shows a PDF in the browser's viewer, in a frame, and revokes the URL when the page is left", async () => {
        const pdf = passport({ copies: [{ ...passport().copies[0], contentType: "application/pdf" }] });
        const { router } = renderAt(adviserMe(), pagePath(passportId), world({ evidence: evidence([pdf]) }), (request) =>
          new URL(request.url).pathname === `/api${contentPath}`
            ? new Response(new Uint8Array([0x25, 0x50, 0x44, 0x46]), { status: 200, headers: { "Content-Type": "application/pdf" } })
            : undefined,
        );

        fireEvent.click(await screen.findByRole("button", { name: "Open" }));
        const dialog = await screen.findByRole("dialog");
        await waitFor(() => expect(dialog.querySelector("iframe")).not.toBeNull());
        expect(dialog.querySelector("iframe")).toHaveAttribute("src", "blob:http://localhost:3000/copy-1");
        expect(created[0].type).toBe("application/pdf");

        await router.navigate(tabPath);
        await waitFor(() => expect(revoke).toHaveBeenCalledWith("blob:http://localhost:3000/copy-1"));
      });

      it("says when the file of a copy is missing or damaged", async () => {
        renderAt(adviserMe(), pagePath(passportId), world(), (request) =>
          new URL(request.url).pathname === `/api${contentPath}`
            ? problem(409, { title: "Conflict", code: "document_copy_unavailable" })
            : undefined,
        );

        fireEvent.click(await screen.findByRole("button", { name: "Open" }));
        const dialog = await screen.findByRole("dialog");

        expect(
          await within(dialog).findByText("This copy is recorded, and its file is missing or damaged. It cannot be shown."),
        ).toBeInTheDocument();
      });
    });
  });
});

describe("a supporting document (adviser-portal-due-diligence-enhanced ED10, ED11)", () => {
  beforeEach(() => {
    vi.spyOn(window, "confirm").mockReturnValue(true);
  });

  const supportingPath = `${newPath}?group=supporting`;
  const sentences: [string, string][] = [
    ["Investment statement", "A statement of an investment, a superannuation or a KiwiSaver account."],
    ["Income document", "A payslip, a confirmation of a salary, or a statement of earnings of a tax authority."],
    ["Financial accounts", "The financial statements of a business."],
    ["Sale agreement", "An agreement for the sale of a property, a business or shares, or its settlement statement."],
    ["Estate document", "A grant of probate, letters of administration, or a will."],
    ["Professional letter", "A letter of a lawyer, an accountant or another agent of the person."],
    ["Utility document", "A bill or a letter of a utility, a council or a landlord."],
  ];

  describe("the form (ED10)", () => {
    it("lists the seven types, marks Description required, and shows no Number but the sentence in its place", async () => {
      renderAt(admin(), supportingPath, world());

      expect(await screen.findByRole("heading", { name: "Record a supporting document" })).toBeInTheDocument();
      await openSelect("Type (required)");
      expect(screen.getAllByRole("option").map((option) => option.textContent)).toEqual(sentences.map(([type]) => type));
      fireEvent.keyDown(document.activeElement ?? document.body, { key: "Escape" });

      expect(screen.getByLabelText("Description (required)")).toBeInTheDocument();
      expect(screen.getByText("What the document is, who issued it and what period it covers.")).toBeInTheDocument();
      expect(screen.getByLabelText("Issued by")).toBeInTheDocument();
      expect(screen.getByLabelText("Issue date")).toBeInTheDocument();
      expect(screen.getByLabelText("Expiry date")).toBeInTheDocument();
      expect(screen.getByLabelText("This is a certified copy")).toBeInTheDocument();
      expect(screen.queryByLabelText(/^Number/)).not.toBeInTheDocument();
      expect(screen.getByText("The number of an account, of a tax file or of a contract is not recorded.")).toBeInTheDocument();
    });

    it.each(sentences)("says what the type %s is when it is chosen", async (type, sentence) => {
      renderAt(admin(), supportingPath, world());

      await chooseOption("Type (required)", type);
      expect(screen.getByText(sentence)).toBeInTheDocument();
      for (const [, other] of sentences.filter(([name]) => name !== type)) {
        expect(screen.queryByText(other)).not.toBeInTheDocument();
      }
    });

    it("sends a supporting document with no number and opens its page after a 201", async () => {
      const { requests, router } = renderAt(admin(), supportingPath, world(), (request) =>
        request.method === "POST" ? json({ id: saleAgreementId }, 201) : undefined,
      );

      await chooseOption("Type (required)", "Sale agreement");
      fireEvent.change(screen.getByLabelText("Description (required)"), {
        target: { value: " Agreement for the sale of the shares of Tan Freight Pty Ltd, 3 March 2026 " },
      });
      await chooseOption("Issued by", "Australia");
      fireEvent.change(screen.getByLabelText("Issue date"), { target: { value: "2026-03-03" } });
      fireEvent.click(screen.getByRole("button", { name: "Save" }));

      const path = `${dd}/parties/${partyId}/documents`;
      await waitFor(() => expect(requestsTo(requests, "POST", path)).toHaveLength(1));
      expect(JSON.parse(await requestsTo(requests, "POST", path)[0].clone().text())).toEqual({
        type: "SaleAgreement",
        description: "Agreement for the sale of the shares of Tan Freight Pty Ltd, 3 March 2026",
        issuingCountry: "AU",
        number: null,
        issueDate: "2026-03-03",
        expiryDate: null,
        certification: null,
      });
      await waitFor(() => expect(router.state.location.pathname).toBe(pagePath(saleAgreementId)));
    });

    it("shows errors.Description and errors.Number at their fields", async () => {
      renderAt(admin(), supportingPath, world(), (request) =>
        request.method === "POST"
          ? problem(400, {
              title: "Bad Request",
              errors: { Description: ["Description is required."], Number: ["A supporting document takes no number."] },
            })
          : undefined,
      );

      await chooseOption("Type (required)", "Income document");
      fireEvent.click(screen.getByRole("button", { name: "Save" }));

      expect(await screen.findByText("Description is required.")).toBeInTheDocument();
      expect(screen.getByText("A supporting document takes no number.")).toBeInTheDocument();
    });

    it.each([
      ["?group=identity", `${newPath}?group=identity`],
      ["no group", newPath],
    ])("is the form of an identity document with %s", async (_name, path) => {
      renderAt(admin(), path, world());

      expect(await screen.findByRole("heading", { name: "Record an identity document" })).toBeInTheDocument();
      await openSelect("Type (required)");
      expect(screen.getAllByRole("option")).toHaveLength(11);
      expect(screen.getAllByRole("option")[0]).toHaveTextContent("Passport");
    });
  });

  describe("the page (ED11)", () => {
    const withSupporting = () => world({ evidence: evidence([passport(), saleAgreement()]) });

    it("has no number, no Show number and no same number, and sends no call of the full read", async () => {
      const { requests } = renderAt(adviserMe(), pagePath(saleAgreementId), withSupporting());

      expect(await screen.findByRole("heading", { name: "Sale agreement" })).toBeInTheDocument();
      expect(screen.getByText("Agreement for the sale of the shares of Tan Freight Pty Ltd, 3 March 2026")).toBeInTheDocument();
      expect(screen.getByText("Australia")).toBeInTheDocument();
      expect(screen.getByText("2026-03-03")).toBeInTheDocument();
      expect(screen.queryByText("Number")).not.toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "Show number" })).not.toBeInTheDocument();
      expect(screen.queryByText("Showing the number is recorded with your name.")).not.toBeInTheDocument();
      expect(screen.queryByText(/same document number/)).not.toBeInTheDocument();
      expect(requestsTo(requests, "GET", `${dd}/documents/${saleAgreementId}`)).toHaveLength(0);
    });

    it("has the copies, the upload and the removal as an identity document has them", async () => {
      renderAt(
        adviserMe(),
        pagePath(saleAgreementId),
        world({ evidence: evidence([passport(), saleAgreement({ inEvidence: false, copies: passport().copies })]) }),
      );

      expect(await screen.findByRole("heading", { name: "Copies" })).toBeInTheDocument();
      expect(screen.getByRole("button", { name: "Open" })).toBeInTheDocument();
      expect(screen.getByRole("button", { name: "Remove" })).toBeInTheDocument();
      expect(screen.getByLabelText("Add a copy")).toBeInTheDocument();
      expect(screen.getByRole("button", { name: "Remove document" })).toBeInTheDocument();
    });
  });
});

describe("an entity document and a document of a party (adviser-portal-due-diligence-entities EN13, EN14)", () => {
  beforeEach(() => {
    vi.spyOn(window, "confirm").mockReturnValue(true);
  });

  const trustWorld = () => world({ record: trustRecord(), evidence: trustEvidence() });
  const entityTypes: [string, string][] = [
    ["Trust deed", "A trust deed, or a deed of appointment, retirement or variation."],
    ["Register extract", "A certificate or an extract of a register of companies or of another public register."],
    ["Constitution", "The constitution of a company, a shareholders' agreement or the like."],
    ["Ownership document", "A share register, a structure chart, or a written statement about the owners, the controllers or the nominees."],
    ["Authority document", "A power of attorney, a resolution, an authority to act form or a court order."],
  ];

  it("lists the five entity types with their sentences, marks Description required and shows no Number (EN14)", async () => {
    renderAt(admin(), `${newPath}?group=entity`, trustWorld());

    expect(await screen.findByRole("heading", { name: "Record an entity document" })).toBeInTheDocument();
    await openSelect("Type (required)");
    expect(screen.getAllByRole("option").map((option) => option.textContent)).toEqual(entityTypes.map(([type]) => type));
    fireEvent.keyDown(document.activeElement ?? document.body, { key: "Escape" });
    for (const [type, sentence] of entityTypes) {
      await chooseOption("Type (required)", type);
      expect(screen.getByText(sentence)).toBeInTheDocument();
    }
    expect(screen.getByLabelText("Description (required)")).toBeInTheDocument();
    expect(screen.getByLabelText("Issued by")).toBeInTheDocument();
    expect(screen.getByLabelText("Expiry date")).toBeInTheDocument();
    expect(screen.queryByLabelText(/^Number/)).not.toBeInTheDocument();
    expect(screen.getByText("An entity document takes no number.")).toBeInTheDocument();
  });

  it("writes for the Customer party with no party in the address (EN13)", async () => {
    const { requests } = renderAt(admin(), `${newPath}?group=entity`, trustWorld(), (request) =>
      request.method === "POST" ? json({ id: trustDeedId }, 201) : undefined,
    );

    await chooseOption("Type (required)", "Trust deed");
    fireEvent.change(screen.getByLabelText("Description (required)"), { target: { value: "Deed of the Harper Family Trust" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    const path = `${dd}/parties/${trustPartyId}/documents`;
    await waitFor(() => expect(requestsTo(requests, "POST", path)).toHaveLength(1));
    expect(JSON.parse(await requestsTo(requests, "POST", path)[0].clone().text())).toMatchObject({ type: "TrustDeed", number: null });
  });

  it("writes for the party in the address, names it in the title and returns to its page (EN13)", async () => {
    const { requests, router } = renderAt(admin(), `${newPath}?group=identity&party=${robinId}`, trustWorld(), (request) =>
      request.method === "POST" ? json({ id: robinPassportId }, 201) : undefined,
    );

    expect(await screen.findByRole("heading", { name: "Record an identity document for Robin Harper" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Cancel" })).toHaveAttribute("href", `${tabPath}/parties/${robinId}`);
    await chooseOption("Type (required)", "Passport");
    await chooseOption("Issued by (required)", "New Zealand");
    fireEvent.change(screen.getByLabelText("Number (required)"), { target: { value: "RH100200" } });
    fireEvent.change(screen.getByLabelText("Expiry date (required)"), { target: { value: "2031-01-01" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    const path = `${dd}/parties/${robinId}/documents`;
    await waitFor(() => expect(requestsTo(requests, "POST", path)).toHaveLength(1));
    await waitFor(() => expect(router.state.location.pathname).toBe(`${tabPath}/parties/${robinId}`));
  });

  it("says Not found for a party the record does not have", async () => {
    renderAt(admin(), `${newPath}?group=identity&party=99999999-0000-4000-8000-000000000000`, trustWorld());

    expect(await screen.findByText("Not found")).toBeInTheDocument();
  });
});
