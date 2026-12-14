import type { T, TextKey } from "@/lib/i18n/translate";
import { runStatusWord } from "@/components/jobs/runStatus";
import type { FiledWorkHandback, FiledWorkRun, SpecDialogFiledStart } from "@/types/spec-dialog";

// 2026-12-14-666cg: a filed ticket as one compact card in Details — a status word, one sentence, and its runs behind a
// toggle. The words come from what the read already carries; nothing here is guessed.

/** What a card reads off a ticket: its start state, its runs (newest first) and its hand-back. */
export interface FiledCardFacts {
  start: SpecDialogFiledStart | null;
  runs: FiledWorkRun[];
  handback: FiledWorkHandback | null;
}

// EXHAUSTIVE over the union on purpose: a state added to the server and not to this map fails the
// build here, which is the only place that can notice it before an operator does.
export const STARTED_LABEL: Record<NonNullable<SpecDialogFiledStart["state"]>, TextKey> = {
  Started: "dialog.start.started",
  NotStarted: "dialog.start.notStarted",
  Record: "dialog.start.record",
  Withdrawn: "dialog.start.withdrawn",
  NotFiled: "dialog.start.notFiled",
  Held: "dialog.start.held",
};

/** The newest run's word, else the start state's; null when neither is known. */
export function filedStatus(t: T, facts: FiledCardFacts): string | null {
  if (facts.runs.length > 0) return runStatusWord(t, facts.runs[0].status);
  if (facts.start?.state) return t(STARTED_LABEL[facts.start.state]);
  return null;
}

/** One sentence: a question a run waits on, else the hand-back, else why it started or did not; null for none. */
export function filedSentence(t: T, facts: FiledCardFacts): string | null {
  const asked = facts.runs.find((run) => run.pendingQuestion)?.pendingQuestion;
  if (asked) return t("dialog.work.waitingAnswer", { text: asked.text });
  if (facts.handback) return t("dialog.filed.handedBack", { case: facts.handback.case });
  return facts.start?.reason || null;
}

/** The runs' cost summed, as the toggle says it. */
export function filedCost(runs: FiledWorkRun[]): string {
  return `$${runs.reduce((sum, run) => sum + run.costUsd, 0).toFixed(2)}`;
}
