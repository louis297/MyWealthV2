import { configureStore } from "@reduxjs/toolkit";
import { fireEvent, render, screen } from "@testing-library/react";
import { Provider } from "react-redux";
import { createMemoryRouter, RouterProvider } from "react-router";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { CreateAdviserPage } from "@/features/advisers/CreateAdviserPage";
import { sessionSlice, setCurrentUser, type CurrentUser } from "@/features/session/sessionSlice";
import { api } from "@/shared/api/api";
import { formActions, notStandard } from "@/test/fieldWidths";

const startLogin = vi.fn();

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return {
    ...actual,
    startLogin: () => startLogin(),
  };
});

const adviserId = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";

function user(): CurrentUser {
  return {
    id: "11111111-1111-1111-1111-111111111111",
    name: "Pat Admin",
    email: "pat@north.example",
    role: "tenantAdmin",
    status: "active",
    tenantId: "22222222-2222-2222-2222-222222222222",
    tenantCode: "north-advisory",
    adviserId: null,
    rowVersion: "AAAA",
  };
}

describe("CreateAdviserPage", () => {
  beforeEach(() => {
    startLogin.mockReset();
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  it("gives the name, the email and the passwords long fields, with the action a form-actions (adviser-portal-control-widths CW2, CW5)", () => {
    const store = configureStore({
      reducer: { session: sessionSlice.reducer, [api.reducerPath]: api.reducer },
      middleware: (getDefault) => getDefault().concat(api.middleware),
    });
    store.dispatch(setCurrentUser(user()));
    const router = createMemoryRouter([{ path: "/advisers/new", element: <CreateAdviserPage /> }], { initialEntries: ["/advisers/new"] });
    render(
      <Provider store={store}>
        <RouterProvider router={router} />
      </Provider>,
    );

    const form = screen.getByRole("button", { name: "Create adviser" }).closest("form") as HTMLElement;
    expect(notStandard(form)).toEqual({ Name: "long", Email: "long", Password: "long", "Confirm password": "long" });
    expect(formActions(form)).toEqual([["Create adviser"]]);
  });
  it("POSTs name, email, and password without tenantId, then lands on detail", async () => {
    const fetchMock = vi.mocked(fetch);
    fetchMock.mockResolvedValue(
      new Response(JSON.stringify({ id: adviserId }), {
        status: 201,
        headers: { "Content-Type": "application/json" },
      }),
    );

    const store = configureStore({
      reducer: {
        session: sessionSlice.reducer,
        [api.reducerPath]: api.reducer,
      },
      middleware: (getDefault) => getDefault().concat(api.middleware),
    });
    store.dispatch(setCurrentUser(user()));

    const router = createMemoryRouter(
      [
        { path: "/advisers/new", element: <CreateAdviserPage /> },
        { path: "/advisers/:id", element: <p>adviser detail</p> },
      ],
      { initialEntries: ["/advisers/new"] },
    );

    render(
      <Provider store={store}>
        <RouterProvider router={router} />
      </Provider>,
    );

    fireEvent.change(screen.getByLabelText("Name"), { target: { value: "Sam Reed" } });
    fireEvent.change(screen.getByLabelText("Email"), { target: { value: "sam@north.example" } });
    fireEvent.change(screen.getByLabelText("Password"), { target: { value: "Passw0rd!" } });
    fireEvent.change(screen.getByLabelText("Confirm password"), { target: { value: "Passw0rd!" } });
    fireEvent.click(screen.getByRole("button", { name: "Create adviser" }));

    expect(await screen.findByText("adviser detail")).toBeInTheDocument();
    const request = fetchMock.mock.calls[0][0] as Request;
    expect(request.url).toBe("http://localhost:3000/api/users/advisers");
    expect(JSON.parse(await request.clone().text())).toEqual({
      name: "Sam Reed",
      email: "sam@north.example",
      password: "Passw0rd!",
    });
  });
});
