import { describe, expect, it, vi } from "vitest";
import { fireEvent, render, screen } from "@testing-library/react";
import { QuestionBatchCard } from "../QuestionBatchCard";
import type { SpecDialogQuestionPush } from "@/types/spec-dialog";

// 2026-12-07-77d3d: a turn's questions as option lists, answered with one Send.

function question(over: Partial<SpecDialogQuestionPush> = {}): SpecDialogQuestionPush {
  return {
    dialogId: "d-1", questionId: "q-1", kind: "choice", text: "Before I start, four things.", choices: [],
    at: "2026-12-07T10:00:00Z", expiresAt: null,
    batch: [
      { text: "What is the app called?", choices: [{ label: "Field visits", description: "From your description" }, { label: "Site log", description: "Shorter" }], recommendedIndex: 0 },
      { text: "Where does it keep its data?", choices: [{ label: "Database", description: "Its own schema" }, { label: "Only in the browser" }], recommendedIndex: 0 },
      { text: "Do people have to sign in?", choices: [{ label: "Company sign-in" }, { label: "No sign-in" }], recommendedIndex: 0 },
      { text: "How should it look?", choices: [{ label: "Company design.md" }, { label: "Plain" }], recommendedIndex: 1 },
    ],
    ...over,
  };
}

describe("QuestionBatchCard", () => {
  it("shows four questions with their hints, the recommended choice marked and picked", () => {
    render(<QuestionBatchCard question={question()} onSend={vi.fn()} />);

    expect(screen.getAllByTestId("question-batch-question")).toHaveLength(4);
    expect(screen.getByText("Where does it keep its data?")).toBeTruthy();
    expect(screen.getByText("Its own schema")).toBeTruthy();
    expect(screen.getAllByText("(recommended)", { exact: false })).toHaveLength(4);
    expect(screen.getByTestId("question-batch-option-0-0").getAttribute("aria-pressed")).toBe("true");
    expect(screen.getByTestId("question-batch-option-3-1").getAttribute("aria-pressed")).toBe("true");
    expect(screen.getAllByPlaceholderText("Something else…")).toHaveLength(4);
  });

  it("sends every answer in one message, in order, with something else in the person's own words", () => {
    const onSend = vi.fn();
    render(<QuestionBatchCard question={question()} onSend={onSend} />);

    fireEvent.click(screen.getByTestId("question-batch-option-2-1"));
    fireEvent.change(screen.getByTestId("question-batch-other-1"), { target: { value: "A spreadsheet we already have" } });
    fireEvent.click(screen.getByTestId("question-batch-send"));

    expect(screen.getAllByTestId("question-batch-send")).toHaveLength(1);
    expect(onSend).toHaveBeenCalledTimes(1);
    expect(onSend).toHaveBeenCalledWith(
      "What is the app called? — Field visits\n"
      + "Where does it keep its data? — A spreadsheet we already have\n"
      + "Do people have to sign in? — No sign-in\n"
      + "How should it look? — Plain",
    );
    expect(screen.getByTestId("question-batch-option-1-0").getAttribute("aria-pressed")).toBe("false");
  });

  it("holds Send until a question without a recommendation or choices is answered", () => {
    const onSend = vi.fn();
    render(<QuestionBatchCard question={question({ batch: [
      { text: "Which region first?", choices: [{ label: "North" }, { label: "South" }] },
      { text: "Anything else to know?" },
    ] })} onSend={onSend} />);

    const send = screen.getByTestId("question-batch-send") as HTMLButtonElement;
    expect(send.disabled).toBe(true);
    expect(screen.getByPlaceholderText("Your answer")).toBeTruthy();
    fireEvent.click(screen.getByTestId("question-batch-option-0-1"));
    expect(send.disabled).toBe(true);
    fireEvent.change(screen.getByTestId("question-batch-other-1"), { target: { value: "Offline on site" } });
    fireEvent.click(send);

    expect(onSend).toHaveBeenCalledWith("Which region first? — South\nAnything else to know? — Offline on site");
  });

  it("answers a single question with choices by the choice alone", () => {
    const onSend = vi.fn();
    render(<QuestionBatchCard question={question({ text: "Keep the old endpoint?", batch: null,
      choices: [{ label: "Keep it" }, { label: "Remove it" }], recommendedIndex: 1 })} onSend={onSend} />);

    expect(screen.getAllByTestId("question-batch-question")).toHaveLength(1);
    fireEvent.click(screen.getByTestId("question-batch-send"));

    expect(screen.getByTestId("question-batch-send").textContent).toBe("Send answer");
    expect(onSend).toHaveBeenCalledWith("Remove it");
  });
});
