import { configureStore } from "@reduxjs/toolkit";
import { render, screen } from "@testing-library/react";
import { Provider } from "react-redux";
import { createMemoryRouter, RouterProvider } from "react-router";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { AdvisersListPage } from "@/features/advisers/AdvisersListPage";
import { sessionSlice, setCurrentUser, type CurrentUser } from "@/features/session/sessionSlice";
import { api } from "@/shared/api/api";
import { filterBar } from "@/test/fieldWidths";

const startLogin = vi.fn();

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return {
    ...actual,
    startLogin: () => startLogin(),
  };
});

const adviser = {
  id: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
  tenantId: "22222222-2222-2222-2222-222222222222",
  name: "Sam Reed",
  email: "sam@north.example",
  status: "active",
  rowVersion: "AAAA",
  created: "2026-09-14T00:00:00+00:00",
};

function user(): CurrentUser {
  return {
    id: "11111111-1111-1111-1111-111111111111",
    name: "Pat Admin",
    email: "pat@north.example",
    role: "tenantAdmin",
    status: "active",
    tenantId: adviser.tenantId,
    tenantCode: "north-advisory",
    adviserId: null,
    rowVersion: "AAAA",
  };
}

describe("AdvisersListPage", () => {
  beforeEach(() => {
    startLogin.mockReset();
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  it("has its search standard in the filter bar (adviser-portal-control-widths CW3)", async () => {
    const store = configureStore({
      reducer: { session: sessionSlice.reducer, [api.reducerPath]: api.reducer },
      middleware: (getDefault) => getDefault().concat(api.middleware),
    });
    store.dispatch(setCurrentUser(user()));
    vi.mocked(fetch).mockResolvedValue(
      new Response(JSON.stringify({ items: [adviser], page: 1, pageSize: 20, totalCount: 1 }), {
        status: 200,
        headers: { "Content-Type": "application/json" },
      }),
    );
    const router = createMemoryRouter([{ path: "/advisers", element: <AdvisersListPage /> }], { initialEntries: ["/advisers"] });
    render(
      <Provider store={store}>
        <RouterProvider router={router} />
      </Provider>,
    );

    expect(await screen.findByText("Sam Reed")).toBeInTheDocument();
    expect(filterBar(document.body)).toEqual({ wrapped: [], notStandard: {} });
  });
  it("lists advisers without an assigned-customer count", async () => {
    const store = configureStore({
      reducer: {
        session: sessionSlice.reducer,
        [api.reducerPath]: api.reducer,
      },
      middleware: (getDefault) => getDefault().concat(api.middleware),
    });
    store.dispatch(setCurrentUser(user()));
    vi.mocked(fetch).mockResolvedValue(
      new Response(
        JSON.stringify({ items: [adviser], page: 1, pageSize: 20, totalCount: 1 }),
        { status: 200, headers: { "Content-Type": "application/json" } },
      ),
    );

    const router = createMemoryRouter(
      [
        { path: "/advisers", element: <AdvisersListPage /> },
        { path: "/advisers/new", element: <p>new adviser</p> },
      ],
      { initialEntries: ["/advisers"] },
    );

    render(
      <Provider store={store}>
        <RouterProvider router={router} />
      </Provider>,
    );

    expect(await screen.findByText("Sam Reed")).toBeInTheDocument();
    expect(screen.getByText("sam@north.example")).toBeInTheDocument();
    expect(screen.getByText("2026-09-14")).toBeInTheDocument();
    expect(screen.queryByText(/assigned/i)).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "New adviser" })).toHaveAttribute("href", "/advisers/new");
    expect(screen.getByRole("link", { name: "Sam Reed" })).toHaveAttribute("href", `/advisers/${adviser.id}`);
  });

  it("shows the status of each adviser as a status badge with its tone (adviser-portal-page-pass PP2)", async () => {
    const store = configureStore({
      reducer: {
        session: sessionSlice.reducer,
        [api.reducerPath]: api.reducer,
      },
      middleware: (getDefault) => getDefault().concat(api.middleware),
    });
    store.dispatch(setCurrentUser(user()));
    vi.mocked(fetch).mockResolvedValue(
      new Response(
        JSON.stringify({ items: [adviser, { ...adviser, id: "a2", name: "Riley Pending", status: "pendingActivation" }, { ...adviser, id: "a3", name: "Casey Off", status: "disabled" }], page: 1, pageSize: 20, totalCount: 3 }),
        { status: 200, headers: { "Content-Type": "application/json" } },
      ),
    );

    const router = createMemoryRouter(
      [
        { path: "/advisers", element: <AdvisersListPage /> },
        { path: "/advisers/new", element: <p>new adviser</p> },
      ],
      { initialEntries: ["/advisers"] },
    );

    render(
      <Provider store={store}>
        <RouterProvider router={router} />
      </Provider>,
    );

    expect(await screen.findByText("active")).toHaveAttribute("data-tone", "done");
    expect(screen.getByText("pendingActivation")).toHaveAttribute("data-tone", "progress");
    expect(screen.getByText("disabled")).toHaveAttribute("data-tone", "neutral");
  });
});
