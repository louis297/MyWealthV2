import { configureStore } from "@reduxjs/toolkit";
import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { Provider } from "react-redux";
import { createMemoryRouter, RouterProvider } from "react-router";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { ProfilePage } from "@/features/profile/ProfilePage";
import { sessionSlice, setCurrentUser, type CurrentUser } from "@/features/session/sessionSlice";
import { api } from "@/shared/api/api";
import { formatInstant } from "@/shared/time/instant";
import { formActions, notStandard } from "@/test/fieldWidths";

const startLogin = vi.fn();

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return {
    ...actual,
    startLogin: () => startLogin(),
  };
});

function user(overrides: Partial<CurrentUser> = {}): CurrentUser {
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
    ...overrides,
  };
}

function renderProfile(me: CurrentUser) {
  const store = configureStore({
    reducer: {
      session: sessionSlice.reducer,
      [api.reducerPath]: api.reducer,
    },
    middleware: (getDefault) => getDefault().concat(api.middleware),
  });
  store.dispatch(setCurrentUser(me));

  const router = createMemoryRouter(
    [{ path: "/profile", element: <ProfilePage /> }],
    { initialEntries: ["/profile"] },
  );

  render(
    <Provider store={store}>
      <RouterProvider router={router} />
    </Provider>,
  );

  return store;
}

describe("ProfilePage", () => {
  beforeEach(() => {
    startLogin.mockReset();
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  it("gives the name and the passwords long fields, with each action a form-actions (adviser-portal-control-widths CW2, CW5)", async () => {
    renderProfile(user());

    const name = (await screen.findByRole("button", { name: "Save name" })).closest("form") as HTMLElement;
    const password = screen.getByRole("button", { name: "Change password" }).closest("form") as HTMLElement;
    expect(notStandard(name)).toEqual({ Name: "long" });
    expect(notStandard(password)).toEqual({ "Current password": "long", "New password": "long" });
    expect(formActions(name)).toEqual([["Save name"]]);
    expect(formActions(password)).toEqual([["Change password"]]);
  });
  it("follows the Id with the button Copy id", () => {
    renderProfile(user());

    const id = screen.getByText("11111111-1111-1111-1111-111111111111");
    expect(within(id).getByRole("button", { name: "Copy id" })).toBeInTheDocument();
  });

  it("shows read-only identity and PUTs a trimmed name with rowVersion", async () => {
    const fetchMock = vi.mocked(fetch);
    fetchMock.mockResolvedValueOnce(new Response(null, { status: 204 }));

    renderProfile(user());

    expect(screen.getByText("pat@north.example")).toBeInTheDocument();
    expect(screen.getByText("tenantAdmin")).toBeInTheDocument();
    expect(screen.getByText("active")).toBeInTheDocument();
    expect(screen.getByText("north-advisory")).toBeInTheDocument();
    expect(screen.getByText("11111111-1111-1111-1111-111111111111")).toBeInTheDocument();
    expect(screen.queryByRole("textbox", { name: /email/i })).not.toBeInTheDocument();

    fireEvent.change(screen.getByLabelText("Name"), { target: { value: "  Pat Updated  " } });
    fireEvent.click(screen.getByRole("button", { name: "Save name" }));

    await waitFor(async () => {
      expect(fetchMock).toHaveBeenCalled();
      const request = fetchMock.mock.calls[0][0] as Request;
      expect(request.url).toBe("http://localhost:3000/api/users/me");
      expect(request.method).toBe("PUT");
      expect(JSON.parse(await request.clone().text())).toEqual({
        name: "Pat Updated",
        rowVersion: "AAAA",
      });
    });
  });

  it("clears tokens and re-authorizes after a successful password change", async () => {
    const fetchMock = vi.mocked(fetch);
    fetchMock.mockResolvedValueOnce(new Response(null, { status: 204 }));

    const store = renderProfile(user());

    fireEvent.change(screen.getByLabelText("Current password"), {
      target: { value: "old-pass-1" },
    });
    fireEvent.change(screen.getByLabelText("New password"), {
      target: { value: "new-pass-12" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Change password" }));

    await waitFor(() => {
      expect(store.getState().session.currentUser).toBeNull();
      expect(startLogin).toHaveBeenCalledOnce();
    });

    const request = fetchMock.mock.calls[0][0] as Request;
    expect(request.url).toBe("http://localhost:3000/api/users/me/password");
    expect(JSON.parse(await request.clone().text())).toEqual({
      currentPassword: "old-pass-1",
      newPassword: "new-pass-12",
    });
  });

  it("shows the status as a status badge with its tone (adviser-portal-page-pass PP2)", () => {
    renderProfile(user({ status: "pendingActivation" }));

    expect(screen.getByText("pendingActivation")).toHaveAttribute("data-tone", "progress");
  });
});

describe("What your firm states about you (adviser-portal-disclosure DS11)", () => {
  const title = "What your firm states about you";
  const mine = {
    adviser: { id: "11111111-1111-1111-1111-111111111111", name: "Alex Adviser" },
    version: 2,
    financialAdviser: true,
    reliability: "A finding of 2026-02-03." as string | null,
    changedIn: 2,
    writtenAt: "2027-03-10T01:50:00Z" as string | null,
    versions: [],
  };
  const adviser = user({ role: "adviser", name: "Alex Adviser" });

  function answerWith(statement: object, status = 200) {
    vi.mocked(fetch).mockImplementation(async (input) => {
      const url = input instanceof Request ? input.url : String(input);
      return url.endsWith("/users/me/adviser-statement")
        ? new Response(JSON.stringify(statement), { status, headers: { "Content-Type": "application/json" } })
        : new Response("", { status: 404 });
    });
  }

  const asked = () =>
    vi.mocked(fetch).mock.calls.map(([input]) => (input instanceof Request ? input.url : String(input))).filter((url) => url.includes("adviser-statement"));

  async function card() {
    return within((await screen.findByText(title)).closest("[data-slot=card]") as HTMLElement);
  }

  beforeEach(() => {
    vi.stubGlobal("fetch", vi.fn());
  });

  it("shows an Adviser the statement about them, with who to tell and no action", async () => {
    answerWith(mine);
    renderProfile(adviser);

    const statement = await card();
    expect(await statement.findByText("You are a financial adviser and give advice on behalf of your firm.")).toBeInTheDocument();
    expect(statement.getByText("Reliability events")).toBeInTheDocument();
    expect(statement.getByText("A finding of 2026-02-03.").closest(".break-all")).toBeNull();
    expect(statement.getByText(`Version 2, written ${formatInstant("2027-03-10T01:50:00Z")}`)).toBeInTheDocument();
    expect(
      statement.getByText(
        "A TenantAdmin of your firm writes this, and your customers read it when you give it to them. Tell a TenantAdmin when it is wrong.",
      ),
    ).toBeInTheDocument();
    expect(statement.queryByRole("button")).not.toBeInTheDocument();
    expect(statement.queryByRole("link")).not.toBeInTheDocument();
    expect(asked()).toHaveLength(1);
  });

  it("says that the firm states no event and that the person is no financial adviser", async () => {
    answerWith({ ...mine, financialAdviser: false, reliability: null });
    renderProfile(adviser);

    const statement = await card();
    expect(
      await statement.findByText("Your firm states that you are not a financial adviser who gives advice on its behalf."),
    ).toBeInTheDocument();
    expect(statement.getByText("Your firm states no reliability event for you.")).toBeInTheDocument();
  });

  it("says that nothing is written", async () => {
    answerWith({ ...mine, version: 0, financialAdviser: null, reliability: null, changedIn: null, writtenAt: null });
    renderProfile(adviser);

    const statement = await card();
    expect(await statement.findByText("Your firm has written no statement about you.")).toBeInTheDocument();
    expect(statement.queryByText(/^Version/)).not.toBeInTheDocument();
  });

  it.each(["tenantAdmin", "complianceOfficer"])("shows a %s no such section and sends no such call", async (role) => {
    answerWith(mine);
    renderProfile(user({ role }));

    expect(await screen.findByRole("button", { name: "Save name" })).toBeInTheDocument();
    expect(screen.queryByText(title)).not.toBeInTheDocument();
    expect(asked()).toEqual([]);
  });
});
