import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser, problem, requestsTo } from "@/test/fees";
import {
  currentRelease, documentOf, pdf, Q, quarterFigures, quarterNotReady, releaseOf, renderQuarter, savedFiles, sectionOf, tableIn, updatedFund, withDocuments,
} from "@/test/fundUpdates";
import { F, fundId, noContent, requestsOf, sentTo } from "@/test/managedFunds";
import { formatInstant } from "@/shared/time/instant";

const released = releaseOf({ executionId: "e-1" });
const releasedAt = formatInstant(currentRelease().releasedAt);
const question = "Release this document as the fund update of the quarter to 2028-03-31?";
const readers =
  "Every adviser and every customer of your firm who is signed in can then read and download it, also one who holds no unit of the fund. The platform sends nothing and tells nobody. Making it public is your firm's step, outside the platform.";
const kept = `The document released on ${releasedAt} is kept in the history and is no longer read by others.`;
const notFinished = "The execution is not a finished Fund Update of this fund and quarter.";
const documents = withDocuments([documentOf("e-3", { status: "Failed" }), documentOf("e-2"), documentOf("e-1")]);
const buttonsOf = (row: HTMLElement) => within(row).queryAllByRole("button").map((button) => button.textContent);
const rows = async () => within(await screen.findByRole("table", { name: "Documents made" })).getAllByRole("row").slice(1);

afterEach(() => {
  vi.restoreAllMocks();
});

describe("Releasing a document (adviser-portal-fund-update UP19)", () => {
  it("is offered on each document that succeeded while none is released, also for a Closed fund", async () => {
    renderQuarter(quarterFigures(), { ...documents, [F]: updatedFund({ status: "Closed", isActive: false }) });

    expect((await rows()).map(buttonsOf)).toEqual([[], ["Download", "Release"], ["Download", "Release"]]);
  });

  it("is a replacement while a release is current, and is not offered on its document", async () => {
    renderQuarter(quarterFigures({ releases: [released] }), documents);

    expect((await rows()).map(buttonsOf)).toEqual([[], ["Download", "Release in its place"], ["Download"]]);
  });

  it("asks once, says who reads it and that nothing is sent, and then reads the quarter end and the documents again", async () => {
    let releases: unknown[] = [];
    const { requests } = renderQuarter(() => Response.json(quarterFigures({ releases })), {
      ...documents,
      [`POST ${Q}/release`]: () => {
        releases = [releaseOf({ executionId: "e-2" })];
        return noContent();
      },
    });

    fireEvent.click(within((await rows())[1]).getByRole("button", { name: "Release" }));
    const dialog = screen.getByRole("dialog", { name: question });
    expect(within(dialog).getByText(readers)).toBeInTheDocument();
    expect(dialog).not.toHaveTextContent(/Not stated|kept in the history/);
    expect(requestsOf(requests, "POST", `${Q}/release`)).toEqual([]);
    fireEvent.click(within(dialog).getByRole("button", { name: "Release" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(await sentTo(requests, "POST", `${Q}/release`)).toEqual({ executionId: "e-2" });
    expect(await screen.findByText(/^Released by Alex Admin/)).toBeInTheDocument();
    expect(requestsTo(requests, "GET", Q)).toHaveLength(2);
    expect(requestsTo(requests, "GET", "/reports/executions")).toHaveLength(2);
  });

  it("says what becomes of the document that is released now, and lists what a document lacks", async () => {
    const { requests } = renderQuarter(quarterFigures({ releases: [released], missing: ["SchemeName", "TargetMix"] }), { ...documents, [`POST ${Q}/release`]: noContent });

    fireEvent.click(await screen.findByRole("button", { name: "Release in its place" }));
    const dialog = screen.getByRole("dialog", { name: "Replace the released fund update?" });
    for (const words of [question, readers, kept, 'A document made now prints "Not stated" for:']) {
      expect(within(dialog).getByText(words)).toBeInTheDocument();
    }
    expect(within(dialog).getAllByRole("listitem").map((item) => item.textContent)).toEqual(["The name of the scheme", "The target investment mix of 2028-03-31"]);
    fireEvent.click(within(dialog).getByRole("button", { name: "Release in its place" }));
    await waitFor(async () => expect(await sentTo(requests, "POST", `${Q}/release`)).toEqual({ executionId: "e-2" }));
  });

  it("shows a refusal in the dialog, and reads the page again", async () => {
    const { requests } = renderQuarter(quarterFigures(), { ...documents, [`POST ${Q}/release`]: () => problem(400, { errors: { ExecutionId: [notFinished] } }) });

    fireEvent.click(within((await rows())[1]).getByRole("button", { name: "Release" }));
    fireEvent.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Release" }));
    expect(await within(screen.getByRole("dialog")).findByText(notFinished)).toBeInTheDocument();
    await waitFor(() => expect(requestsTo(requests, "GET", Q)).toHaveLength(2));
    await waitFor(() => expect(requestsTo(requests, "GET", "/reports/executions")).toHaveLength(2));
  });
});

describe("Withdrawing a release (adviser-portal-fund-update UP20)", () => {
  const withdraw = () => screen.findByRole("button", { name: "Withdraw" });
  const words = "Advisers and customers no longer read a fund update of this quarter. The release is kept in the history with your reason. The platform tells nobody.";

  it("needs a reason, sends it and reads the quarter end and the documents again", async () => {
    const { requests } = renderQuarter(quarterFigures({ releases: [released] }), { ...documents, [`POST ${Q}/withdraw`]: noContent });

    await rows();
    fireEvent.click(await withdraw());
    const dialog = screen.getByRole("dialog", { name: "Withdraw the fund update of the quarter to 2028-03-31?" });
    expect(within(dialog).getByText(words)).toBeInTheDocument();
    expect(within(dialog).getByLabelText("Reason")).toHaveAttribute("maxlength", "500");
    fireEvent.click(within(dialog).getByRole("button", { name: "Withdraw" }));
    expect(within(dialog).getByText("Enter a reason.")).toBeInTheDocument();
    expect(requestsOf(requests, "POST", `${Q}/withdraw`)).toEqual([]);
    fireEvent.change(within(dialog).getByLabelText("Reason"), { target: { value: " The description named the wrong objective. " } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Withdraw" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(await sentTo(requests, "POST", `${Q}/withdraw`)).toEqual({ reason: "The description named the wrong objective." });
    await waitFor(() => expect(requestsTo(requests, "GET", Q)).toHaveLength(2));
    await waitFor(() => expect(requestsTo(requests, "GET", "/reports/executions")).toHaveLength(2));
  });

  it.each([
    ["at the reason", { Reason: ["Reason must be 1 to 500 characters."] }],
    ["of a release that is gone", { "": ["No fund update of this quarter is released."] }],
  ])("shows a refusal %s in the dialog, and reads the page again", async (_case, errors) => {
    const { requests } = renderQuarter(quarterFigures({ releases: [released] }), { [`POST ${Q}/withdraw`]: () => problem(400, { errors }) });

    fireEvent.click(await withdraw());
    const dialog = screen.getByRole("dialog");
    fireEvent.change(within(dialog).getByLabelText("Reason"), { target: { value: "x" } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Withdraw" }));
    expect(await within(dialog).findByText(Object.values(errors)[0][0])).toBeInTheDocument();
    await waitFor(() => expect(requestsTo(requests, "GET", Q)).toHaveLength(2));
    expect(screen.getByRole("dialog")).toBeInTheDocument();
  });
});

describe("The release and its history (adviser-portal-fund-update UP21)", () => {
  const readByOthers = `Released by Alex Admin, ${releasedAt}. Advisers and customers of your firm read this document.`;
  const history = [
    releaseOf({ id: "r-3", executionId: "e-3" }),
    releaseOf({ id: "r-2", executionId: "e-2", current: false, replacedAt: "2028-04-05T01:00:00Z" }),
    releaseOf({
      id: "r-1", executionId: "e-1", current: false, withdrawn: { reason: "The description named the wrong objective.", by: { id: "u-2", name: "Bo Admin" }, at: "2028-04-04T01:00:00Z" },
    }),
  ];
  const states = [
    "Current", `Replaced ${formatInstant("2028-04-05T01:00:00Z")}`, `Withdrawn ${formatInstant("2028-04-04T01:00:00Z")} by Bo Admin: The description named the wrong objective.`,
  ];

  it.each([["a TenantAdmin", feeUser(), true], ["a ComplianceOfficer", officer(), false]])("shows %s the current release, with its document as others read it", async (_who, me, mayWithdraw) => {
    const saved = savedFiles();
    const { requests } = renderQuarter(quarterFigures({ releases: history }), { [`/dealing-funds/${fundId}/fund-updates/2028-03-31/download`]: pdf }, me);

    const release = await sectionOf("Release");
    expect(within(release).getByText(readByOthers)).toBeInTheDocument();
    expect(within(release).queryAllByRole("button", { name: "Withdraw" })).toHaveLength(mayWithdraw ? 1 : 0);
    fireEvent.click(within(release).getByRole("button", { name: "Download the released document" }));
    await waitFor(() => expect(saved).toEqual(["fund-update-EXBF-2028-03-31.pdf"]));
    expect(requestsTo(requests, "GET", `/dealing-funds/${fundId}/fund-updates/2028-03-31/download`)).toHaveLength(1);
  });

  it("says when the released document cannot be downloaded, and reads the quarter end again", async () => {
    const { requests } = renderQuarter(quarterFigures({ releases: history }), { [`/dealing-funds/${fundId}/fund-updates/2028-03-31/download`]: () => new Response("", { status: 404 }) });

    fireEvent.click(await screen.findByRole("button", { name: "Download the released document" }));
    expect(await screen.findByText("Download not available.")).toBeInTheDocument();
    await waitFor(() => expect(requestsTo(requests, "GET", Q)).toHaveLength(2));
  });

  it.each([["ready", quarterFigures()], ["not ready", quarterNotReady("NotDealt")]])("says that none is released, on a quarter end that is %s", async (_case, figures) => {
    renderQuarter(figures);

    const release = await sectionOf("Release");
    expect(within(release).getByText("No fund update of this quarter is released. Advisers and customers read none.")).toBeInTheDocument();
    expect(within(release).queryByRole("button")).not.toBeInTheDocument();
    const none = await sectionOf("History of the releases");
    expect(within(none).getByText("Nothing was released for this quarter end.")).toBeInTheDocument();
    expect(within(none).queryByRole("table")).not.toBeInTheDocument();
  });

  it("shows a TenantAdmin every release with its state and its document", async () => {
    const saved = savedFiles();
    const { requests } = renderQuarter(quarterFigures({ releases: history }), { "/reports/executions/e-1/download": pdf });

    const all = await sectionOf("History of the releases");
    expect(tableIn(all)).toEqual([["Released", "By", "State", ""], ...states.map((state) => [releasedAt, "Alex Admin", state, "Download"])]);
    expect(within(all).getByText("A release is never changed otherwise and never deleted.")).toBeInTheDocument();
    fireEvent.click(within(all).getAllByRole("button", { name: "Download" })[2]);
    await waitFor(() => expect(saved).toHaveLength(1));
    expect(requestsTo(requests, "GET", "/reports/executions/e-1/download")).toHaveLength(1);
  });

  it("shows a ComplianceOfficer the same with no document", async () => {
    renderQuarter(quarterFigures({ releases: history }), {}, officer());

    expect(tableIn(await sectionOf("History of the releases"))).toEqual([["Released", "By", "State"], ...states.map((state) => [releasedAt, "Alex Admin", state])]);
  });
});
