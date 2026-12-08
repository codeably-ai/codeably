"use client";

import { useState } from "react";
import { useT } from "@/hooks/useT";
import type { SpecDialogBatchQuestion, SpecDialogQuestionPush } from "@/types/spec-dialog";
import { batchOf, composeAnswers, initialAnswers, type BatchAnswer } from "./questionBatch";

// 2026-12-07-77d3d: the questions a turn is waiting on, at the end of the conversation, as option lists — one radio row
// per choice with its hint, the recommended one marked and picked, a "Something else…" line per question for an answer
// in the person's own words, and one Send for all of them. A question without choices is a text line. The answers go
// back as one ordinary message, the way a typed reply does, so the turn reads them all at once.

export function QuestionBatchCard({ question, onSend }: { question: SpecDialogQuestionPush; onSend: (answer: string) => void }) {
  const t = useT();
  const batch = batchOf(question);
  const [answers, setAnswers] = useState<BatchAnswer[]>(() => initialAnswers(batch));
  const answer = composeAnswers(batch, answers);
  const set = (index: number, next: BatchAnswer) =>
    setAnswers((held) => held.map((current, at) => (at === index ? next : current)));
  return (
    <form
      className="qb-card"
      data-testid="question-batch"
      aria-label={t("dialog.batch.label")}
      onSubmit={(event) => {
        event.preventDefault();
        if (answer !== null) onSend(answer);
      }}
    >
      {batch.map((item, index) => (
        <BatchQuestion key={index} index={index} item={item} answer={answers[index]!} onChange={(next) => set(index, next)} />
      ))}
      <div>
        <button type="submit" className="qb-send" data-testid="question-batch-send" disabled={answer === null}>
          {batch.length > 1 ? t("dialog.batch.send") : t("dialog.batch.sendOne")}
        </button>
      </div>
    </form>
  );
}

function BatchQuestion({ index, item, answer, onChange }: {
  index: number; item: SpecDialogBatchQuestion; answer: BatchAnswer; onChange: (next: BatchAnswer) => void;
}) {
  const t = useT();
  const choices = item.choices ?? [];
  return (
    <fieldset className="qb-question" data-testid="question-batch-question">
      {item.text.trim() && <legend className="qb-title">{item.text}</legend>}
      {choices.map((choice, at) => {
        const on = answer.picked === at && !answer.other.trim();
        return (
          <button
            key={at}
            type="button"
            className="qb-option"
            aria-pressed={on}
            data-testid={`question-batch-option-${index}-${at}`}
            onClick={() => onChange({ picked: at, other: "" })}
          >
            <span className="qb-dot" aria-hidden="true" />
            <span className="qb-text">
              <span className="qb-label">
                {choice.label}
                {at === item.recommendedIndex && <span className="qb-rec"> ({t("dialog.question.recommended")})</span>}
              </span>
              {choice.description && <span className="qb-hint">{choice.description}</span>}
            </span>
          </button>
        );
      })}
      <input
        className={choices.length > 0 ? "qb-other" : "qb-other qb-words"}
        data-testid={`question-batch-other-${index}`}
        placeholder={choices.length > 0 ? t("dialog.batch.somethingElse") : t("dialog.batch.yourAnswer")}
        aria-label={choices.length > 0 ? t("dialog.batch.somethingElse") : item.text || t("dialog.batch.yourAnswer")}
        value={answer.other}
        onChange={(event) => onChange({ picked: answer.picked, other: event.target.value })}
      />
    </fieldset>
  );
}
