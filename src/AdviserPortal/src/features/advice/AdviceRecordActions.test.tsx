import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { today } from "@/features/advice/adviceParts";
import { admin, advicePath, adviser, sentBody } from "@/test/advice";
import {
  lackingRecord,
  openId,
  openRecord,
  recordRoute,
  recordsPath,
  recordWorld,
  renderRecords,
  reviewId,
} from "@/test/adviceRecords";
import { chooseOption } from "@/test/chooseOption";
import { problem, requestsTo, stubBrowser } from "@/test/fees";

const post = (id: string, step: string, answer: () => Response) => (request: Request) =>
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

describe("the actions on an advice record (adviser-portal-advice-records AR7, AR8)", () => {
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
});
