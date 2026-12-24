import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { today } from "@/features/advice/adviceParts";
import { admin, advicePath, adviser, sentBody } from "@/test/advice";
import {
  accepted,
  firmAdvisers,
  givenId,
  givenRecord,
  lackingRecord,
  openId,
  openRecord,
  recordRoute,
  recordsPath,
  recordWorld,
  renderRecords,
  reviewId,
  withdrawnRecord,
  withdrawnRecordId,
} from "@/test/adviceRecords";
import { chooseOption, openSelect, pickOption } from "@/test/chooseOption";
import { problem, requestsTo, stubBrowser } from "@/test/fees";

const post = (id: string, step: string, answer: () => Response | Promise<Response>) => (request: Request) =>
  request.method === "POST" && request.url.endsWith(`${recordsPath}/${id}/${step}`) ? answer() : undefined;
const done = () => new Response(null, { status: 204 });
const stale = () => problem(409, { title: "Conflict", code: "stale_row_version" });
const conflict = "This row changed. Reload and try again.";

async function openStep(name: string) {
  fireEvent.click(await screen.findByRole("button", { name }));
  return within(await screen.findByRole("dialog"));
}

/** The reads of the record sent so far. */
const reads = (requests: Request[], id: string) => requestsTo(requests, "GET", `${recordsPath}/${id}`);

describe("the actions on an advice record (adviser-portal-advice-records AR7 to AR11)", () => {
  beforeEach(() => stubBrowser(advicePath));

  describe("give (AR7)", () => {
    it("is disabled while anything is missing, of the record or of a recommendation", async () => {
      const [first] = lackingRecord().recommendations;
      const { router } = renderRecords(
        adviser(),
        recordRoute(openId),
        recordWorld([openRecord({ recommendations: [{ ...first, missing: ["Risks"] }] }), { ...openRecord({ missing: ["Scope"] }), id: reviewId }]),
      );

      expect(await screen.findByRole("button", { name: "Give" })).toBeDisabled();
      expect(screen.getByText("See what is still missing above.")).toBeInTheDocument();
      await router.navigate(recordRoute(reviewId));
      await waitFor(() => expect(screen.getByText("The nature and scope")).toBeInTheDocument());
      expect(screen.getByRole("button", { name: "Give" })).toBeDisabled();
    });

    it("says what it fixes, starts at today, sends the day, the channel and the row version, and reads the record again", async () => {
      const { requests } = renderRecords(adviser(), recordRoute(openId), recordWorld([openRecord()]), post(openId, "give", done));

      const dialog = await openStep("Give");
      expect(
        dialog.getByText(
          "After this nobody can change the record, you included. The platform keeps the fact find, the risk profile and each portfolio as they are now. The customer can read the record in their portal.",
        ),
      ).toBeInTheDocument();
      expect(dialog.getByLabelText("Given to the customer on")).toHaveValue(today());
      fireEvent.change(dialog.getByLabelText("Given to the customer on"), { target: { value: "2026-12-22" } });
      await chooseOption("How", "Video call", dialog);
      fireEvent.click(dialog.getByRole("button", { name: "Give" }));

      await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
      expect(await sentBody(requests, "POST", `${recordsPath}/${openId}/give`)).toEqual({
        givenOn: "2026-12-22",
        channel: "VideoCall",
        rowVersion: "AAAAAAAAC2E=",
      });
      await waitFor(() => expect(reads(requests, openId)).toHaveLength(2));
    });

    it("shows a refusal in the dialog and reads the record again: what it needs may have changed", async () => {
      const refused = () =>
        problem(400, { title: "Validation", errors: { Channel: ["Channel is required."], Recommendations: ["The portfolio is not active."] } });
      const { requests } = renderRecords(adviser(), recordRoute(openId), recordWorld([openRecord()]), post(openId, "give", refused));

      const dialog = await openStep("Give");
      fireEvent.click(dialog.getByRole("button", { name: "Give" }));

      expect(await dialog.findByText("Channel is required.")).toBeInTheDocument();
      expect(dialog.getByText("The portfolio is not active.")).toBeInTheDocument();
      await waitFor(() => expect(reads(requests, openId)).toHaveLength(2));
    });

    it("shows the conflict notice on a 409 and reads the record again", async () => {
      const { requests } = renderRecords(adviser(), recordRoute(openId), recordWorld([openRecord()]), post(openId, "give", stale));

      const dialog = await openStep("Give");
      fireEvent.click(dialog.getByRole("button", { name: "Give" }));

      expect(await screen.findByText(conflict)).toBeInTheDocument();
      expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
      await waitFor(() => expect(reads(requests, openId)).toHaveLength(2));
    });
  });

  describe("who gave the advice (AR41)", () => {
    const label = "Adviser who gave the advice";
    const keepsYou =
      "The record keeps you as the adviser. If another adviser gave this advice, a firm administrator gives the record and names them.";
    const [own, former, colleague] = firmAdvisers;

    it("lets a TenantAdmin name another Adviser of the firm, one who left too, and sends the id", async () => {
      const { requests } = renderRecords(admin(), recordRoute(openId), recordWorld([openRecord()]), post(openId, "give", done));

      const dialog = await openStep("Give");
      expect(dialog.getByLabelText(label)).toHaveTextContent("The customer's adviser today");
      expect(dialog.queryByText(keepsYou)).not.toBeInTheDocument();
      await waitFor(() => expect(requestsTo(requests, "GET", "/users/advisers")).toHaveLength(1));
      await openSelect(label, dialog);
      expect(await screen.findByRole("option", { name: colleague.name })).toBeInTheDocument();
      expect(screen.getAllByRole("option").map((option) => option.textContent)).toEqual([
        "The customer's adviser today",
        `${former.name} (disabled)`,
        colleague.name,
      ]);
      expect(screen.queryByRole("option", { name: own.name })).not.toBeInTheDocument();
      await pickOption(`${former.name} (disabled)`);
      await chooseOption("How", "Email", dialog);
      fireEvent.click(dialog.getByRole("button", { name: "Give" }));

      await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
      expect(await sentBody(requests, "POST", `${recordsPath}/${openId}/give`)).toEqual({
        givenOn: today(),
        channel: "Email",
        adviserId: former.id,
        rowVersion: "AAAAAAAAC2E=",
      });
    });

    it("sends no adviser when a TenantAdmin leaves the choice as it starts", async () => {
      const { requests } = renderRecords(admin(), recordRoute(openId), recordWorld([openRecord()]), post(openId, "give", done));

      const dialog = await openStep("Give");
      expect(dialog.getByLabelText(label)).toBeInTheDocument();
      await chooseOption("How", "Email", dialog);
      fireEvent.click(dialog.getByRole("button", { name: "Give" }));

      await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
      expect(await sentBody(requests, "POST", `${recordsPath}/${openId}/give`)).toEqual({
        givenOn: today(),
        channel: "Email",
        rowVersion: "AAAAAAAAC2E=",
      });
    });

    it("tells an Adviser that the record keeps them, with no choice and no read of the Advisers", async () => {
      const { requests } = renderRecords(adviser(), recordRoute(openId), recordWorld([openRecord()]));

      const dialog = await openStep("Give");
      expect(dialog.getByText(keepsYou)).toBeInTheDocument();
      expect(dialog.queryByLabelText(label)).not.toBeInTheDocument();
      expect(requestsTo(requests, "GET", "/users/advisers")).toEqual([]);
    });

    it("shows a refusal of the Adviser under the choice, and keeps the choice", async () => {
      const message = "AdviserId must be an Adviser of the firm. An Adviser names only themself.";
      renderRecords(admin(), recordRoute(openId), recordWorld([openRecord()]), post(openId, "give", () =>
        problem(400, { title: "Validation", errors: { AdviserId: [message] } }),
      ));

      const dialog = await openStep("Give");
      await chooseOption(label, colleague.name, dialog);
      fireEvent.click(dialog.getByRole("button", { name: "Give" }));

      const shown = await dialog.findByText(message);
      expect(dialog.getByLabelText(label)).toHaveTextContent(colleague.name);
      expect(dialog.getByLabelText(label).compareDocumentPosition(shown) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
      expect(shown.compareDocumentPosition(dialog.getByRole("button", { name: "Give" })) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    });
  });

  describe("discard (AR8)", () => {
    it("asks first, sends the discard and returns to the tab", async () => {
      const confirm = vi.spyOn(window, "confirm").mockReturnValueOnce(false).mockReturnValueOnce(true);
      const { requests, router } = renderRecords(admin(), recordRoute(openId), recordWorld([openRecord()]), post(openId, "discard", done));

      const button = await screen.findByRole("button", { name: "Discard" });
      fireEvent.click(button);
      expect(confirm).toHaveBeenCalledWith("Discard this record? It was never given, and it is removed.");
      expect(requestsTo(requests, "POST", `${recordsPath}/${openId}/discard`)).toHaveLength(0);
      fireEvent.click(button);

      await waitFor(() => expect(router.state.location.pathname).toBe(advicePath));
      expect(await sentBody(requests, "POST", `${recordsPath}/${openId}/discard`)).toEqual({ rowVersion: "AAAAAAAAC2E=" });
    });

    it("shows Give, Edit and Discard for a record in preparation, and nothing of a given one", async () => {
      renderRecords(admin(), recordRoute(openId), recordWorld([openRecord()]));

      expect(await screen.findByRole("button", { name: "Give" })).toBeEnabled();
      // The other link Edit is that of the customer, in the heading of the page.
      expect(screen.getAllByRole("link", { name: "Edit" }).map((link) => link.getAttribute("href"))).toContain(recordRoute(openId, "/edit"));
      for (const name of ["Withdraw", "Record the customer's decision"]) {
        expect(screen.queryByRole("button", { name })).not.toBeInTheDocument();
      }
      expect(screen.queryByRole("link", { name: "Replace with new advice" })).not.toBeInTheDocument();
    });
  });

  describe("the customer's decision (AR9)", () => {
    it("sends the five fields and the row version, and reads the record again", async () => {
      const { requests } = renderRecords(adviser(), recordRoute(givenId), recordWorld(), post(givenId, "decisions", done));

      const dialog = await openStep("Record the customer's decision");
      expect(dialog.getByText("The customer does not read what you did to check.")).toBeInTheDocument();
      expect(dialog.getByLabelText("They told us on")).toHaveValue(today());
      await chooseOption("The decision", "Accepted", dialog);
      await chooseOption("How", "Phone", dialog);
      fireEvent.change(dialog.getByLabelText("What you did to check that they understood"), { target: { value: " They said it back. " } });
      fireEvent.click(dialog.getByRole("button", { name: "Record" }));

      await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
      expect(await sentBody(requests, "POST", `${recordsPath}/${givenId}/decisions`)).toEqual({
        outcome: "Accepted",
        decidedOn: today(),
        channel: "Phone",
        understanding: "They said it back.",
        note: null,
        rowVersion: "AAAAAAAAC1E=",
      });
      await waitFor(() => expect(reads(requests, givenId)).toHaveLength(2));
    });

    it("asks for what was checked, and for a note only for a decision in part", async () => {
      const { requests } = renderRecords(adviser(), recordRoute(givenId), recordWorld(), post(givenId, "decisions", done));

      const dialog = await openStep("Record the customer's decision");
      fireEvent.click(dialog.getByRole("button", { name: "Record" }));
      expect(await dialog.findByText("Say what you did to check.")).toBeInTheDocument();
      expect(dialog.queryByText("Say which part.")).not.toBeInTheDocument();
      fireEvent.change(dialog.getByLabelText("What you did to check that they understood"), { target: { value: "Asked them." } });
      await chooseOption("The decision", "Accepted in part", dialog);
      expect(dialog.getAllByText("Say which part.")).toHaveLength(2);
      fireEvent.click(dialog.getByRole("button", { name: "Record" }));
      expect(requestsTo(requests, "POST", `${recordsPath}/${givenId}/decisions`)).toHaveLength(0);
      fireEvent.change(dialog.getByLabelText("Note"), { target: { value: "The travel account only." } });
      fireEvent.click(dialog.getByRole("button", { name: "Record" }));

      await waitFor(() => expect(requestsTo(requests, "POST", `${recordsPath}/${givenId}/decisions`)).toHaveLength(1));
      expect(await sentBody(requests, "POST", `${recordsPath}/${givenId}/decisions`)).toMatchObject({
        outcome: "AcceptedInPart",
        note: "The travel account only.",
      });
    });

    it("may record a second decision, on a replaced record too", async () => {
      renderRecords(
        adviser(),
        recordRoute(givenId),
        recordWorld([givenRecord({ decision: accepted, decisions: [accepted], replacedBy: { id: reviewId, title: "Later", givenOn: "2027-11-04" } })]),
      );

      expect(await screen.findByRole("button", { name: "Record the customer's decision" })).toBeEnabled();
    });
  });

  describe("withdraw (AR10)", () => {
    it("asks for a note with the sentences of what it does, sends it and reads the record again", async () => {
      const { requests } = renderRecords(admin(), recordRoute(givenId), recordWorld(), post(givenId, "withdraw", done));

      const dialog = await openStep("Withdraw");
      expect(
        dialog.getByText(
          "Withdraw a record that was given by mistake: under the wrong customer, twice, or before it was finished. Advice that was really given is replaced by new advice, not withdrawn. The record stays on the file, and the customer no longer reads it. A withdrawal cannot be taken back.",
        ),
      ).toBeInTheDocument();
      fireEvent.click(dialog.getByRole("button", { name: "Withdraw" }));
      expect(await dialog.findByText("Enter a note.")).toBeInTheDocument();
      fireEvent.change(dialog.getByLabelText("Note"), { target: { value: "Given twice." } });
      fireEvent.click(dialog.getByRole("button", { name: "Withdraw" }));

      await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
      expect(await sentBody(requests, "POST", `${recordsPath}/${givenId}/withdraw`)).toEqual({ note: "Given twice.", rowVersion: "AAAAAAAAC1E=" });
      await waitFor(() => expect(reads(requests, givenId)).toHaveLength(2));
    });

    it.each([
      [
        "it is refused",
        () => problem(400, { title: "Validation", errors: { Status: ["The advice record is Withdrawn."] } }),
        "The advice record is Withdrawn.",
      ],
      ["no answer comes", () => Promise.reject(new TypeError("Failed to fetch")), "The request failed."],
    ])("keeps the dialog and the note when %s, and says so there", async (_, answer, sentence) => {
      renderRecords(admin(), recordRoute(givenId), recordWorld(), post(givenId, "withdraw", answer));

      const dialog = await openStep("Withdraw");
      fireEvent.change(dialog.getByLabelText("Note"), { target: { value: "Given twice." } });
      fireEvent.click(dialog.getByRole("button", { name: "Withdraw" }));

      expect(await screen.findByText(sentence)).toBeInTheDocument();
      expect(within(screen.getByRole("dialog")).getByText(sentence)).toBeInTheDocument();
      expect(dialog.getByLabelText("Note")).toHaveValue("Given twice.");
    });

    it("closes with the conflict notice on a 409", async () => {
      renderRecords(admin(), recordRoute(givenId), recordWorld(), post(givenId, "withdraw", stale));

      const dialog = await openStep("Withdraw");
      fireEvent.change(dialog.getByLabelText("Note"), { target: { value: "Given twice." } });
      fireEvent.click(dialog.getByRole("button", { name: "Withdraw" }));

      expect(await screen.findByText(conflict)).toBeInTheDocument();
      expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    });

    it("shows nothing of a record in preparation for a given one", async () => {
      renderRecords(admin(), recordRoute(givenId));

      expect(await screen.findByRole("button", { name: "Withdraw" })).toBeInTheDocument();
      for (const name of ["Give", "Discard"]) {
        expect(screen.queryByRole("button", { name })).not.toBeInTheDocument();
      }
      expect(screen.getAllByRole("link", { name: "Edit" })).toHaveLength(1);
    });

    it("leaves a withdrawn record with no action", async () => {
      renderRecords(admin(), recordRoute(withdrawnRecordId), recordWorld([withdrawnRecord()]));

      await screen.findByText(/^Withdrawn .* by Blair Adviser/);
      for (const name of ["Give", "Discard", "Withdraw", "Record the customer's decision"]) {
        expect(screen.queryByRole("button", { name })).not.toBeInTheDocument();
      }
      expect(screen.queryByRole("link", { name: "Replace with new advice" })).not.toBeInTheDocument();
    });
  });

  it("starts new advice that replaces a record in force, and not one that was replaced (AR11)", async () => {
    const { router } = renderRecords(
      admin(),
      recordRoute(givenId),
      recordWorld([givenRecord(), { ...givenRecord({ replacedBy: { id: givenId, title: "Later", givenOn: "2027-11-04" } }), id: reviewId }]),
    );

    fireEvent.click(await screen.findByRole("link", { name: "Replace with new advice" }));
    await waitFor(() => expect(router.state.location.pathname).toBe(`${advicePath}/records/new`));
    expect(router.state.location.search).toBe(`?replaces=${givenId}`);
    expect(await screen.findByLabelText("Replaces")).toHaveTextContent("Investing your savings for retirement of 2026-12-29");
    await router.navigate(recordRoute(reviewId));
    expect(await screen.findByText("Given, replaced by later advice")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Replace with new advice" })).not.toBeInTheDocument();
    // advice-records R35: the later record is withdrawn first.
    expect(screen.getByRole("button", { name: "Record the customer's decision" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Withdraw" })).not.toBeInTheDocument();
  });
});
