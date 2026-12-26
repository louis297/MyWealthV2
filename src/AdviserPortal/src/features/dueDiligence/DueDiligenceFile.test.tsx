import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { CurrentUser } from "@/features/session/sessionSlice";
import { admin, adviserMe, approved, customerId, evidence, renderDueDiligence, world, type World } from "@/test/dueDiligence";
import { endedOnboarding, harbour, harbourId, kauri } from "@/test/reliance";
import { feeUser, json, problem, stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

// adviser-portal-due-diligence-file "The due diligence file" (DF6 to DF9).

const tabPath = `/customers/${customerId}/due-diligence`;
const filePath = `/api/users/customers/${customerId}/due-diligence/file`;
const exportsPath = `${filePath}/exports`;

function pdf() {
  return new Response(new Uint8Array([37, 80, 68, 70]), { status: 200, headers: { "Content-Type": "application/pdf" } });
}

function renderTab(me: CurrentUser, w: World = world(), answer: () => Response | Promise<Response> = pdf) {
  stubBrowser(tabPath);
  return renderDueDiligence(me, tabPath, w, (request) => {
    const url = new URL(request.url);
    if (request.method === "POST" && url.pathname === filePath) {
      return answer() as Response;
    }
    if (request.method === "GET" && url.pathname === exportsPath) {
      return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
    }
    return undefined;
  });
}

async function fileSection() {
  return (await screen.findByRole("heading", { name: "Due diligence file" })).closest("section") as HTMLElement;
}

async function openDialog() {
  fireEvent.click(await within(await fileSection()).findByRole("button", { name: "Make the file" }));
  return screen.findByRole("dialog");
}

let created: Blob[];
let revoked: string[];
let clicked: { href: string; download: string }[];

beforeEach(() => {
  created = [];
  revoked = [];
  clicked = [];
  vi.stubGlobal("URL", Object.assign(URL, {
    createObjectURL: vi.fn((blob: Blob) => {
      created.push(blob);
      return `blob:file-${created.length}`;
    }),
    revokeObjectURL: vi.fn((url: string) => {
      revoked.push(url);
    }),
  }));
  vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(function (this: HTMLAnchorElement) {
    clicked.push({ href: this.getAttribute("href") ?? "", download: this.download });
  });
});

afterEach(() => {
  vi.restoreAllMocks();
});

describe("the section of the file (adviser-portal-due-diligence-file DF6)", () => {
  it("is shown to a holder of the compliance permissions, a ComplianceOfficer among them, with Make the file", async () => {
    for (const me of [admin(), feeUser({ role: "complianceOfficer", name: "Morgan Reid" })]) {
      const { unmount } = renderTab(me);
      expect(await within(await fileSection()).findByRole("button", { name: "Make the file" })).toBeInTheDocument();
      unmount();
    }
  });

  it("is shown to no other caller, who sends neither call", async () => {
    for (const me of [adviserMe(), admin({ compliancePermissions: false })]) {
      const { unmount, requests } = renderTab(me);
      await screen.findByRole("heading", { name: "Particulars" });
      expect(screen.queryByRole("heading", { name: "Due diligence file" })).not.toBeInTheDocument();
      expect(requests.some((request) => new URL(request.url).pathname.startsWith(filePath))).toBe(false);
      unmount();
    }
  });
});

describe("Make the file (adviser-portal-due-diligence-file DF7)", () => {
  it("asks for a reason and offers the copies, with its sentences", async () => {
    renderTab(admin());
    const dialog = await openDialog();

    expect(within(dialog).getByLabelText("Reason")).toHaveValue("");
    expect(within(dialog).getByText("For whom the file is made, or why.")).toBeInTheDocument();
    expect(within(dialog).getByLabelText("With the copies of the documents")).not.toBeChecked();
    expect(
      within(dialog).getByText(
        "The file holds everything your firm holds about this customer for due diligence: every submission, rating, hit, review, restriction and alert. It holds no suspicion record and no full document number.",
      ),
    ).toBeInTheDocument();
    expect(within(dialog).getByText("The platform keeps no file. It records that you made one, when and why.")).toBeInTheDocument();
    expect(within(dialog).queryByText(/Putting a copy in is recorded/)).not.toBeInTheDocument();
    fireEvent.click(within(dialog).getByLabelText("With the copies of the documents"));
    expect(
      within(dialog).getByText("The file is then an archive with each copy beside it. Putting a copy in is recorded as a read of that copy, with your name."),
    ).toBeInTheDocument();
  });

  it("sends the reason and the copies with fetch and no-store", async () => {
    const fetchCalls = () => vi.mocked(fetch).mock.calls.filter(([input]) => String(input instanceof Request ? input.url : input).endsWith("/due-diligence/file"));
    const { requests } = renderTab(admin());
    const dialog = await openDialog();
    fireEvent.change(within(dialog).getByLabelText("Reason"), { target: { value: "Sample data: notice of the supervisor." } });
    fireEvent.click(within(dialog).getByLabelText("With the copies of the documents"));
    fireEvent.click(within(dialog).getByRole("button", { name: "Make the file" }));

    await waitFor(() => expect(requests.filter((request) => request.method === "POST")).toHaveLength(1));
    const posted = requests.find((request) => request.method === "POST") as Request;
    expect(await posted.json()).toEqual({ copies: true, reason: "Sample data: notice of the supervisor." });
    const init = fetchCalls()[0][1] as RequestInit;
    expect(init.cache).toBe("no-store");
    expect(new Headers(init.headers).get("X-MyWealth-Request")).toBe("1");
  });

  it("says that the site holds no copies, in the place of the checkbox, and sends copies false", async () => {
    const off = evidence();
    off.upload = { ...off.upload, enabled: false };
    const { requests } = renderTab(admin(), world({ evidence: off }));
    const dialog = await openDialog();

    expect(within(dialog).getByText("This site holds no copies of documents.")).toBeInTheDocument();
    expect(within(dialog).queryByLabelText("With the copies of the documents")).not.toBeInTheDocument();
    fireEvent.change(within(dialog).getByLabelText("Reason"), { target: { value: "Sample data." } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Make the file" }));
    await waitFor(() => expect(requests.filter((request) => request.method === "POST")).toHaveLength(1));
    expect((await (requests.find((request) => request.method === "POST") as Request).json()).copies).toBe(false);
    // The download ends in this test, not in the next one.
    await within(dialog).findByText(/^The file was made\./);
  });
});

describe("the download (adviser-portal-due-diligence-file DF8)", () => {
  it("saves the bytes under the name the portal sets, revokes the object URL and shows no file in the page", async () => {
    vi.setSystemTime(new Date("2027-06-03T03:12:00Z"));
    renderTab(admin());
    const dialog = await openDialog();
    fireEvent.change(within(dialog).getByLabelText("Reason"), { target: { value: "Sample data." } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Make the file" }));

    expect(
      await within(dialog).findByText(
        "The file was made. It is in your browser's downloads. It is now outside the platform: keep it and hand it on as your firm's rules say.",
      ),
    ).toBeInTheDocument();
    expect(clicked).toEqual([{ href: "blob:file-1", download: `due-diligence-file-${customerId}-20270603.pdf` }]);
    expect(created[0].type).toBe("application/pdf");
    expect(revoked).toEqual(["blob:file-1"]);
    expect(document.querySelector("iframe, embed, object")).toBeNull();
    vi.useRealTimers();
  });

  it("names an archive .zip by its content type", async () => {
    renderTab(admin(), world(), () => new Response(new Uint8Array([80, 75]), { status: 200, headers: { "Content-Type": "application/zip" } }));
    const dialog = await openDialog();
    fireEvent.change(within(dialog).getByLabelText("Reason"), { target: { value: "Sample data." } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Make the file" }));

    await waitFor(() => expect(clicked).toHaveLength(1));
    expect(clicked[0].download).toMatch(new RegExp(`^due-diligence-file-${customerId}-\\d{8}\\.zip$`));
  });
});

describe("the refusals and the wait (adviser-portal-due-diligence-file DF9)", () => {
  it("shows errors.Reason at its field and errors.Copies as the server's sentence", async () => {
    renderTab(admin(), world(), () =>
      problem(400, { title: "Bad Request", errors: { Reason: ["Give a reason."], Copies: ["The copies are too large for one archive. Make the file without copies."] } }),
    );
    const dialog = await openDialog();
    fireEvent.click(within(dialog).getByRole("button", { name: "Make the file" }));

    expect(await within(dialog).findByText("Give a reason.")).toBeInTheDocument();
    expect(within(dialog).getByText("The copies are too large for one archive. Make the file without copies.")).toBeInTheDocument();
    expect(clicked).toHaveLength(0);
  });

  it("says that the file was not made, with the detail, for any other failure", async () => {
    renderTab(admin(), world(), () => problem(500, { title: "Server error", detail: "Sample detail." }));
    const dialog = await openDialog();
    fireEvent.change(within(dialog).getByLabelText("Reason"), { target: { value: "Sample data." } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Make the file" }));

    expect(await within(dialog).findByText("The file was not made.")).toBeInTheDocument();
    expect(within(dialog).getByText("Sample detail.")).toBeInTheDocument();
  });

  it("disables its buttons and says that the file is being made while the call waits", async () => {
    let finish: (response: Response) => void = () => undefined;
    renderTab(admin(), world(), () => new Promise<Response>((resolve) => (finish = resolve)));
    const dialog = await openDialog();
    fireEvent.change(within(dialog).getByLabelText("Reason"), { target: { value: "Sample data." } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Make the file" }));

    expect(await within(dialog).findByText("Making the file…")).toBeInTheDocument();
    for (const button of within(dialog).getAllByRole("button").filter((item) => item.textContent !== "Close")) {
      expect(button).toBeDisabled();
    }
    finish(pdf());
    await waitFor(() => expect(clicked).toHaveLength(1));
  });
});

describe("the files made (adviser-portal-due-diligence-file DF10)", () => {
  const whole = {
    id: "f11e0000-0000-0000-0000-000000000001",
    form: "Whole",
    arrangement: null,
    requestedOn: null,
    madeBy: { id: "x", name: "Taylor Admin" },
    madeAt: "2027-06-03T03:12:00Z",
    reason: "Sample data: notice of the supervisor.",
    copies: true,
    copiesIncluded: 2,
    copiesMissing: 1,
  };
  const reliance = {
    ...whole,
    id: "f11e0000-0000-0000-0000-000000000002",
    form: "Reliance",
    arrangement: { id: "9c1b0000-0000-0000-0000-000000000001", firmName: "Harbour Trustees Limited" },
    requestedOn: "2027-05-04",
    madeBy: { id: "y", name: "Morgan Reid" },
    madeAt: "2027-05-05T02:40:00Z",
    reason: "Sample data: Harbour Trustees asked.",
    copies: false,
    copiesIncluded: 0,
    copiesMissing: 0,
  };

  function renderMade(items: unknown[]) {
    stubBrowser(tabPath);
    return renderDueDiligence(admin(), tabPath, world(), (request) => {
      const url = new URL(request.url);
      if (request.method === "GET" && url.pathname === exportsPath) {
        return json({ items, page: 1, pageSize: 20, totalCount: items.length });
      }
      if (request.method === "POST" && url.pathname === filePath) {
        return pdf();
      }
      return undefined;
    });
  }

  it("lists the files made with their columns, a reliance file with the firm and the day it asked", async () => {
    renderMade([whole, reliance]);
    const section = await fileSection();
    const table = await within(section).findByRole("table");

    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual(["Made", "File", "Reason", "Copies"]);
    const rows = within(table).getAllByRole("row").slice(1);
    expect(rows[0]).toHaveTextContent("2027-06-03 15:12Taylor AdminThe whole fileSample data: notice of the supervisor.2 copies1 could not be read");
    expect(rows[1]).toHaveTextContent(
      "2027-05-05 14:40Morgan ReidFor another firm: Harbour Trustees Limitedasked for on 2027-05-04Sample data: Harbour Trustees asked.Without copies",
    );
    expect(within(section).getByText("A row says that the platform made a file. It does not say that the file was received.")).toBeInTheDocument();
  });

  it("says when no file was made, and reads the list again after a file is made", async () => {
    const { requests } = renderMade([]);
    const section = await fileSection();
    expect(await within(section).findByText("No file was made for this customer.")).toBeInTheDocument();

    const reads = () => requests.filter((request) => new URL(request.url).pathname === exportsPath).length;
    const before = reads();
    const dialog = await openDialog();
    fireEvent.change(within(dialog).getByLabelText("Reason"), { target: { value: "Sample data." } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Make the file" }));
    fireEvent.click(await within(dialog).findByRole("button", { name: "Done" }));
    await waitFor(() => expect(reads()).toBeGreaterThan(before));
  });
});

describe("what stays in the browser of a file and of an end (adviser-portal-due-diligence-file DF12)", () => {
  it("keeps no reason, note or bytes of a file in storage, the address, a cookie, the title or the cache of reads", async () => {
    const title = document.title;
    const reason = "Sample data: a reason that must not stay.";
    const { router, store } = renderTab(admin());
    const dialog = await openDialog();
    fireEvent.change(within(dialog).getByLabelText("Reason"), { target: { value: reason } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Make the file" }));
    await within(dialog).findByRole("button", { name: "Done" });
    fireEvent.click(within(dialog).getByRole("button", { name: "Done" }));

    const kept = [
      ...Object.keys(localStorage).map((key) => `${key}=${localStorage.getItem(key)}`),
      ...Object.keys(sessionStorage).map((key) => `${key}=${sessionStorage.getItem(key)}`),
      document.cookie,
      `${router.state.location.pathname}${router.state.location.search}${router.state.location.hash}`,
      JSON.stringify(store.getState()),
      document.title,
    ].join("\n");
    expect(kept).not.toContain(reason);
    expect(kept).not.toContain("%PDF");
    expect(document.title).toBe(title);
  });
});

const reliancePath = `/api/users/customers/${customerId}/due-diligence/reliance-file`;
const holds =
  "The file holds what your firm held to identify this customer when it approved the record: the particulars of each party, the level, and each verification with its documents. It holds no rating, hit, alert or note, nothing about the customer's accounts, and no name of a person of your firm.";
const sendsToNobody =
  "The platform sends the file to nobody. Whether the customer was told that their information goes to the other firm is for your firm to settle before you make it.";

function renderReliance(me: CurrentUser, w: World, answer: () => Response | Promise<Response> = pdf) {
  stubBrowser(tabPath);
  return renderDueDiligence(me, tabPath, w, (request) => {
    const url = new URL(request.url);
    if (request.method === "POST" && url.pathname === reliancePath) {
      return answer() as Response;
    }
    if (request.method === "GET" && url.pathname === exportsPath) {
      return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
    }
    return undefined;
  });
}

const approvedWithOutward = () => world({ record: approved(), arrangements: [kauri(), harbour(), endedOnboarding()] });

async function openRelianceDialog() {
  fireEvent.click(await within(await fileSection()).findByRole("button", { name: "Make a file for another firm" }));
  return screen.findByRole("dialog");
}

describe("Make a file for another firm (adviser-portal-due-diligence-reliance RL12)", () => {
  it("is a second button of the section for a holder, with the outward arrangements in force to choose and its sentences", async () => {
    const { requests } = renderReliance(admin(), approvedWithOutward());
    const dialog = await openRelianceDialog();

    expect(within(dialog).getByText(holds)).toBeInTheDocument();
    expect(within(dialog).getByText(sendsToNobody)).toBeInTheDocument();
    expect(within(dialog).getByLabelText("Reason")).toHaveValue("");
    expect(within(dialog).getByLabelText("The other firm asked on")).toHaveValue("");
    expect(within(dialog).getByLabelText("With the copies of the documents")).not.toBeChecked();
    expect(within(dialog).queryByText(/Putting a copy in is recorded/)).not.toBeInTheDocument();
    fireEvent.click(within(dialog).getByLabelText("With the copies of the documents"));
    expect(
      within(dialog).getByText("The file is then an archive with each copy beside it. Putting a copy in is recorded as a read of that copy, with your name."),
    ).toBeInTheDocument();
    fireEvent.click(within(dialog).getByLabelText("For"));
    const options = await screen.findAllByRole("option");
    expect(options.map((option) => option.textContent)).toEqual(["Harbour Trustees Limited"]);
    const read = requests.find((request) => new URL(request.url).pathname === "/api/reliance-arrangements")!;
    const params = new URL(read.url).searchParams;
    expect(params.get("direction")).toBe("Outward");
    expect(params.get("status")).toBe("InForce");
    expect(params.get("pageSize")).toBe("100");
  });

  it("sends the arrangement, the copies, the day asked and the reason, saves the bytes as a reliance file, and reads the files made again", async () => {
    vi.setSystemTime(new Date("2027-05-05T02:40:00Z"));
    const { requests } = renderReliance(admin(), approvedWithOutward());
    const dialog = await openRelianceDialog();
    fireEvent.click(within(dialog).getByLabelText("For"));
    const option = await screen.findByRole("option", { name: "Harbour Trustees Limited" });
    fireEvent.pointerDown(option, { pointerType: "mouse", button: 0 });
    fireEvent.click(option);
    fireEvent.change(within(dialog).getByLabelText("Reason"), { target: { value: "Harbour Trustees asked for the verification records." } });
    fireEvent.change(within(dialog).getByLabelText("The other firm asked on"), { target: { value: "2027-05-04" } });
    const exportReads = () => requests.filter((request) => new URL(request.url).pathname === exportsPath).length;
    fireEvent.click(within(dialog).getByRole("button", { name: "Make the file" }));

    await waitFor(() => expect(clicked).toHaveLength(1));
    const posted = requests.find((request) => request.method === "POST") as Request;
    expect(new URL(posted.url).pathname).toBe(reliancePath);
    expect(await posted.json()).toEqual({
      arrangement: harbourId,
      copies: false,
      requestedOn: "2027-05-04",
      reason: "Harbour Trustees asked for the verification records.",
    });
    expect(clicked[0].download).toBe(`reliance-file-${customerId}-20270505.pdf`);
    expect(revoked).toEqual(["blob:file-1"]);
    vi.useRealTimers();
    const before = exportReads();
    fireEvent.click(await within(dialog).findByRole("button", { name: "Done" }));
    await waitFor(() => expect(exportReads()).toBeGreaterThan(before));
  });

  it("sends no day as null, and names an archive .zip", async () => {
    const { requests } = renderReliance(admin(), approvedWithOutward(), () =>
      new Response(new Uint8Array([80, 75]), { status: 200, headers: { "Content-Type": "application/zip" } }),
    );
    const dialog = await openRelianceDialog();
    fireEvent.click(within(dialog).getByLabelText("For"));
    const option = await screen.findByRole("option", { name: "Harbour Trustees Limited" });
    fireEvent.pointerDown(option, { pointerType: "mouse", button: 0 });
    fireEvent.click(option);
    fireEvent.change(within(dialog).getByLabelText("Reason"), { target: { value: "Sample data." } });
    fireEvent.click(within(dialog).getByLabelText("With the copies of the documents"));
    fireEvent.click(within(dialog).getByRole("button", { name: "Make the file" }));

    await waitFor(() => expect(clicked).toHaveLength(1));
    expect(await (requests.find((request) => request.method === "POST") as Request).json()).toEqual({
      arrangement: harbourId,
      copies: true,
      requestedOn: null,
      reason: "Sample data.",
    });
    expect(clicked[0].download).toMatch(new RegExp(`^reliance-file-${customerId}-\\d{8}\\.zip$`));
  });

  it("shows a 400 at its field and errors.Status as the server's sentence", async () => {
    renderReliance(admin(), approvedWithOutward(), () =>
      problem(400, { title: "Bad Request", errors: { Arrangement: ["Choose an outward arrangement in force."], Status: ["The record is not approved."] } }),
    );
    const dialog = await openRelianceDialog();
    fireEvent.click(within(dialog).getByRole("button", { name: "Make the file" }));

    expect(await within(dialog).findByText("Choose an outward arrangement in force.")).toBeInTheDocument();
    expect(within(dialog).getByText("The record is not approved.")).toBeInTheDocument();
    expect(clicked).toHaveLength(0);
  });

  it("says in the place of the button that the record is not approved", async () => {
    const { requests } = renderReliance(admin(), world({ arrangements: [harbour()] }));

    expect(
      await within(await fileSection()).findByText("A file for another firm is made for a customer whose due diligence record is approved."),
    ).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Make a file for another firm" })).not.toBeInTheDocument();
    expect(within(await fileSection()).getByRole("button", { name: "Make the file" })).toBeInTheDocument();
    expect(requests.some((request) => new URL(request.url).pathname === "/api/reliance-arrangements")).toBe(false);
  });

  it("says in the place of the button that the firm has no outward arrangement in force", async () => {
    renderReliance(admin(), world({ record: approved(), arrangements: [kauri(), endedOnboarding()] }));

    expect(await within(await fileSection()).findByText("Your firm has no arrangement in force under which another firm relies on it.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Make a file for another firm" })).not.toBeInTheDocument();
  });

  it("is shown to no caller without the compliance permissions", async () => {
    renderReliance(adviserMe(), approvedWithOutward());

    await screen.findByRole("heading", { name: "Particulars" });
    expect(screen.queryByRole("button", { name: "Make a file for another firm" })).not.toBeInTheDocument();
    expect(screen.queryByText(/A file for another firm/)).not.toBeInTheDocument();
  });
});

describe("what stays in the browser of a reliance file (adviser-portal-due-diligence-reliance RL15)", () => {
  it("keeps no reason or bytes of the file in storage, the address, a cookie, the title or the cache of reads", async () => {
    const title = document.title;
    const reason = "Sample data: a reason of a reliance file that must not stay.";
    const { router, store } = renderReliance(admin(), approvedWithOutward());
    const dialog = await openRelianceDialog();
    fireEvent.click(within(dialog).getByLabelText("For"));
    const option = await screen.findByRole("option", { name: "Harbour Trustees Limited" });
    fireEvent.pointerDown(option, { pointerType: "mouse", button: 0 });
    fireEvent.click(option);
    fireEvent.change(within(dialog).getByLabelText("Reason"), { target: { value: reason } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Make the file" }));
    fireEvent.click(await within(dialog).findByRole("button", { name: "Done" }));

    const kept = [
      ...Object.keys(localStorage).map((key) => `${key}=${localStorage.getItem(key)}`),
      ...Object.keys(sessionStorage).map((key) => `${key}=${sessionStorage.getItem(key)}`),
      document.cookie,
      `${router.state.location.pathname}${router.state.location.search}${router.state.location.hash}`,
      JSON.stringify(store.getState()),
      document.title,
    ].join("\n");
    expect(kept).not.toContain(reason);
    expect(kept).not.toContain("%PDF");
    expect(document.title).toBe(title);
  });
});
