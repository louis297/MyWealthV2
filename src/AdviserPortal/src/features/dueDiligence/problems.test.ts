import { describe, expect, it } from "vitest";
import { problemsOf } from "@/features/dueDiligence/problems";

describe("the messages of a failed call", () => {
  it("splits the messages of the fields from the rest", () => {
    const error = { status: 400, data: { title: "Validation", errors: { note: ["Enter a note."], Status: ["It is closed."] } } };

    expect(problemsOf(error, ["Note"])).toEqual({ fields: { Note: ["Enter a note."] }, general: ["It is closed."] });
  });

  it.each([
    ["the detail", { status: 409, data: { title: "Conflict", detail: "It changed." } }, "It changed."],
    ["the title", { status: 500, data: { title: "Internal error" } }, "Internal error"],
    ["a sentence for an answer with no body", { status: 502 }, "The request failed."],
    ["a sentence for a call that got no answer", { status: "FETCH_ERROR", error: "TypeError: Failed to fetch" }, "The request failed."],
    ["a sentence for an answer that is no JSON", { status: "PARSING_ERROR", originalStatus: 502, data: "<html>" }, "The request failed."],
    ["a sentence for an error of the page itself", new TypeError("x is undefined"), "The request failed."],
  ])("gives %s", (_, error, sentence) => {
    expect(problemsOf(error)).toEqual({ fields: {}, general: [sentence] });
  });
});
