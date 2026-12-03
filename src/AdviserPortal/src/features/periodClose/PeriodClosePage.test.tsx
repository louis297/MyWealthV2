import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { PeriodClosePage } from "@/features/periodClose/PeriodClosePage";
import { feeUser, json, problem, renderFees, requestsTo, stubBrowser, type Handler } from "@/test/fees";
import { formActions, notStandard } from "@/test/fieldWidths";

const tenantPath = "/tenants/by-code/north-advisory";

function tenant(closedThrough: string | null) {
  return {
    id: "22222222-2222-2222-2222-222222222222",
    name: "North Advisory",
    code: "north-advisory",
    reportingCurrency: "NZD",
    allowedCustodyModes: ["External", "Custodial"],
    clientMoneyCurrencies: [],
    isActive: true,
    rowVersion: "AAAA",
    created: "2026-09-14T00:00:00+00:00",
    closedThrough,
  };
}

/** A Tenant whose close date a POST moves, as the server does, an empty list of changes and no External account. */
function server(initial: string | null, answerPost?: Handler): Handler {
  let closedThrough = initial;
  return async (request) => {
    const path = new URL(request.url).pathname;
    if (path === `/api${tenantPath}` && request.method === "GET") {
      return json(tenant(closedThrough));
    }
    if (path === "/api/period-close/changes" && request.method === "POST") {
      const answer = answerPost ? await answerPost(request.clone()) : undefined;
      if (answer) {
        return answer;
      }
      const body = (await request.json()) as { closedThrough: string | null };
      closedThrough = body.closedThrough;
      return json({ id: "99999999-9999-9999-9999-999999999999" }, 201);
    }
    if (path === "/api/period-close/changes" && request.method === "GET") {
      return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
    }
    // A firm with no External account: no stored-through date (adviser-portal-closed-day-valuations SD10).
    if (path === "/api/accounts" && request.method === "GET") {
      return json({ items: [], page: 1, pageSize: 100, totalCount: 0 });
    }
    return undefined;
  };
}

function renderPage(handler: Handler) {
  return renderFees(feeUser(), [{ path: "/period-close", element: <PeriodClosePage /> }], "/period-close", handler);
}

function typeDate(value: string) {
  fireEvent.change(screen.getByLabelText("Close through"), { target: { value } });
}

function typeNote(label: string, value: string) {
  fireEvent.change(screen.getByLabelText(label), { target: { value } });
}

describe("PeriodClosePage", () => {
  beforeEach(() => {
    stubBrowser("/period-close");
    // The last final day is 2026-04-08 on 10 April 2026 (period-close R7).
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-04-10T03:00:00Z"));
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it("shows that no period is closed (CL2)", async () => {
    renderPage(server(null));

    expect(await screen.findByText("No period is closed.")).toBeInTheDocument();
  });

  it("shows the close date and the first open instant in local time (CL2)", async () => {
    renderPage(server("2026-03-31"));

    expect(await screen.findByText("Closed through 2026-03-31 UTC.")).toBeInTheDocument();
    expect(
      screen.getByText("No transaction can be entered or reversed with a booked time before 2026-04-01 13:00."),
    ).toBeInTheDocument();
  });

  it("reads the Tenant item when it opens (CL15)", async () => {
    const { requests } = renderPage(server(null));

    await screen.findByText("No period is closed.");
    expect(requestsTo(requests, "GET", tenantPath)).toHaveLength(1);
    expect(requests.every((request) => new URL(request.url).pathname.startsWith("/api/"))).toBe(true);
  });

  it("links the sentence under the form to the Ledger check and reads no check (ledger check LC16)", async () => {
    const { requests } = renderPage(server(null));
    await screen.findByText("No period is closed.");

    const sentence = screen.getByText(/^Closing does not check the ledger\./);
    expect(sentence.textContent).toBe(
      "Closing does not check the ledger. Run the ledger check first: a holding with a fault in a closed period cannot be corrected until the close date is moved back.",
    );
    expect(within(sentence).getByRole("link", { name: "Run the ledger check" })).toHaveAttribute("href", "/ledger-check");
    expect(screen.queryByText(/platform team/)).not.toBeInTheDocument();
    expect(requests.some((request) => new URL(request.url).pathname.includes("ledger-check"))).toBe(false);
  });

  it("offers the last final day as the latest date and shows the line of a close (CL3)", async () => {
    renderPage(server(null));
    await screen.findByText("No period is closed.");

    expect(screen.getByLabelText("Close through")).toHaveAttribute("max", "2026-04-08");
    expect(screen.getByText(/Dates are UTC days\. The latest day you can close is 2026-04-08/)).toBeInTheDocument();
    expect(screen.getByText(/Closing does not check the ledger\./)).toBeInTheDocument();
    typeDate("2026-03-31");

    expect(screen.getByText("Closes everything booked before 2026-04-01 13:00.")).toBeInTheDocument();
    expect(screen.getByLabelText("Note (optional)")).toBeInTheDocument();
  });

  it("shows the line of a reopening for an earlier date, and asks why (CL3)", async () => {
    renderPage(server("2026-03-31"));
    await screen.findByText("Closed through 2026-03-31 UTC.");
    typeDate("2026-02-28");

    expect(
      screen.getByText(
        "Moves the close date back. Transactions booked from 2026-03-01 13:00 on can be entered and reversed again.",
      ),
    ).toBeInTheDocument();
    expect(screen.getByLabelText("Why (required)")).toBeInTheDocument();
    expect(screen.queryByLabelText("Note (optional)")).not.toBeInTheDocument();
  });

  it.each([
    ["the date is missing", null, null, "Close through", "Choose a date."],
    [
      "the date is later than the last final day",
      "2026-04-09",
      null,
      "Close through",
      "Choose 2026-04-08 or earlier. A day can be closed two days after it ends (UTC).",
    ],
    ["the date is the current one", "2026-03-31", null, "Close through", "The period is already closed through 2026-03-31."],
    ["a reopening has no note", "2026-02-28", "   ", "Why (required)", "Say why the close date moves back."],
    ["the note is too long", "2026-02-28", "x".repeat(201), "Why (required)", "The note can have at most 200 characters."],
  ])("does not open Review when %s (CL4)", async (_case, date, note, field, message) => {
    const { requests } = renderPage(server("2026-03-31"));
    await screen.findByText("Closed through 2026-03-31 UTC.");
    if (date) {
      typeDate(date);
    }
    if (note) {
      typeNote(field, note);
    }

    fireEvent.click(screen.getByRole("button", { name: "Review" }));

    expect(screen.getByLabelText(field)).toHaveAccessibleDescription(expect.stringContaining(message));
    expect(screen.queryByRole("button", { name: "Confirm" })).not.toBeInTheDocument();
    expect(requestsTo(requests, "POST", "/period-close/changes")).toHaveLength(0);
  });

  it("gives the date a short field and the note a full one, with Review and then Confirm and Edit a form-actions (adviser-portal-control-widths CW2, CW5)", async () => {
    renderPage(server(null));
    await screen.findByText("No period is closed.");

    expect(notStandard(document.body)).toEqual({ "Close through": "short", "Note (optional)": "full" });
    expect(formActions(document.body)).toEqual([["Review"]]);
    typeDate("2026-03-31");
    fireEvent.click(screen.getByRole("button", { name: "Review" }));

    expect(formActions(document.body)).toEqual([["Confirm", "Edit"]]);
  });
  it("reviews a close and posts it with a blank note as null and no Idempotency-Key (CL5)", async () => {
    let release: () => void = () => {};
    const held = new Promise<void>((resolve) => {
      release = resolve;
    });
    const { requests } = renderPage(
      server(null, async () => {
        await held;
        return undefined;
      }),
    );
    await screen.findByText("No period is closed.");
    typeDate("2026-03-31");
    typeNote("Note (optional)", "   ");

    fireEvent.click(screen.getByRole("button", { name: "Review" }));
    expect(
      screen.getByText(
        "Close through 2026-03-31 UTC. No transaction can then be entered or reversed with a booked time before 2026-04-01 13:00. The change is recorded with your name.",
      ),
    ).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Confirm" }));

    await waitFor(() => expect(screen.getByRole("button", { name: "Confirm" })).toBeDisabled());
    release();
    await waitFor(() => expect(requestsTo(requests, "POST", "/period-close/changes")).toHaveLength(1));
    const [post] = requestsTo(requests, "POST", "/period-close/changes");
    expect(await post.json()).toEqual({ closedThrough: "2026-03-31", note: null });
    expect(post.headers.has("Idempotency-Key")).toBe(false);
  });

  it("reviews a reopening and posts its note (CL5)", async () => {
    const { requests } = renderPage(server("2026-03-31"));
    await screen.findByText("Closed through 2026-03-31 UTC.");
    typeDate("2026-02-28");
    typeNote("Why (required)", "  Sale of 20 March has the wrong quantity ");

    fireEvent.click(screen.getByRole("button", { name: "Review" }));
    expect(
      screen.getByText(
        "Move the close date back from 2026-03-31 UTC to 2026-02-28 UTC. Transactions booked from 2026-03-01 13:00 on can be entered and reversed again. The change is recorded with your name and your note.",
      ),
    ).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Confirm" }));

    await waitFor(() => expect(requestsTo(requests, "POST", "/period-close/changes")).toHaveLength(1));
    const [post] = requestsTo(requests, "POST", "/period-close/changes");
    expect(await post.json()).toEqual({ closedThrough: "2026-02-28", note: "Sale of 20 March has the wrong quantity" });
  });

  it("reads the Tenant item again after a close, clears the form and says so (CL6)", async () => {
    const { requests } = renderPage(server(null));
    await screen.findByText("No period is closed.");
    typeDate("2026-03-31");
    fireEvent.click(screen.getByRole("button", { name: "Review" }));
    fireEvent.click(screen.getByRole("button", { name: "Confirm" }));

    await waitFor(() => expect(screen.getAllByText("Closed through 2026-03-31 UTC.")).toHaveLength(2));
    expect(requestsTo(requests, "GET", tenantPath)).toHaveLength(2);
    expect(screen.getByLabelText("Close through")).toHaveValue("");
    expect(screen.getByRole("button", { name: "Review" })).toBeInTheDocument();
  });

  it("shows the new date after a reopening (CL6)", async () => {
    renderPage(server("2026-03-31"));
    await screen.findByText("Closed through 2026-03-31 UTC.");
    typeDate("2026-02-28");
    typeNote("Why (required)", "Wrong quantity");
    fireEvent.click(screen.getByRole("button", { name: "Review" }));
    fireEvent.click(screen.getByRole("button", { name: "Confirm" }));

    expect(await screen.findByText("The close date is now 2026-02-28 UTC.")).toBeInTheDocument();
    expect(await screen.findByText("Closed through 2026-02-28 UTC.")).toBeInTheDocument();
    expect(screen.getByLabelText("Note (optional)")).toHaveValue("");
  });

  it.each([
    ["ClosedThrough", "Close through", "closedThrough must be a date no later than 2026-04-08."],
    ["Note", "Note (optional)", "note must be 1 to 200 characters."],
  ])("shows a 400 under %s and keeps the form as typed (CL7)", async (key, field, message) => {
    renderPage(server(null, () => problem(400, { errors: { [key]: [message] } })));
    await screen.findByText("No period is closed.");
    typeDate("2026-03-31");
    typeNote("Note (optional)", "Year end");
    fireEvent.click(screen.getByRole("button", { name: "Review" }));
    fireEvent.click(screen.getByRole("button", { name: "Confirm" }));

    await waitFor(() =>
      expect(screen.getByLabelText(field)).toHaveAccessibleDescription(expect.stringContaining(message)),
    );
    expect(screen.getByLabelText("Close through")).toHaveValue("2026-03-31");
    expect(screen.getByLabelText("Note (optional)")).toHaveValue("Year end");
  });

  it("shows the firm administrator sentence on a 403 (CL7)", async () => {
    renderPage(server(null, () => problem(403, { title: "Forbidden" })));
    await screen.findByText("No period is closed.");
    typeDate("2026-03-31");
    fireEvent.click(screen.getByRole("button", { name: "Review" }));
    fireEvent.click(screen.getByRole("button", { name: "Confirm" }));

    expect(await screen.findByText("Only a firm administrator can change the close date.")).toBeInTheDocument();
  });

  it("offers no removal when no period is closed (CL8)", async () => {
    renderPage(server(null));
    await screen.findByText("No period is closed.");

    expect(screen.queryByRole("button", { name: "Remove the close date" })).not.toBeInTheDocument();
  });

  it("removes the close date with a required note (CL8)", async () => {
    const { requests } = renderPage(server("2026-03-31"));
    await screen.findByText("Closed through 2026-03-31 UTC.");

    fireEvent.click(screen.getByRole("button", { name: "Remove the close date" }));
    const dialog = await screen.findByRole("dialog");
    expect(dialog).toHaveTextContent("Remove the close date?");
    expect(dialog).toHaveTextContent(
      "Every period is open again: a transaction of any date can be entered and reversed. The change is recorded with your name and your note.",
    );
    fireEvent.click(screen.getByRole("button", { name: "Confirm" }));
    expect(requestsTo(requests, "POST", "/period-close/changes")).toHaveLength(0);

    fireEvent.change(screen.getByLabelText("Why"), { target: { value: "Opening the year again" } });
    fireEvent.click(screen.getByRole("button", { name: "Confirm" }));

    expect(await screen.findByText("The close date was removed.")).toBeInTheDocument();
    const [post] = requestsTo(requests, "POST", "/period-close/changes");
    expect(await post.json()).toEqual({ closedThrough: null, note: "Opening the year again" });
    expect(await screen.findByText("No period is closed.")).toBeInTheDocument();
    expect(requestsTo(requests, "GET", tenantPath)).toHaveLength(2);
  });

  describe("the list of changes (CL9)", () => {
    const reopen = {
      id: "aaaaaaaa-0000-0000-0000-000000000002",
      kind: "Reopen",
      closedThroughBefore: "2026-03-31",
      closedThroughAfter: "2026-02-28",
      note: "Sale of 20 March has the wrong quantity",
      changedBy: { id: "11111111-1111-1111-1111-111111111111", name: "Tina Admin" },
      changedAt: "2026-04-20T02:14:09Z",
    };
    const close = {
      id: "aaaaaaaa-0000-0000-0000-000000000001",
      kind: "Close",
      closedThroughBefore: null,
      closedThroughAfter: "2026-03-31",
      note: null,
      changedBy: { id: "11111111-1111-1111-1111-111111111111", name: "Tina Admin" },
      changedAt: "2026-04-03T21:05:00Z",
    };

    function withChanges(totalCount: number, items: unknown[], base: Handler): Handler {
      return (request) => {
        const url = new URL(request.url);
        if (url.pathname === "/api/period-close/changes" && request.method === "GET") {
          const page = Number(url.searchParams.get("page"));
          return json({ items: page === 1 ? items : [], page, pageSize: 20, totalCount });
        }
        return base(request);
      };
    }

    function listRequests(requests: Request[]) {
      return requestsTo(requests, "GET", "/period-close/changes").map((request) => new URL(request.url).search);
    }

    it("says the close date has never been changed", async () => {
      renderPage(server(null));

      expect(await screen.findByText("The close date has never been changed.")).toBeInTheDocument();
    });

    it("lists the changes as the server orders them, 20 to a page", async () => {
      const { requests } = renderPage(withChanges(2, [reopen, close], server("2026-02-28")));

      const table = await screen.findByRole("table", { name: "Changes" });
      const rows = within(table).getAllByRole("row");
      expect(within(rows[0]).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
        "Changed",
        "Change",
        "From",
        "To",
        "Note",
        "By",
      ]);
      expect(within(rows[1]).getAllByRole("cell").map((cell) => cell.textContent)).toEqual([
        "2026-04-20 14:14",
        "Reopening",
        "2026-03-31 UTC",
        "2026-02-28 UTC",
        "Sale of 20 March has the wrong quantity",
        "Tina Admin",
      ]);
      expect(within(rows[2]).getAllByRole("cell").map((cell) => cell.textContent)).toEqual([
        "2026-04-04 10:05",
        "Close",
        "None",
        "2026-03-31 UTC",
        "—",
        "Tina Admin",
      ]);
      expect(listRequests(requests)).toEqual(["?page=1&pageSize=20"]);
      expect(screen.queryByRole("button", { name: "Next" })).not.toBeInTheDocument();
    });

    it("pages when there is more than one page, and reloads from the first page after a change (CL6)", async () => {
      const { requests } = renderPage(withChanges(25, [reopen, close], server("2026-02-28")));
      await screen.findByRole("table", { name: "Changes" });

      fireEvent.click(screen.getByRole("button", { name: "Next" }));
      await waitFor(() => expect(listRequests(requests)).toContain("?page=2&pageSize=20"));
      typeDate("2026-03-31");
      fireEvent.click(screen.getByRole("button", { name: "Review" }));
      fireEvent.click(screen.getByRole("button", { name: "Confirm" }));

      await screen.findByText("Closed through 2026-03-31 UTC.", { selector: "[data-slot=alert-description]" });
      await waitFor(() => expect(listRequests(requests).filter((search) => search === "?page=1&pageSize=20")).toHaveLength(2));
      expect(await screen.findByText("Sale of 20 March has the wrong quantity")).toBeInTheDocument();
    });
  });
});
