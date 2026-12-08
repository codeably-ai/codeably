import type { SpecDialogBatchQuestion, SpecDialogQuestionPush } from "@/types/spec-dialog";

// 2026-12-07-77d3d: what the batch card shows and what its one message says.

/** Where one question stands: the picked choice, or what was written in its own words. */
export interface BatchAnswer {
  picked: number | null;
  other: string;
}

/** The questions the card asks: the batch, or the single question's choices as a batch of one with no heading of its
 *  own — its text is already the line above the card. Empty when the question is answered in the composer. */
export function batchOf(question: SpecDialogQuestionPush | null): SpecDialogBatchQuestion[] {
  if (!question || question.kind === "approval") return [];
  if (question.batch && question.batch.length > 0) return question.batch;
  if (question.choices.length === 0) return [];
  return [{ text: "", choices: question.choices, recommendedIndex: question.recommendedIndex ?? null }];
}

/** Each question starts on its recommended choice, so a person who agrees only presses Send. */
export function initialAnswers(batch: SpecDialogBatchQuestion[]): BatchAnswer[] {
  return batch.map((item) => ({ picked: recommended(item), other: "" }));
}

/** What one question is answered with: the words written beside it win over a picked choice. */
export function answerOf(item: SpecDialogBatchQuestion, answer: BatchAnswer): string | null {
  const other = answer.other.trim();
  if (other) return other;
  const choice = answer.picked === null ? undefined : item.choices?.[answer.picked];
  return choice ? choice.label : null;
}

/** The one message that answers the batch, in the order asked; null while a question is still open. A single
 *  question is answered by the answer alone, as a click on a choice always was. */
export function composeAnswers(batch: SpecDialogBatchQuestion[], answers: BatchAnswer[]): string | null {
  const each = batch.map((item, index) => answerOf(item, answers[index] ?? { picked: null, other: "" }));
  if (each.some((answer) => answer === null)) return null;
  if (batch.length === 1 && !batch[0]!.text.trim()) return each[0]!;
  return batch.map((item, index) => `${item.text.trim()} — ${each[index]}`).join("\n");
}

function recommended(item: SpecDialogBatchQuestion): number | null {
  const index = item.recommendedIndex;
  return index !== null && index !== undefined && index >= 0 && index < (item.choices?.length ?? 0) ? index : null;
}
