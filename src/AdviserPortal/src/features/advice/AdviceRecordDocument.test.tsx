import { act, fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { AdviceRecord } from "@/features/advice/adviceRecordsApi";
import { admin, advicePath, adviser, officer } from "@/test/advice";
import { givenId, givenRecord, openId, openRecord, recordRoute, recordsPath, recordWorld, renderRecords, withdrawnRecord, withdrawnRecordId } from "@/test/adviceRecords";
import { json, problem, requestsTo, stubBrowser } from "@/test/fees";

const executionId = "7c2e9a41-3b5d-4f68-8e17-0a9b1c2d3e4f";
const documentOf = (status: string): AdviceRecord["document"] => ({ executionId, status });
const none = "No document was made for this record.";
const makePath = `${recordsPath}/${givenId}/document`;

/** The part "Document" of the page of a record. */
async function part() {
  return within((await screen.findByRole("heading", { name: "Document" })).parentElement as HTMLElement);
}

describe("the document of an advice record (adviser-portal-advice-records AR27, AR28)", () => {
  beforeEach(() => stubBrowser(advicePath));

  it.each([
    { document: documentOf("Queued"), words: "Being made", button: false },
    { document: documentOf("Running"), words: "Being made", button: false },
    { document: documentOf("Succeeded"), words: "Advice document (PDF)", button: false },
    { document: documentOf("Failed"), words: "Could not be made", button: true },
    { document: null, words: none, button: true },
  ])("says $words, and has the button only when there is no document: $button", async ({ document, words, button }) => {
    renderRecords(adviser(), recordRoute(givenId), recordWorld([givenRecord({ document })]));

    const shown = await part();
    expect(shown.getByText(words)).toBeInTheDocument();
    expect(shown.queryAllByRole("button", { name: "Make the document" })).toHaveLength(button ? 1 : 0);
  });

  describe("while the platform makes it", () => {
    const at = Date.parse(givenRecord().given!.at);
    const readsOf = (requests: Request[]) => requestsTo(requests, "GET", `${recordsPath}/${givenId}`).length;

    beforeEach(() => {
      vi.useFakeTimers({ shouldAdvanceTime: true });
      vi.setSystemTime(at + 1_000);
    });
    afterEach(() => vi.useRealTimers());

    it("says so just after the give, before the server knows of a file, and reads again until it is there", async () => {
      const world = recordWorld([givenRecord({ document: null })]);
      const { requests } = renderRecords(admin(), recordRoute(givenId), world);

      const shown = await part();
      expect(shown.getByText("Being made")).toBeInTheDocument();
      expect(shown.queryByRole("button")).not.toBeInTheDocument();

      world.records = [givenRecord({ document: documentOf("Running") })];
      await act(() => vi.advanceTimersByTimeAsync(5_100));
      expect(readsOf(requests)).toBe(2);
      expect(shown.getByText("Being made")).toBeInTheDocument();

      world.records = [givenRecord({ document: documentOf("Succeeded") })];
      await act(() => vi.advanceTimersByTimeAsync(5_100));
      expect(shown.getByRole("button", { name: "Advice document (PDF)" })).toBeInTheDocument();

      const before = readsOf(requests);
      await act(() => vi.advanceTimersByTimeAsync(20_000));
      expect(readsOf(requests)).toBe(before);
    });

    it("says that there is none, with the button, two minutes after the give, and stops reading", async () => {
      const { requests } = renderRecords(admin(), recordRoute(givenId), recordWorld([givenRecord({ document: null })]));

      const shown = await part();
      expect(shown.getByText("Being made")).toBeInTheDocument();
      await act(() => vi.advanceTimersByTimeAsync(125_000));

      expect(shown.getByText(none)).toBeInTheDocument();
      expect(shown.getByRole("button", { name: "Make the document" })).toBeInTheDocument();
      const before = readsOf(requests);
      await act(() => vi.advanceTimersByTimeAsync(20_000));
      expect(readsOf(requests)).toBe(before);
    });
  });

  it.each([documentOf("Failed"), null])("has no button for a ComplianceOfficer", async (document) => {
    renderRecords(officer(), recordRoute(givenId), recordWorld([givenRecord({ document })]));

    expect((await part()).queryByRole("button")).not.toBeInTheDocument();
  });

  it("downloads the file that was made, and says when the server does not send it", async () => {
    const createObjectURL = vi.fn((_blob: Blob) => "blob:document");
    Object.defineProperty(URL, "createObjectURL", { configurable: true, value: createObjectURL });
    let sent = true;
    const { requests } = renderRecords(officer(), recordRoute(givenId), recordWorld([givenRecord({ document: documentOf("Succeeded") })]), (request) =>
      request.url.endsWith(`/reports/executions/${executionId}/download`) ? new Response("%PDF", { status: sent ? 200 : 409 }) : undefined,
    );
    const shown = await part();

    fireEvent.click(shown.getByRole("button", { name: "Advice document (PDF)" }));
    await waitFor(() => expect(createObjectURL).toHaveBeenCalledOnce());
    expect(shown.queryByText("Download not available.")).not.toBeInTheDocument();
    expect(shown.queryByText("The customer can no longer download it.")).not.toBeInTheDocument();

    sent = false;
    fireEvent.click(shown.getByRole("button", { name: "Advice document (PDF)" }));
    expect(await shown.findByText("Download not available.")).toBeInTheDocument();
    expect(createObjectURL).toHaveBeenCalledOnce();
    expect(requestsTo(requests, "GET", `/reports/executions/${executionId}/download`)).toHaveLength(2);
  });

  it("has the document made and reads the record again", async () => {
    const world = recordWorld([givenRecord({ document: null })]);
    const { requests } = renderRecords(admin(), recordRoute(givenId), world, (request) => {
      if (request.method !== "POST") {
        return undefined;
      }
      world.records = [givenRecord({ document: documentOf("Queued") })];
      return json({ id: executionId }, 202);
    });

    fireEvent.click((await part()).getByRole("button", { name: "Make the document" }));

    expect(await screen.findByText("Being made")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Make the document" })).not.toBeInTheDocument();
    const [sent] = requestsTo(requests, "POST", makePath);
    expect(await sent.text()).toBe("");
    expect(requestsTo(requests, "GET", `${recordsPath}/${givenId}`)).toHaveLength(2);
  });

  it("shows a refusal at the button and reads the record again", async () => {
    const refusal = "The advice document is not available to this firm.";
    const { requests } = renderRecords(adviser(), recordRoute(givenId), recordWorld([givenRecord({ document: null })]), (request) =>
      request.method === "POST" ? problem(400, { title: "Validation", errors: { Status: [refusal] } }) : undefined,
    );

    fireEvent.click((await part()).getByRole("button", { name: "Make the document" }));

    expect(await (await part()).findByText(refusal)).toBeInTheDocument();
    await waitFor(() => expect(requestsTo(requests, "GET", `${recordsPath}/${givenId}`)).toHaveLength(2));
    expect((await part()).getByRole("button", { name: "Make the document" })).toBeEnabled();
  });

  it.each([
    { document: documentOf("Succeeded"), words: ["Advice document (PDF)", "The customer can no longer download it."] },
    { document: documentOf("Failed"), words: ["Could not be made"] },
    { document: null, words: [none] },
  ])("shows a withdrawn record $words, and never the button", async ({ document, words }) => {
    renderRecords(adviser(), recordRoute(withdrawnRecordId), recordWorld([{ ...withdrawnRecord(), document }]));

    const shown = await part();
    for (const text of words) {
      expect(shown.getByText(text)).toBeInTheDocument();
    }
    expect(shown.queryByRole("button", { name: "Make the document" })).not.toBeInTheDocument();
  });

  it("shows no line on a record in preparation", async () => {
    renderRecords(adviser(), recordRoute(openId), recordWorld([openRecord()]));

    expect(await screen.findByRole("heading", { name: "Nature and scope" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Document" })).not.toBeInTheDocument();
  });
});
