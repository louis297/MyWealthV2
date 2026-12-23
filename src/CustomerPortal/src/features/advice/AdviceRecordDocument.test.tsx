import { fireEvent, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { adviceRecord, adviceWorld, recordId, renderAdvice } from "@/test/advice";

const link = "Download this advice (PDF)";
const path = `/advice/records/${recordId}`;
const withDocument = () => adviceWorld({ records: [adviceRecord({ document: { madeAt: "2026-12-29T03:20:10Z" } })] });

describe("the document of the advice (customer-portal-advice C125)", () => {
  const createObjectURL = vi.fn((_blob: Blob) => "blob:advice");
  const names: string[] = [];

  beforeEach(() => {
    localStorage.clear();
    sessionStorage.clear();
    names.length = 0;
    createObjectURL.mockClear();
    Object.defineProperty(URL, "createObjectURL", { configurable: true, value: createObjectURL });
    Object.defineProperty(URL, "revokeObjectURL", { configurable: true, value: vi.fn() });
    vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(function (this: HTMLAnchorElement) {
      names.push(this.download);
    });
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("downloads the file from the customer's own route, and keeps nothing (C121, C123)", async () => {
    const { requests } = renderAdvice(path, withDocument(), { [`/users/me/advice-records/${recordId}/document`]: () => new Response("%PDF") });

    fireEvent.click(await screen.findByRole("button", { name: link }));

    await waitFor(() => expect(names).toEqual(["advice-0d3b7a51.pdf"]));
    expect(createObjectURL).toHaveBeenCalledOnce();
    expect(requests.at(-1)).toBe(`GET /users/me/advice-records/${recordId}/document`);
    expect(requests.filter((request) => !request.startsWith("GET /users/me"))).toEqual([]);
    expect(localStorage.length + sessionStorage.length).toBe(0);
    expect(screen.queryByText("Download not available.")).not.toBeInTheDocument();
  });

  it("says when the server does not send the file", async () => {
    renderAdvice(path, withDocument());

    fireEvent.click(await screen.findByRole("button", { name: link }));

    expect(await screen.findByText("Download not available.")).toBeInTheDocument();
    expect(createObjectURL).not.toHaveBeenCalled();
  });

  it("shows nothing of a document while there is none", async () => {
    renderAdvice(path);

    expect(await screen.findByRole("heading", { name: "What the advice covers" })).toBeInTheDocument();
    expect(document.body).not.toHaveTextContent(/PDF|document/i);
  });

  it("shows nothing of it on the list", async () => {
    renderAdvice("/advice", withDocument());

    expect(await screen.findByRole("link", { name: "Investing your savings" })).toBeInTheDocument();
    expect(document.body).not.toHaveTextContent(/PDF|document/i);
  });
});
