import { describe, it, expect, vi, beforeEach } from "vitest";
import { render, screen, fireEvent, waitFor } from "@testing-library/react";

import type { SpecDialogSessionSummary } from "@/types/spec-dialog";
import { ApiRefusal } from "@/lib/apiResponse";
import { ConversationsView, PAGE_LIMIT, chipTotal, pickedRows } from "../ConversationsView";
import { conversationHref } from "../conversationHref";

// 2026-09-21-f237b: the panel beside the exchange was the only place a past conversation could be
// reached. This page is the second, and the first one with an address.

const fetchSpecDialogConversations = vi.fn();
const deleteSpecDialogConversation = vi.fn(async () => {});
vi.mock("@/lib/specDialogApi", () => ({
  fetchSpecDialogConversations: (limit?: number, signal?: AbortSignal, byOrigin?: boolean) =>
    fetchSpecDialogConversations(limit, signal, byOrigin),
  deleteSpecDialogConversation: (sessionId: string) => deleteSpecDialogConversation(sessionId),
}));

function conversation(overrides: Partial<SpecDialogSessionSummary> = {}): SpecDialogSessionSummary {
  return {
    sessionId: "s-9", project: "sample", turns: 3, lastActivityAt: new Date().toISOString(),
    title: "a widget that reads the ledger", subject: null, outcome: null, openDialogId: null, ticket: null,
    ...overrides,
  };
}

const listing = (conversations: SpecDialogSessionSummary[], total = conversations.length) =>
  ({ conversations, total });

beforeEach(() => {
  fetchSpecDialogConversations.mockReset();
  fetchSpecDialogConversations.mockResolvedValue(listing([conversation()]));
  deleteSpecDialogConversation.mockClear();
  window.confirm = () => true;
});

describe("The conversations page", () => {
  it("ConversationsPage_TheCallersConversations_AreListedWithSubjectProjectTurnsAndOutcome", async () => {
    fetchSpecDialogConversations.mockResolvedValue(listing([
      conversation({
        sessionId: "s-1", title: "Ich brauche alle libraries aktualisiert",
        subject: "Aktualisierung aller Projektbibliotheken", turns: 4,
        outcome: { kind: "spec", tickets: 2, partial: false },
      }),
    ]));

    render(<ConversationsView />);

    const row = await screen.findByTestId("conversations-open-s-1");
    expect(row).toHaveTextContent("Aktualisierung aller Projektbibliotheken");
    expect(row).toHaveTextContent("sample");
    expect(row).toHaveTextContent("4 turns");
    expect(row).toHaveTextContent("spec filed · 2 tickets");
  });

  // The point of the page is the rows the panel does not show, so it asks for the ceiling rather
  // than the server's own default.
  it("ConversationsPage_ItsRead_AsksForTheCeiling", async () => {
    render(<ConversationsView />);

    await waitFor(() => expect(fetchSpecDialogConversations).toHaveBeenCalled());
    expect(fetchSpecDialogConversations.mock.calls[0][0]).toBe(PAGE_LIMIT);
  });

  // A row hands the surface a session id — and, where the row says the conversation is OPEN, the
  // dialog id it is living on, which is the only thing that tells `open` to go there rather than
  // resume it. A resume is refused while a turn runs.
  it("ConversationsPage_ARow_LinksToTheSurfaceCarryingItsSessionId", async () => {
    fetchSpecDialogConversations.mockResolvedValue(listing([
      conversation({ sessionId: "s-1", openDialogId: null }),
      conversation({ sessionId: "s-2", openDialogId: "d-7" }),
    ]));

    render(<ConversationsView />);

    expect(await screen.findByTestId("conversations-open-s-1"))
      .toHaveAttribute("href", "/spec-dialog?open=s-1");
    expect(screen.getByTestId("conversations-open-s-2"))
      .toHaveAttribute("href", "/spec-dialog?open=s-2&on=d-7");
  });

  // 2026-09-27-5c1eb: a conversation bound to a ticket says which one, the way the TRACKER spells
  // it — the session row's own ticket key is the collapsed spec-key spelling and would read
  // "dpg1239". Built separately from the panel's row, which is a button rather than a link and
  // shares only its label helpers with this one.
  it("ConversationsPage_ABoundConversation_IsMarkedInTheRow", async () => {
    fetchSpecDialogConversations.mockResolvedValue(listing([
      conversation({ sessionId: "s-1", ticket: "DPG-1239" }),
      conversation({ sessionId: "s-2", ticket: null }),
    ]));

    render(<ConversationsView />);

    expect((await screen.findByTestId("conversations-ticket-s-1")).textContent).toBe("DPG-1239");
    expect(screen.queryByTestId("conversations-ticket-s-2")).not.toBeInTheDocument();
  });

  it("ConversationHref_AnOpenConversation_CarriesTheDialogItLivesOn", () => {
    expect(conversationHref(conversation({ sessionId: "s-3", openDialogId: "d-1" })))
      .toBe("/spec-dialog?open=s-3&on=d-1");
    expect(conversationHref(conversation({ sessionId: "s-3", openDialogId: null })))
      .toBe("/spec-dialog?open=s-3");
  });

  // The delete lived on the panel row and nowhere else, so a conversation the panel does not draw
  // could not be deleted at all — which is what lets f237c bound the panel.
  it("ConversationsPage_ARow_DeletesAfterTheSameConfirmation", async () => {
    fetchSpecDialogConversations.mockResolvedValue(listing([conversation({ sessionId: "s-1" })]));

    render(<ConversationsView />);
    fireEvent.click(await screen.findByTestId("conversations-delete-s-1"));

    const confirmation = await screen.findByTestId("confirm-dialog");
    expect(confirmation).toHaveTextContent("a widget that reads the ledger");
    fireEvent.click(screen.getByTestId("confirm-dialog-confirm"));

    await waitFor(() => expect(deleteSpecDialogConversation).toHaveBeenCalledWith("s-1"));
    await waitFor(() =>
      expect(screen.queryByTestId("conversations-open-s-1")).not.toBeInTheDocument());
  });

  // "I received exactly what I asked for" cannot tell a full page from a caller who holds exactly
  // that many, so the count is served rather than inferred.
  it("ConversationsPage_MoreThanShown_SaysHowManyOfHowMany", async () => {
    fetchSpecDialogConversations.mockResolvedValue(
      { ...listing([conversation({ sessionId: "s-1" })], 63), totals: { person: 63, series: 0 } });

    render(<ConversationsView />);

    expect(await screen.findByTestId("conversations-count"))
      .toHaveTextContent("the 1 most recent of 63");
  });

  it("ConversationsPage_AllOfThem_SaysSoWithoutClaimingToBeAPage", async () => {
    fetchSpecDialogConversations.mockResolvedValue(
      listing([conversation({ sessionId: "s-1" })], 1));

    render(<ConversationsView />);

    expect(await screen.findByTestId("conversations-count")).toHaveTextContent("1 in all");
  });

  it("ConversationsPage_NoConversations_SaysSo", async () => {
    fetchSpecDialogConversations.mockResolvedValue(listing([]));

    render(<ConversationsView />);

    expect(await screen.findByTestId("conversations-none")).toBeInTheDocument();
  });

  // The route needs the dialog permission and the rail offers Work it out to everyone, so a
  // caller without it must be told which permission is missing — not shown what looks like an
  // empty history.
  it("ConversationsPage_ARefusedRead_SaysWhichPermission", async () => {
    fetchSpecDialogConversations.mockRejectedValue(
      new ApiRefusal("/api/spec-dialog/conversations", 403, "permission", ["dialog.write"]));

    render(<ConversationsView />);

    expect(await screen.findByTestId("refusal-surface")).toHaveTextContent("dialog.write");
  });

  // 2026-12-14-666cg: the picker — Work it out's entry.
  it("ConversationsPage_ItsRead_IsSplitByOrigin_AndMineCountsFromTheTotals", async () => {
    fetchSpecDialogConversations.mockResolvedValue({
      conversations: [conversation({ sessionId: "s-1" }), conversation({ sessionId: "s-2", origin: "series" })],
      total: 90, totals: { person: 40, series: 50 },
    });

    render(<ConversationsView />);

    await waitFor(() => expect(fetchSpecDialogConversations).toHaveBeenCalled());
    expect(fetchSpecDialogConversations.mock.calls[0][2]).toBe(true);
    expect(await screen.findByTestId("conversations-chip-person")).toHaveTextContent("Mine40");
    expect(screen.getByTestId("conversations-chip-series")).toHaveTextContent("From tickets50");
    expect(screen.getByTestId("conversations-chip-all")).toHaveTextContent("All90");
  });

  it("ConversationsPage_Chips_FilterByOrigin_StartingOnMine", async () => {
    fetchSpecDialogConversations.mockResolvedValue(listing([
      conversation({ sessionId: "s-1" }), conversation({ sessionId: "s-2", origin: "series" }),
    ]));
    render(<ConversationsView />);

    expect(await screen.findByTestId("conversations-open-s-1")).toBeInTheDocument();
    expect(screen.queryByTestId("conversations-open-s-2")).not.toBeInTheDocument();
    expect(screen.getByTestId("conversations-chip-person")).toHaveAttribute("aria-pressed", "true");

    fireEvent.click(screen.getByTestId("conversations-chip-series"));
    expect(screen.queryByTestId("conversations-open-s-1")).not.toBeInTheDocument();
    expect(screen.getByTestId("conversations-open-s-2")).toBeInTheDocument();

    fireEvent.click(screen.getByTestId("conversations-chip-all"));
    expect(screen.getByTestId("conversations-open-s-1")).toBeInTheDocument();
    expect(screen.getByTestId("conversations-open-s-2")).toBeInTheDocument();
  });

  it("ConversationsPage_Search_FiltersBySubjectAndTitle", async () => {
    fetchSpecDialogConversations.mockResolvedValue(listing([
      conversation({ sessionId: "s-1", title: "coupon field in the checkout", subject: null }),
      conversation({ sessionId: "s-2", title: "export invoices", subject: "Invoice PDF export" }),
    ]));
    render(<ConversationsView />);
    await screen.findByTestId("conversations-open-s-1");

    fireEvent.change(screen.getByTestId("conversations-search"), { target: { value: "CHECKOUT" } });
    expect(screen.getByTestId("conversations-open-s-1")).toBeInTheDocument();
    expect(screen.queryByTestId("conversations-open-s-2")).not.toBeInTheDocument();

    fireEvent.change(screen.getByTestId("conversations-search"), { target: { value: "pdf" } });
    expect(screen.queryByTestId("conversations-open-s-1")).not.toBeInTheDocument();
    expect(screen.getByTestId("conversations-open-s-2")).toBeInTheDocument();

    fireEvent.change(screen.getByTestId("conversations-search"), { target: { value: "nothing like it" } });
    expect(screen.getByTestId("conversations-no-match")).toBeInTheDocument();
  });

  it("ConversationsPage_ATypedTicketId_OffersToDiscussItInChat", async () => {
    render(<ConversationsView />);
    await screen.findByTestId("conversations-open-s-9");
    expect(screen.queryByTestId("conversations-ticket")).not.toBeInTheDocument();

    fireEvent.change(screen.getByTestId("conversations-search"), { target: { value: "123" } });
    expect(screen.getByTestId("conversations-ticket")).toHaveAttribute("href", "/spec-dialog?ticket=123");
    expect(screen.getByTestId("conversations-ticket")).toHaveTextContent("Ticket #123");

    fireEvent.change(screen.getByTestId("conversations-search"), { target: { value: "ABC-7" } });
    expect(screen.getByTestId("conversations-ticket")).toHaveAttribute("href", "/spec-dialog?ticket=ABC-7");
  });

  it("ConversationsPage_NewConversation_GoesToTheHomeComposer", async () => {
    render(<ConversationsView />);

    expect(await screen.findByTestId("conversations-new")).toHaveAttribute("href", "/");
    expect(screen.getByRole("heading", { level: 1 })).toHaveTextContent("Work it out");
  });

  it("PickedRows_AndChipTotal_ReadOriginAndTotals", () => {
    const rows = [conversation({ sessionId: "a", subject: "Alpha" }), conversation({ sessionId: "b", origin: "series" })];
    expect(pickedRows(rows, "person", "").map((row) => row.sessionId)).toEqual(["a"]);
    expect(pickedRows(rows, "all", "alpha").map((row) => row.sessionId)).toEqual(["a"]);
    expect(chipTotal({ conversations: rows, total: 2 }, "series")).toBe(1);
    expect(chipTotal({ conversations: rows, total: 9, totals: { person: 7 } }, "person")).toBe(7);
  });
});
