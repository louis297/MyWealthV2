import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { admin, advicePath, disclosuresPath } from "@/test/advice";
import {
  adviserStatementPath,
  alexId,
  allGiven,
  disclosureLine,
  disclosureWorld,
  firstLineId,
  renderDisclosure,
} from "@/test/disclosure";
import { chooseOption } from "@/test/chooseOption";
import { problem, requestsTo, stubBrowser } from "@/test/fees";

/** adviser-portal-due-diligence "What stays in the browser", for the disclosure (adviser-portal-disclosure DS32). */
describe("what stays in the browser of the disclosure pages (adviser-portal-disclosure DS32)", () => {
  const consoleCalls: unknown[][] = [];

  beforeEach(() => {
    stubBrowser(advicePath);
    localStorage.clear();
    consoleCalls.length = 0;
    for (const method of ["log", "info", "warn", "error", "debug"] as const) {
      vi.spyOn(console, method).mockImplementation((...args: unknown[]) => {
        consoleCalls.push(args);
      });
    }
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  /** Everything the browser holds after a page: the storages, the cookies, the address and the console. */
  function keptBy(router: { state: { location: { pathname: string; search: string; hash: string; state: unknown } } }) {
    const { pathname, search, hash, state } = router.state.location;
    return [
      ...Object.keys(localStorage).map((key) => `${key}=${localStorage.getItem(key)}`),
      ...Object.keys(sessionStorage).map((key) => `${key}=${sessionStorage.getItem(key)}`),
      document.cookie,
      `${pathname}${search}${hash}`,
      JSON.stringify(state),
      JSON.stringify(consoleCalls),
    ].join("\n");
  }

  it("keeps no event of an Adviser and no note in storage, an address, a cookie, the console or the title", async () => {
    const title = document.title;
    const typed = {
      event: "A ruling about their brother's loan.",
      note: "Went through it at their kitchen table.",
      acknowledgement: "Said so at the school gate.",
      withdrawal: "Recorded for her cousin by mistake.",
    };
    const readEvent = "A finding read from the server.";
    const readNote = "A note read from the server.";
    const adviser = { ...allGiven().adviser, reliability: readEvent };
    const { router } = renderDisclosure(
      admin(),
      `/advisers/${alexId}/statement/new`,
      disclosureWorld({ disclosures: allGiven({ adviser }), line: disclosureLine({ note: readNote }) }),
      (request) => (request.method === "GET" ? undefined : problem(400, { title: "Validation", errors: { Other: ["Refused."] } })),
    );

    fireEvent.change(await screen.findByLabelText("Reliability events"), { target: { value: typed.event } });
    fireEvent.click(within(screen.getByRole("group", { name: /change the statement materially/ })).getByRole("radio", { name: "Yes" }));
    fireEvent.click(screen.getByRole("button", { name: "Save" }));
    await screen.findByText("Refused.");
    let kept = keptBy(router);

    await router.navigate(`${advicePath}/disclosure/new`);
    fireEvent.change(await screen.findByLabelText("Note"), { target: { value: typed.note } });
    await chooseOption("How", "Email");
    fireEvent.click(within(screen.getByRole("group", { name: "Was it given in writing?" })).getByRole("radio", { name: "Yes" }));
    fireEvent.click(screen.getByRole("checkbox", { name: "Fees" }));
    fireEvent.click(screen.getByRole("button", { name: "Record" }));
    await screen.findByText("Refused.");
    kept += keptBy(router);

    await router.navigate(`${advicePath}/disclosure/${firstLineId}`);
    fireEvent.click(await screen.findByRole("button", { name: "Record the acknowledgement" }));
    const acknowledgement = within(await screen.findByRole("dialog"));
    fireEvent.change(acknowledgement.getByLabelText("Note"), { target: { value: typed.acknowledgement } });
    fireEvent.click(acknowledgement.getByRole("button", { name: "Record" }));
    await acknowledgement.findByText("Refused.");
    fireEvent.click(acknowledgement.getByRole("button", { name: "Cancel" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    // What was typed in a dialog is gone with it.
    fireEvent.click(screen.getByRole("button", { name: "Record the acknowledgement" }));
    expect(within(await screen.findByRole("dialog")).getByLabelText("Note")).toHaveValue("");
    fireEvent.click(screen.getByRole("button", { name: "Cancel" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());

    fireEvent.click(screen.getByRole("button", { name: "Withdraw" }));
    const withdrawal = within(await screen.findByRole("dialog"));
    fireEvent.change(withdrawal.getByLabelText("Note"), { target: { value: typed.withdrawal } });
    fireEvent.click(withdrawal.getByRole("button", { name: "Withdraw" }));
    await withdrawal.findByText("Refused.");
    kept += keptBy(router);

    for (const value of [...Object.values(typed), readEvent, readNote]) {
      expect(kept).not.toContain(value);
    }
    expect(document.title).toBe(title);
  });

  it("keeps nothing that was typed when the form of a line is left", async () => {
    const { router } = renderDisclosure(admin(), `${advicePath}/disclosure/new`);

    fireEvent.change(await screen.findByLabelText("Note"), { target: { value: "Typed." } });
    fireEvent.click(screen.getByRole("checkbox", { name: "Fees" }));
    fireEvent.click(screen.getByRole("link", { name: "Cancel" }));
    await waitFor(() => expect(router.state.location.pathname).toBe(`${advicePath}/disclosure`));
    await router.navigate(`${advicePath}/disclosure/new`);

    expect(await screen.findByLabelText("Note")).toHaveValue("");
    expect(screen.getByRole("checkbox", { name: "Fees" })).not.toBeChecked();
  });

  it("reads the disclosure of a Customer, a line and the statement about an Adviser again on the next visit (DB5)", async () => {
    const { router, requests } = renderDisclosure(admin(), `${advicePath}/disclosure`);

    await screen.findByRole("heading", { name: "Disclosure lines" });
    await router.navigate(`${advicePath}/disclosure/${firstLineId}`);
    await screen.findByRole("heading", { name: "Disclosure of 2026-12-23" });
    await router.navigate(`${advicePath}/disclosure`);
    await waitFor(() => expect(requestsTo(requests, "GET", disclosuresPath)).toHaveLength(2));
    await router.navigate(`${advicePath}/disclosure/${firstLineId}`);
    await waitFor(() => expect(requestsTo(requests, "GET", `${disclosuresPath}/${firstLineId}`)).toHaveLength(2));

    await router.navigate(`/advisers/${alexId}`);
    await screen.findByRole("heading", { name: "Adviser statement" });
    await router.navigate(advicePath);
    await screen.findByRole("heading", { name: "Disclosure" });
    await router.navigate(`/advisers/${alexId}`);
    await waitFor(() => expect(requestsTo(requests, "GET", adviserStatementPath)).toHaveLength(2));
  });
});
