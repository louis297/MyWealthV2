import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  adviserMe,
  customerId,
  evidence,
  licence,
  partyId,
  passport,
  passportId,
  person,
  record,
  renderDueDiligence,
  submitted,
  verification,
  verificationId,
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
      expect(screen.getByText("An electronic source or an identity service answered, outside this platform. Name the source.")).toBeInTheDocument();
      expect(screen.getByLabelText("Other")).toBeInTheDocument();
      expect(screen.getByText("Anything else your firm's programme allows. Say in the note what was done.")).toBeInTheDocument();
      expect(screen.getByLabelText("Passport, New Zealand, *****4567")).toBeInTheDocument();
      expect(screen.getByLabelText("Driver licence, New Zealand, ****1234, certified copy")).toBeInTheDocument();
      expect(screen.getByLabelText("Verified on")).toHaveValue(today());
      expect(screen.queryByLabelText("Source")).not.toBeInTheDocument();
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
      expect(screen.getByText("Not on the record yet.")).toBeInTheDocument();
      expect(screen.getByLabelText("Name")).not.toBeDisabled();
    });

    it("shows the source fields for an electronic check and marks the note required for Other", async () => {
      renderAt(formPath, world());

      fireEvent.click(await screen.findByLabelText("Electronic check"));
      expect(screen.getByLabelText("Source")).toBeInTheDocument();
      expect(screen.getByLabelText("Source reference")).toBeInTheDocument();
      expect(screen.getByLabelText("Note")).toBeInTheDocument();
      fireEvent.click(screen.getByLabelText("Other"));
      expect(screen.queryByLabelText("Source")).not.toBeInTheDocument();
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
      fireEvent.change(screen.getByLabelText("Source"), { target: { value: "Example Identity Service" } });
      fireEvent.click(screen.getByRole("button", { name: "Save" }));

      expect(await screen.findByText("The record changed. Check the name and the date of birth below, then save again.")).toBeInTheDocument();
      expect(await screen.findByText("You are stating that you verified: the name Jordan Mere Lee-Smith.")).toBeInTheDocument();
      expect(screen.getByLabelText("Name")).toBeChecked();
      expect(screen.getByLabelText("Source")).toHaveValue("Example Identity Service");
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
