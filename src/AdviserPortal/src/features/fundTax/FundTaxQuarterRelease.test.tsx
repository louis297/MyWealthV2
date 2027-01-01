import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser, json, problem } from "@/test/fees";
import { attributedReads, heldQuarter, quarter, quarterCall, quarterId, readyQuarter, release, renderTax, T } from "@/test/fundTax";
import { F, noContent, page, requestsOf, sentTo } from "@/test/managedFunds";

const path = `${T}/quarters/${quarterId}`;
const releaseCall = `${quarterCall}/release`;
const render = (answers: Record<string, unknown> = {}, me = feeUser()) =>
  renderTax(path, { ...attributedReads, [quarterCall]: heldQuarter(), [`${quarterCall}/lines`]: page([]), ...answers }, me);
const button = () => screen.findByRole("button", { name: "Release" });
const isReady = () => screen.findByText(/^This quarter is ready\./);

async function openDialog() {
  fireEvent.click(await button());
  return screen.findByRole("dialog");
}
async function send(reason: string) {
  const dialog = await openDialog();
  fireEvent.change(within(dialog).getByLabelText("Reason"), { target: { value: reason } });
  fireEvent.click(within(dialog).getByRole("button", { name: "Release" }));
  return dialog;
}

describe("Release of a held quarter (adviser-portal-fund-tax FT14)", () => {
  it("asks for a reason, names the days that are not complete and says what a release does", async () => {
    const { requests } = render();

    const dialog = await openDialog();
    expect(dialog).toHaveTextContent("Days that are not complete: 2027-12-29, 2027-12-30");
    for (const words of [
      "The quarter is applied as it was worked out, when the valuation run next deals a pricing day of the fund. Units are cancelled and issued on figures that leave something out.",
      "The platform states no amount for what is missing. A release cannot be taken back.",
    ]) {
      expect(within(dialog).getByText(words)).toBeInTheDocument();
    }
    expect(within(dialog).getByLabelText("Reason")).toHaveAttribute("maxlength", "500");

    fireEvent.click(within(dialog).getByRole("button", { name: "Release" }));
    expect(within(dialog).getByText("Give a reason.")).toBeInTheDocument();
    expect(requestsOf(requests, "POST", releaseCall)).toHaveLength(0);
  });

  it("sends the reason and the rowVersion", async () => {
    const { requests } = render({ [`POST ${releaseCall}`]: noContent });

    await send("  Released as worked out. ");
    await waitFor(() => expect(requestsOf(requests, "POST", releaseCall)).toHaveLength(1));
    expect(await sentTo(requests, "POST", releaseCall)).toEqual({ reason: "Released as worked out.", rowVersion: "AAAQ" });
  });

  it("shows a 400 in the dialog, at the reason and over the buttons", async () => {
    render({ [`POST ${releaseCall}`]: () => problem(400, { errors: { Reason: ["Reason is too long."], "": ["This quarter is not held."] } }) });

    const dialog = await send("Why");
    expect(await within(dialog).findByText("This quarter is not held.")).toBeInTheDocument();
    expect(within(dialog).getByText("Reason is too long.")).toBeInTheDocument();
  });

  it("reads the quarter again after a 409 and says that another person changed it", async () => {
    let read = 0;
    const { requests } = render({
      [quarterCall]: () => json(read++ === 0 ? heldQuarter() : readyQuarter({ release, incompleteDays: ["2027-12-30"] })),
      [`POST ${releaseCall}`]: () => problem(409, { code: "stale_row_version" }),
    });

    await send("Why");
    expect(await isReady()).toBeInTheDocument();
    expect(screen.getByText("Another person changed this quarter. It is below as it is now.")).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(requestsOf(requests, "GET", quarterCall)).toHaveLength(2);
  });

  it.each([
    ["a ready quarter", readyQuarter(), feeUser()],
    ["an applied quarter", quarter({ allowed: ["MakeExitNotices"] }), feeUser()],
    ["a ComplianceOfficer, whose read names it too", heldQuarter(), officer()],
  ])("is not offered for %s", async (_case, item, me) => {
    render({ [quarterCall]: item }, me);

    await screen.findByRole("heading", { level: 2, name: "Payment" });
    const main = screen.getByRole("heading", { level: 2, name: "Quarter 3 of tax year 2028" }).closest("section") as HTMLElement;
    expect(within(main).queryAllByRole("button")).toEqual([]);
  });
});

describe("After a release (adviser-portal-fund-tax FT15)", () => {
  it("shows the quarter as ready with its release, and reads the fund again", async () => {
    let released = false;
    const { requests } = render({
      [quarterCall]: () => json(released ? readyQuarter({ complete: false, incompleteDays: ["2027-12-29", "2027-12-30"], release }) : heldQuarter()),
      [`POST ${releaseCall}`]: () => {
        released = true;
        return noContent();
      },
    });

    await send("Released as worked out.");
    expect(await isReady()).toBeInTheDocument();
    expect(screen.getByText(/^Released by Robin Admin, /)).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Release" })).not.toBeInTheDocument();
    await waitFor(() => expect(requestsOf(requests, "GET", F)).toHaveLength(2));
  });

  it("says no more that another person changed the quarter", async () => {
    let posts = 0;
    render({
      [quarterCall]: () => json(posts < 2 ? heldQuarter() : readyQuarter({ release })),
      [`POST ${releaseCall}`]: () => (posts++ === 0 ? problem(409, { code: "stale_row_version" }) : noContent()),
    });

    await send("Why");
    expect(await screen.findByText(/^Another person changed this quarter\./)).toBeInTheDocument();
    await send("Why");
    expect(await isReady()).toBeInTheDocument();
    expect(screen.queryByText(/^Another person changed this quarter\./)).not.toBeInTheDocument();
  });
});
