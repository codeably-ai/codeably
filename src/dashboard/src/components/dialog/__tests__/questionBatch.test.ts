import { describe, expect, it } from "vitest";
import { answerOf, batchOf, composeAnswers, initialAnswers } from "../questionBatch";
import type { SpecDialogQuestionPush } from "@/types/spec-dialog";

const base: SpecDialogQuestionPush = {
  dialogId: "d", questionId: "q", kind: "freetext", text: "Which repository?", choices: [], at: "2026-12-07T10:00:00Z", expiresAt: null,
};

describe("questionBatch", () => {
  it("asks nothing on the card for a free-text question or an approval", () => {
    expect(batchOf(base)).toEqual([]);
    expect(batchOf({ ...base, kind: "approval", choices: [{ label: "Epic" }] })).toEqual([]);
    expect(batchOf(null)).toEqual([]);
  });

  it("starts on the recommended choice and ignores an index outside the choices", () => {
    expect(initialAnswers([{ text: "a", choices: [{ label: "x" }], recommendedIndex: 0 }, { text: "b", choices: [], recommendedIndex: 3 }]))
      .toEqual([{ picked: 0, other: "" }, { picked: null, other: "" }]);
  });

  it("prefers the words written over a picked choice and composes nothing while one is open", () => {
    const item = { text: "Data?", choices: [{ label: "Database" }] };
    expect(answerOf(item, { picked: 0, other: "  Files " })).toBe("Files");
    expect(answerOf(item, { picked: 0, other: "" })).toBe("Database");
    expect(composeAnswers([item, { text: "More?" }], [{ picked: 0, other: "" }, { picked: null, other: "" }])).toBeNull();
  });
});
