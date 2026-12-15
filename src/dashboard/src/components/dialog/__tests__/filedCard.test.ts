import { describe, it, expect } from "vitest";
import { translator } from "@/lib/i18n/translate";
import { filedCost, filedSentence, filedStatus } from "../filedCard";
import type { FiledWorkRun } from "@/types/spec-dialog";

// 2026-12-14-666cg: what a filed ticket's card says.
const t = translator("en");
const run = (status: string, costUsd: number, question: string | null = null): FiledWorkRun => ({
  runId: `r-${status}`, project: "p", pipeline: "phase-execution", status, costUsd, startedAt: "2026-12-10T08:00:00Z",
  finishedAt: null, pullRequests: [], specs: [],
  pendingQuestion: question ? { questionId: "q", text: question, askedAt: "", answerDeadlineAt: "" } : null,
});

describe("filedCard", () => {
  it("FiledStatus_TheNewestRunsWord_ElseTheStartState", () => {
    expect(filedStatus(t, { start: { state: "Started", reason: "" }, runs: [run("success", 1), run("failed", 1)], handback: null }))
      .toBe("success");
    expect(filedStatus(t, { start: { state: "NotStarted", reason: "" }, runs: [], handback: null })).toBe("not started");
    expect(filedStatus(t, { start: null, runs: [], handback: null })).toBeNull();
  });

  it("FiledSentence_AQuestion_ElseTheHandBack_ElseTheStartReason", () => {
    const start = { state: "Started" as const, reason: "it already triggers" };
    expect(filedSentence(t, { start, runs: [run("running", 1, "which table?")], handback: { case: "premise", repeated: 1 } }))
      .toBe("waiting for an answer: which table?");
    expect(filedSentence(t, { start, runs: [], handback: { case: "premise", repeated: 1 } }))
      .toContain("Handed back: premise");
    expect(filedSentence(t, { start, runs: [], handback: null })).toBe("it already triggers");
    expect(filedSentence(t, { start: null, runs: [], handback: null })).toBeNull();
  });

  it("FiledCost_SumsTheRuns", () => {
    expect(filedCost([run("success", 1.7), run("failed", 1.4)])).toBe("$3.10");
    expect(filedCost([])).toBe("$0.00");
  });
});
