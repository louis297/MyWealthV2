import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  admin,
  adviserMe,
  alex,
  copyId,
  customerId,
  evidence,
  licence,
  licenceId,
  partyId,
  passport,
  passportId,
  renderDueDiligence,
  verification,
  world,
  type World,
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
    it("is opened by Record a document over the documents of the tab", async () => {
      renderAt(adviserMe(), tabPath, world());

      expect(await screen.findByRole("link", { name: "Record a document" })).toHaveAttribute("href", newPath);
    });

    it("is not offered for a party with 20 documents", async () => {
      const twenty = Array.from({ length: 20 }, (_, index) =>
        passport({ id: `d0c00000-0000-0000-0000-0000000001${String(index).padStart(2, "0")}`, inEvidence: false }),
      );
      renderAt(adviserMe(), tabPath, world({ evidence: evidence(twenty, []) }));

      expect(await screen.findByText("A party holds at most 20 documents.")).toBeInTheDocument();
      expect(screen.queryByRole("link", { name: "Record a document" })).not.toBeInTheDocument();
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
});
