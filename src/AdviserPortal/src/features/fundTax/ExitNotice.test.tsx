import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser, json, problem } from "@/test/fees";
import {
  attributedReads, exitedLine, heldQuarter, quarter, quarterCall, quarterId, readyQuarter, renderTax, returnCall, returnFigures, T, taxLine, withNotice,
} from "@/test/fundTax";
import { noContent, page, requestsOf } from "@/test/managedFunds";

const path = `${T}/quarters/${quarterId}`;
const linesCall = `${quarterCall}/lines`;
const noticesCall = `${quarterCall}/exit-notices`;
const waits = "text-status-attention-foreground";
const applied = (overrides: Record<string, unknown> = {}) => quarter({ allowed: ["MakeExitNotices"], ...overrides });
const noneExited = { ...quarter().totals, exited: 0 };
const render = (lines: unknown[], answers: Record<string, unknown> = {}, me = feeUser()) =>
  renderTax(path, { ...attributedReads, [quarterCall]: applied(), [linesCall]: page(lines), [returnCall]: returnFigures(), ...answers }, me);
const table = () => screen.findByRole("table", { name: "Lines" });
const outcomes = async () => within(await table()).getAllByRole("row").slice(1).map((row) => row.querySelectorAll("td")[6]);
const overTheLines =
  "A Fund Exit Notice is made for a unit holder who left when the quarter is applied. It is on the line, and in no list of reports. The platform stores it and sends it to nobody.";

const left = "Left the fund: no tax for the quarter";

describe("The exit notice of a tax line (adviser-portal-fund-tax-statements TS19, TS20)", () => {
  afterEach(() => void vi.restoreAllMocks());

  it("stands under the outcome, in the words of its status", async () => {
    render([
      exitedLine({ id: "l-1", ...withNotice("Succeeded") }), exitedLine({ id: "l-2", ...withNotice("Queued") }), exitedLine({ id: "l-3", ...withNotice("Running") }),
      exitedLine({ id: "l-4", ...withNotice("Failed") }), exitedLine({ id: "l-5" }), taxLine(),
    ]);

    const cells = await outcomes();
    expect(cells.map((cell) => cell.textContent)).toEqual([
      `${left}Exit notice`, `${left}The exit notice is being made.`, `${left}The exit notice is being made.`, `${left}The exit notice could not be made.Make again`, left,
      "Units issued for a tax credit40.3071 issued",
    ]);
    expect(within(cells[3]).getByText("The exit notice could not be made.")).toHaveClass(waits);
  });

  it("downloads as a trade document does", async () => {
    const clicked: string[] = [];
    vi.stubGlobal("URL", Object.assign(URL, { createObjectURL: vi.fn(() => "blob:notice"), revokeObjectURL: vi.fn() }));
    vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(function (this: HTMLAnchorElement) {
      clicked.push(this.getAttribute("href") ?? "");
    });
    const { requests } = render([exitedLine(withNotice("Succeeded"))], { "/reports/executions/x-Succeeded/download": () => new Response("pdf") });

    fireEvent.click(within(await table()).getByRole("button", { name: "Exit notice" }));
    await waitFor(() => expect(clicked).toEqual(["blob:notice"]));
    expect(requestsOf(requests, "GET", "/reports/executions/x-Succeeded/download")).toHaveLength(1);
  });

  it("is made again by a TenantAdmin when it failed, and the lines are read again", async () => {
    let status = "Failed";
    const { requests } = render([], {
      [linesCall]: () => json({ items: [exitedLine(withNotice(status))], page: 1, pageSize: 20, totalCount: 1 }),
      "POST /reports/executions/x-Failed/retry": () => {
        status = "Queued";
        return json({ id: "x-Queued" }, 202);
      },
    });

    fireEvent.click(within(await table()).getByRole("button", { name: "Make again" }));
    expect(await screen.findByText("The exit notice is being made.")).toBeInTheDocument();
    expect(requestsOf(requests, "POST", "/reports/executions/x-Failed/retry")).toHaveLength(1);
  });

  it("says at the button why it is not made again", async () => {
    render([exitedLine(withNotice("Failed"))], {
      "POST /reports/executions/x-Failed/retry": () => problem(400, { errors: { Status: ["Only a failed execution can be retried."] } }),
    });

    const [cell] = await outcomes();
    fireEvent.click(within(cell).getByRole("button", { name: "Make again" }));
    expect(await within(cell).findByText("Only a failed execution can be retried.")).toBeInTheDocument();
  });

  it("is words only for a ComplianceOfficer, who has no right to the file", async () => {
    render([exitedLine({ id: "l-1", ...withNotice("Succeeded") }), exitedLine({ id: "l-4", ...withNotice("Failed") })], {}, officer());

    const cells = await outcomes();
    expect(cells.map((cell) => cell.textContent)).toEqual([`${left}Exit notice made`, `${left}The exit notice could not be made.`]);
    expect(cells.flatMap((cell) => within(cell).queryAllByRole("button"))).toEqual([]);
  });
});

describe("Make exit notices (adviser-portal-fund-tax-statements TS21)", () => {
  const button = { name: "Make exit notices" };

  it("asks once, sends no body, says what comes, and reads the lines again", async () => {
    const { requests } = render([exitedLine()], { [`POST ${noticesCall}`]: noContent });

    await table();
    expect(screen.getByText(overTheLines)).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", button));
    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByText(
      "A Fund Exit Notice is made for each line of a unit holder who left that has no notice, or whose notice failed. A line that has one gets no second one. The platform stores the notices and sends none.",
    )).toBeInTheDocument();
    expect(requestsOf(requests, "POST", noticesCall)).toEqual([]);
    fireEvent.click(within(dialog).getByRole("button", button));
    expect(await screen.findByText(
      "Asked for. A notice shows on its line when it is made. None is made while the Fund Exit Notice is not granted to the firm.",
    )).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    const [sent, ...more] = requestsOf(requests, "POST", noticesCall);
    expect([await sent.clone().text(), more]).toEqual(["", []]);
    await waitFor(() => expect(requestsOf(requests, "GET", linesCall)).toHaveLength(2));
  });

  it("shows a refusal in the dialog", async () => {
    render([exitedLine()], { [`POST ${noticesCall}`]: () => problem(400, { errors: { "": ["This quarter is not applied."] } }) });

    await table();
    fireEvent.click(screen.getByRole("button", button));
    const dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", button));
    expect(await within(dialog).findByText("This quarter is not applied.")).toBeInTheDocument();
    expect(screen.queryByText(/^Asked for\./)).not.toBeInTheDocument();
  });

  it.each([
    ["a quarter that nobody left", applied({ totals: noneExited }), feeUser(), false],
    ["a quarter that does not allow it", applied({ allowed: [] }), feeUser(), true],
    ["a ComplianceOfficer", applied(), officer(), true],
    ["a quarter that is ready", readyQuarter(), feeUser(), false],
    ["a quarter that is held", heldQuarter(), feeUser(), false],
  ])("is not offered for %s", async (_case, item, me, says) => {
    render([exitedLine()], { [quarterCall]: item }, me);

    await table();
    expect(screen.queryByRole("button", button)).not.toBeInTheDocument();
    expect(screen.queryAllByText(overTheLines)).toHaveLength(says ? 1 : 0);
  });
});
