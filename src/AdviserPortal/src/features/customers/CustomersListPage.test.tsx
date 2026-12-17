import { configureStore } from "@reduxjs/toolkit";
import { fireEvent, render, screen, within } from "@testing-library/react";
import { Provider } from "react-redux";
import { createMemoryRouter, RouterProvider } from "react-router";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { CustomersListPage } from "@/features/customers/CustomersListPage";
import { sessionSlice, setCurrentUser, type CurrentUser } from "@/features/session/sessionSlice";
import { api } from "@/shared/api/api";
import { chooseOption } from "@/test/chooseOption";
import { filterBar } from "@/test/fieldWidths";

const startLogin = vi.fn();

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return {
    ...actual,
    startLogin: () => startLogin(),
  };
});

const adviserId = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";
const customerId = "cccccccccccccccc-cccc-cccc-cccc-cccccccccccc";

const customer = {
  id: customerId,
  tenantId: "22222222-2222-2222-2222-222222222222",
  adviserId,
  name: "Jordan Lee",
  email: "jordan@north.example",
  status: "active",
  rowVersion: "AAAA",
  created: "2026-09-14T00:00:00+00:00",
  dueDiligence: { status: "None", change: null, since: null, reviewDue: false },
  restricted: false,
};

const adviser = {
  id: adviserId,
  tenantId: customer.tenantId,
  name: "Sam Reed",
  email: "sam@north.example",
  status: "active",
  rowVersion: "AAAA",
  created: "2026-09-14T00:00:00+00:00",
};

function user(overrides: Partial<CurrentUser> = {}): CurrentUser {
  return {
    id: "11111111-1111-1111-1111-111111111111",
    name: "Pat Admin",
    email: "pat@north.example",
    role: "tenantAdmin",
    status: "active",
    tenantId: customer.tenantId,
    tenantCode: "north-advisory",
    adviserId: null,
    rowVersion: "AAAA",
    ...overrides,
  };
}

function requestedUrls(fetchMock: ReturnType<typeof vi.mocked<typeof fetch>>) {
  return fetchMock.mock.calls.map(([input]) => {
    if (typeof input === "string") {
      return input;
    }
    if (input instanceof Request) {
      return input.url;
    }
    return String(input);
  });
}

function renderList(me: CurrentUser, path = "/customers", customers: unknown[] = [customer]) {
  const store = configureStore({
    reducer: {
      session: sessionSlice.reducer,
      [api.reducerPath]: api.reducer,
    },
    middleware: (getDefault) => getDefault().concat(api.middleware),
  });
  store.dispatch(setCurrentUser(me));

  const fetchMock = vi.mocked(fetch);
  fetchMock.mockImplementation(async (input) => {
    const url = typeof input === "string" ? input : input instanceof Request ? input.url : String(input);
    if (url.includes("/users/advisers")) {
      return new Response(
        JSON.stringify({ items: [adviser], page: 1, pageSize: 100, totalCount: 1 }),
        { status: 200, headers: { "Content-Type": "application/json" } },
      );
    }
    if (url.includes("/users/customers")) {
      return new Response(
        JSON.stringify({ items: customers, page: 1, pageSize: 20, totalCount: customers.length }),
        { status: 200, headers: { "Content-Type": "application/json" } },
      );
    }
    return new Response("", { status: 404 });
  });

  const router = createMemoryRouter(
    [
      { path: "/customers", element: <CustomersListPage /> },
      { path: "/customers/new", element: <p>new customer</p> },
      { path: "/customers/:id", element: <p>customer detail</p> },
    ],
    { initialEntries: [path] },
  );

  render(
    <Provider store={store}>
      <RouterProvider router={router} />
    </Provider>,
  );

  return { fetchMock, router };
}

function customersUrl(fetchMock: ReturnType<typeof vi.mocked<typeof fetch>>) {
  const urls = requestedUrls(fetchMock).filter((url) => url.includes("/users/customers"));
  return new URL(urls[urls.length - 1]);
}

describe("CustomersListPage", () => {
  beforeEach(() => {
    startLogin.mockReset();
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  it("joins adviser names from GET /users/advisers for TenantAdmin", async () => {
    const { fetchMock } = renderList(user());

    expect(await screen.findByText("Jordan Lee")).toBeInTheDocument();
    expect(screen.getByText("jordan@north.example")).toBeInTheDocument();
    expect(screen.getAllByText("Sam Reed").length).toBeGreaterThan(0);
    expect(screen.getByText("2026-09-14")).toBeInTheDocument();
    expect(screen.queryByText(adviserId)).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Jordan Lee" })).toHaveAttribute(
      "href",
      `/customers/${customerId}`,
    );
    expect(screen.getByRole("link", { name: "New customer" })).toHaveAttribute("href", "/customers/new");

    const urls = requestedUrls(fetchMock);
    expect(urls.some((url) => url.includes("/users/customers"))).toBe(true);
    expect(urls.some((url) => url.includes("/users/advisers"))).toBe(true);
  });

  it("does not request /users/advisers for an Adviser caller", async () => {
    const { fetchMock } = renderList(
      user({
        role: "adviser",
        name: "Sam Reed",
        id: adviserId,
        adviserId: null,
      }),
    );

    expect(await screen.findByText("Jordan Lee")).toBeInTheDocument();
    expect(screen.getByText("Sam Reed")).toBeInTheDocument();
    expect(screen.queryByLabelText("Adviser")).not.toBeInTheDocument();

    const urls = requestedUrls(fetchMock);
    expect(urls.some((url) => url.includes("/users/advisers"))).toBe(false);
  });

  it("has its filters standard and in the filter bar (adviser-portal-control-widths CW3)", async () => {
    renderList(user());

    await screen.findByText("Jordan Lee");
    expect(filterBar(document.body)).toEqual({ wrapped: [], notStandard: {} });
  });
  it("reads list filters from the URL for TenantAdmin", async () => {
    const { fetchMock } = renderList(
      user(),
      `/customers?search=jordan&enabledOnly=true&adviserId=${adviserId}&page=2`,
    );

    await screen.findByText("Jordan Lee");

    const customersUrl = requestedUrls(fetchMock).find((url) => url.includes("/users/customers"));
    expect(customersUrl).toBeTruthy();
    const parsed = new URL(customersUrl!);
    expect(parsed.searchParams.get("search")).toBe("jordan");
    expect(parsed.searchParams.get("enabledOnly")).toBe("true");
    expect(parsed.searchParams.get("adviserId")).toBe(adviserId);
    expect(parsed.searchParams.get("page")).toBe("2");
    expect(parsed.searchParams.get("pageSize")).toBe("20");
  });

  it("shows the status of each customer as a status badge with its tone (adviser-portal-page-pass PP2)", async () => {
    renderList(user(), "/customers", [
      customer,
      { ...customer, id: "dddddddd-dddd-dddd-dddd-dddddddddddd", name: "Riley Shaw", status: "pendingActivation" },
      { ...customer, id: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee", name: "Casey Tran", status: "disabled" },
    ]);

    expect(await screen.findByText("active")).toHaveAttribute("data-tone", "done");
    expect(screen.getByText("pendingActivation")).toHaveAttribute("data-tone", "progress");
    expect(screen.getByText("disabled")).toHaveAttribute("data-tone", "neutral");
  });

  describe("due diligence (adviser-portal-due-diligence DD23, DD22)", () => {
    const approvedWithChange = {
      ...customer,
      id: "dddddddd-dddd-dddd-dddd-dddddddddddd",
      name: "Riley Shaw",
      dueDiligence: { status: "Approved", change: "Submitted", since: "2026-12-16T20:00:00Z", reviewDue: false },
    };
    const declined = {
      ...customer,
      id: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee",
      name: "Casey Tran",
      dueDiligence: { status: "Declined", change: null, since: "2026-12-15T01:00:00Z", reviewDue: false },
      restricted: true,
    };

    it("has the column Due diligence after Status, with the badges of the record and the day of since", async () => {
      renderList(user(), "/customers", [customer, approvedWithChange, declined]);

      await screen.findByText("Riley Shaw");
      const headers = screen.getAllByRole("columnheader").map((cell) => cell.textContent);
      expect(headers).toEqual(["Name", "Email", "Status", "Due diligence", "Adviser", "Created"]);

      const riley = screen.getByRole("row", { name: /Riley Shaw/ });
      expect(within(riley).getByText("Approved")).toHaveAttribute("data-tone", "done");
      expect(within(riley).getByText("Change waiting for a decision")).toHaveAttribute("data-tone", "attention");
      expect(within(riley).getByText("since 2026-12-17")).toBeInTheDocument();

      const casey = screen.getByRole("row", { name: /Casey Tran/ });
      expect(within(casey).getByText("Declined")).toHaveAttribute("data-tone", "failed");
      expect(within(casey).getByText("since 2026-12-15")).toBeInTheDocument();

      const jordan = screen.getByRole("row", { name: /Jordan Lee/ });
      expect(within(jordan).getByText("No record")).toHaveAttribute("data-tone", "neutral");
      expect(within(jordan).queryByText(/^since /)).not.toBeInTheDocument();
    });

    it("marks a restricted customer with the badge Restricted after the status badge", async () => {
      renderList(user(), "/customers", [customer, declined]);

      const casey = (await screen.findByText("Casey Tran")).closest("tr")!;
      const statusCell = within(casey).getByText("active").closest("td")!;
      const badges = Array.from(statusCell.querySelectorAll("[data-tone]")).map((badge) => badge.textContent);
      expect(badges).toEqual(["active", "Restricted"]);
      expect(within(statusCell).getByText("Restricted")).toHaveAttribute("data-tone", "attention");
      const jordan = screen.getByText("Jordan Lee").closest("tr")!;
      expect(within(jordan).queryByText("Restricted")).not.toBeInTheDocument();
    });

    it("reads the three filters from the address and sends them as the list has them", async () => {
      const { fetchMock } = renderList(user(), "/customers?dueDiligence=Submitted&notApproved=true&restricted=true");

      await screen.findByText("Jordan Lee");
      const sent = customersUrl(fetchMock).searchParams;
      expect(sent.get("dueDiligenceSubmissionStatus")).toBe("Submitted");
      expect(sent.get("dueDiligenceStatus")).toBe("None,InPreparation,Submitted,Declined");
      expect(sent.get("restricted")).toBe("true");
      expect(screen.getByLabelText("Not approved")).toBeChecked();
      expect(screen.getByLabelText("Restricted")).toBeChecked();
    });

    it("sends none of the three when the address has none, and reads an unknown value of the select as All", async () => {
      const { fetchMock } = renderList(user(), "/customers?dueDiligence=Discarded");

      await screen.findByText("Jordan Lee");
      const sent = customersUrl(fetchMock).searchParams;
      expect(sent.has("dueDiligenceSubmissionStatus")).toBe(false);
      expect(sent.has("dueDiligenceStatus")).toBe(false);
      expect(sent.has("restricted")).toBe(false);
    });

    it("offers the states in the select, keeps a choice in the address and opens page 1", async () => {
      const { fetchMock, router } = renderList(user(), "/customers?page=3");

      await screen.findByText("Jordan Lee");
      await chooseOption("Due diligence", "Waiting for a decision");

      await vi.waitFor(() => expect(router.state.location.search).toContain("dueDiligence=Submitted"));
      expect(new URLSearchParams(router.state.location.search).get("page")).toBe("1");
      await vi.waitFor(() =>
        expect(customersUrl(fetchMock).searchParams.get("dueDiligenceSubmissionStatus")).toBe("Submitted"),
      );

      fireEvent.click(screen.getByLabelText("Restricted"));
      await vi.waitFor(() => expect(router.state.location.search).toContain("restricted=true"));
      fireEvent.click(screen.getByLabelText("Not approved"));
      await vi.waitFor(() => expect(router.state.location.search).toContain("notApproved=true"));
    });

    it("names the six choices of the select", async () => {
      renderList(user());

      await screen.findByText("Jordan Lee");
      fireEvent.click(screen.getByLabelText("Due diligence"));
      const options = (await screen.findAllByRole("option")).map((option) => option.textContent);
      expect(options).toEqual(["All", "No record", "In preparation", "Waiting for a decision", "Declined", "Approved"]);
    });

    it("shows a sentence and Clear filters when no customer matches, and Clear filters empties the address", async () => {
      const { router } = renderList(user(), "/customers?dueDiligence=Declined&restricted=true", []);

      expect(await screen.findByText("No customer matches these filters.")).toBeInTheDocument();
      fireEvent.click(screen.getByRole("button", { name: "Clear filters" }));
      await vi.waitFor(() => expect(router.state.location.search).not.toContain("dueDiligence"));
      expect(router.state.location.search).not.toContain("restricted");
    });

    it("has the three filters standard in the filter bar, for an Adviser too", async () => {
      renderList(user({ role: "adviser", name: "Sam Reed", id: adviserId }));

      await screen.findByText("Jordan Lee");
      expect(screen.getByLabelText("Due diligence")).toBeInTheDocument();
      expect(screen.getByLabelText("Not approved")).toBeInTheDocument();
      expect(screen.getByLabelText("Restricted")).toBeInTheDocument();
      expect(filterBar(document.body)).toEqual({ wrapped: [], notStandard: {} });
    });
  });

  describe("due for review (adviser-portal-due-diligence-review RV4)", () => {
    const due = {
      ...customer,
      id: "ffffffff-ffff-ffff-ffff-ffffffffffff",
      name: "Robin Hale",
      dueDiligence: { status: "Approved", change: "Submitted", since: "2026-12-16T20:00:00Z", reviewDue: true },
    };

    it("shows the badge Due for review after the badges of the state, and none for an item that is not due", async () => {
      renderList(user(), "/customers", [customer, due]);

      const robin = (await screen.findByText("Robin Hale")).closest("tr")!;
      const cell = within(robin).getByText("Approved").closest("td")!;
      const badges = Array.from(cell.querySelectorAll("[data-tone]")).map((badge) => badge.textContent);
      expect(badges).toEqual(["Approved", "Change waiting for a decision", "Due for review"]);
      expect(within(cell).getByText("Due for review")).toHaveAttribute("data-tone", "attention");
      const jordan = screen.getByText("Jordan Lee").closest("tr")!;
      expect(within(jordan).queryByText("Due for review")).not.toBeInTheDocument();
    });

    it("reads the checkbox Due for review from the address and sends reviewDue=true with the other filters", async () => {
      const { fetchMock } = renderList(user(), "/customers?reviewDue=true&restricted=true");

      await screen.findByText("Jordan Lee");
      const sent = customersUrl(fetchMock).searchParams;
      expect(sent.get("reviewDue")).toBe("true");
      expect(sent.get("restricted")).toBe("true");
      expect(screen.getByLabelText("Due for review")).toBeChecked();
    });

    it("sends no reviewDue with the checkbox off", async () => {
      const { fetchMock } = renderList(user(), "/customers?reviewDue=false");

      await screen.findByText("Jordan Lee");
      expect(customersUrl(fetchMock).searchParams.has("reviewDue")).toBe(false);
      expect(screen.getByLabelText("Due for review")).not.toBeChecked();
    });

    it("keeps the checkbox in the address, opens page 1, and Clear filters removes it", async () => {
      const { fetchMock, router } = renderList(user({ role: "adviser", name: "Sam Reed", id: adviserId }), "/customers?page=2", []);

      await vi.waitFor(() => expect(customersUrl(fetchMock)).toBeTruthy());
      fireEvent.click(screen.getByLabelText("Due for review"));
      await vi.waitFor(() => expect(router.state.location.search).toContain("reviewDue=true"));
      expect(new URLSearchParams(router.state.location.search).get("page")).toBe("1");
      await vi.waitFor(() => expect(customersUrl(fetchMock).searchParams.get("reviewDue")).toBe("true"));

      fireEvent.click(await screen.findByRole("button", { name: "Clear filters" }));
      await vi.waitFor(() => expect(router.state.location.search).not.toContain("reviewDue"));
      expect(filterBar(document.body)).toEqual({ wrapped: [], notStandard: {} });
    });
  });
});
