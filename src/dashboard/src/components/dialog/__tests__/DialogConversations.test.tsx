import { describe, it, expect, vi } from "vitest";
import { render, screen, fireEvent, within } from "@testing-library/react";

import type { SpecDialogSessionSummary } from "@/types/spec-dialog";
import { DialogConversations, sharedProject } from "../DialogConversations";
import { outcomeTone } from "../conversationRows";

// 2026-11-17-d762a: the conversations are the page's own section bar — New conversation and All conversations as
// rows, one row per conversation, the open one marked, every fact as text.

function conversation(overrides: Partial<SpecDialogSessionSummary> = {}): SpecDialogSessionSummary {
  return {
    sessionId: "s-9", project: "sample", turns: 3, lastActivityAt: new Date().toISOString(),
    title: "a widget that reads the ledger", subject: null, outcome: null, openDialogId: null, ticket: null,
    ...overrides,
  };
}

function renderBar(
  conversations: SpecDialogSessionSummary[],
  sessionHere: string | null = null,
  totals?: Partial<Record<"person" | "series", number>>,
) {
  const handlers = { onStartNew: vi.fn(), onOpen: vi.fn(), onDelete: vi.fn(), onResize: vi.fn() };
  const view = render(
    <DialogConversations dialogId="d-1" sessionHere={sessionHere} conversations={conversations} totals={totals} {...handlers} />);
  return { ...handlers, view };
}

describe("DialogConversations", () => {
  it("DialogConversations_NewConversation_IsAPlainRowThatStartsOne", () => {
    const { onStartNew } = renderBar([]);
    const row = screen.getByTestId("dialog-new");

    expect(row).toHaveTextContent("New conversation");
    expect(row.className).toBe("dl-bar-new");
    fireEvent.click(row);
    expect(onStartNew).toHaveBeenCalledTimes(1);
    expect(row).toBeDisabled();
  });

  it("DialogConversations_ARow_OpensItsConversationAndMarksTheOpenOne", () => {
    const { onOpen } = renderBar(
      [conversation({ sessionId: "s-1", openDialogId: "d-7" }), conversation({ sessionId: "s-2" })], "s-1");

    expect(screen.getByTestId("dialog-conversation-s-1")).toHaveAttribute("aria-current", "true");
    expect(screen.getByTestId("dialog-conversation-s-2")).not.toHaveAttribute("aria-current");
    fireEvent.click(screen.getByTestId("dialog-conversation-s-2"));
    expect(onOpen).toHaveBeenCalledWith("s-2", null);
    fireEvent.click(screen.getByTestId("dialog-conversation-s-1"));
    expect(onOpen).toHaveBeenCalledWith("s-1", "d-7");
  });

  it("DialogConversations_AllConversations_LinksToTheListAtTheFoot", () => {
    renderBar([conversation()]);
    const all = screen.getByTestId("dialog-see-all");

    expect(all).toHaveAttribute("href", "/spec-dialog/conversations");
    expect(screen.getByTestId("dialog-controls").lastElementChild).toBe(all);
  });

  it("DialogConversations_ARowsFacts_AreTextWithTheOutcomeInItsColour", () => {
    renderBar([conversation({ ticket: "GH-12", outcome: { kind: "epic", tickets: 2, partial: true } })]);
    const row = screen.getByTestId("dialog-conversation-s-9");

    expect(within(row).getByTestId("dialog-conversation-ticket-s-9")).toHaveTextContent("GH-12");
    expect(within(row).getByTestId("dialog-conversation-outcome")).toHaveClass("dl-tone", "run");
    expect(screen.getByTestId("dialog-controls").querySelector(".ecard, .ec-mark, .btn")).toBeNull();
  });

  it("DialogConversations_TheDelete_StaysBesideTheRow", () => {
    const { onDelete } = renderBar([conversation()]);
    fireEvent.click(screen.getByTestId("dialog-delete-s-9"));
    expect(onDelete).toHaveBeenCalledWith("s-9");
  });
});

describe("outcomeTone", () => {
  it("outcomeTone_PartialIsAmber_WholeIsGreen_NoneIsPlain", () => {
    expect(outcomeTone(conversation({ outcome: { kind: "bug", tickets: 1, partial: true } }))).toBe("run");
    expect(outcomeTone(conversation({ outcome: { kind: "bug", tickets: 1, partial: false } }))).toBe("ok");
    expect(outcomeTone(conversation())).toBe("");
  });

  // 2026-12-07-0861: a person's conversations and a series' are two tabs, Mine first.
  it("DialogConversations_Tabs_SplitByOriginStartingOnMine", () => {
    renderBar([
      conversation({ sessionId: "s-1" }),
      conversation({ sessionId: "s-2", origin: "series", ticket: "#19642" }),
      conversation({ sessionId: "s-3", origin: "person" }),
    ], null, { person: 2, series: 14 });

    expect(screen.getByTestId("dialog-tab-person")).toHaveAttribute("aria-selected", "true");
    expect(screen.getByTestId("dialog-tab-person")).toHaveTextContent("Mine2");
    expect(screen.getByTestId("dialog-tab-series")).toHaveTextContent("From tickets14");
    expect(screen.getByTestId("dialog-conversation-s-1")).toBeInTheDocument();
    expect(screen.queryByTestId("dialog-conversation-s-2")).toBeNull();

    fireEvent.click(screen.getByTestId("dialog-tab-series"));
    expect(screen.getByTestId("dialog-tab-series")).toHaveAttribute("aria-selected", "true");
    expect(screen.getByTestId("dialog-conversation-s-2")).toBeInTheDocument();
    expect(screen.queryByTestId("dialog-conversation-s-1")).toBeNull();
  });

  it("DialogConversations_TheOpenConversation_ShowsItsTab", () => {
    renderBar([conversation({ sessionId: "s-1" }), conversation({ sessionId: "s-2", origin: "series" })], "s-2");

    expect(screen.getByTestId("dialog-tab-series")).toHaveAttribute("aria-selected", "true");
    expect(screen.getByTestId("dialog-conversation-s-2")).toHaveAttribute("aria-current", "true");
  });

  it("DialogConversations_NoTotals_CountsWhatTheListHolds", () => {
    renderBar([conversation({ sessionId: "s-1" }), conversation({ sessionId: "s-2", origin: "series" })]);

    expect(screen.getByTestId("dialog-tab-person")).toHaveTextContent("Mine1");
    expect(screen.getByTestId("dialog-tab-series")).toHaveTextContent("From tickets1");
  });

  it("DialogConversations_AnEmptyTab_SaysSo", () => {
    renderBar([conversation({ sessionId: "s-1", origin: "series" })]);

    expect(screen.getByTestId("dialog-conversations")).toHaveTextContent("No conversation of yours yet.");
  });

  it("DialogConversations_ARow_LeadsWithItsTicket", () => {
    renderBar([conversation({ ticket: "#19642" })]);
    const meta = screen.getByTestId("dialog-conversation-s-9").querySelector(".dl-conv-meta")!;

    expect(meta.firstElementChild).toHaveTextContent("#19642");
  });

  it("DialogConversations_OneProject_IsNamedOnceAboveTheRows", () => {
    renderBar([conversation({ sessionId: "s-1" }), conversation({ sessionId: "s-2" })]);

    expect(screen.getByTestId("dialog-conversations-project")).toHaveTextContent("sample");
    expect(screen.queryByTestId("dialog-conversation-project-s-1")).toBeNull();
  });

  it("SharedProject_RowsOnDifferentProjects_IsNull", () => {
    expect(sharedProject([conversation({ project: "a" }), conversation({ project: "b" })])).toBeNull();
    expect(sharedProject([conversation({ project: "a" }), conversation({ project: "a" })])).toBe("a");
    expect(sharedProject([])).toBeNull();
  });

  it("DialogConversations_TheBarsEdge_IsAResizeHandle", () => {
    const { onResize } = renderBar([conversation()]);
    const handle = screen.getByTestId("dialog-bar-handle");
    handle.parentElement!.getBoundingClientRect = () => ({ left: 0, width: 300 }) as DOMRect;

    fireEvent.keyDown(handle, { key: "ArrowRight" });
    expect(onResize).toHaveBeenLastCalledWith(332, true);
    fireEvent.keyDown(handle, { key: "ArrowLeft" });
    expect(onResize).toHaveBeenLastCalledWith(268, true);
  });
});
