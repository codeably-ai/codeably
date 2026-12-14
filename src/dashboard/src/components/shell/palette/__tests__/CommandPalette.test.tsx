import { act, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { list, ticket } from "@/components/tickets/__tests__/ticketFixtures";
import type { TicketListView } from "@/types/tickets";

// 2026-12-14-666ch: the top bar's search — ⌘K / Ctrl K open it, ↑/↓ move, Enter goes, ⌘Enter takes a ticket to its
// conversation, Esc closes.

const hoisted = vi.hoisted(() => ({
  push: vi.fn(),
  tickets: null as TicketListView | null,
  conversations: vi.fn(),
  fetchTickets: vi.fn(),
}));
vi.mock("next/navigation", () => ({ useRouter: () => ({ push: hoisted.push }) }));
vi.mock("@/lib/tickets/TicketListProvider", () => ({ useTicketList: () => ({ list: hoisted.tickets }) }));
vi.mock("@/lib/specDialogApi", () => ({ fetchSpecDialogConversations: (...a: unknown[]) => hoisted.conversations(...a) }));
vi.mock("@/lib/ticketsApi", () => ({ fetchTickets: (...a: unknown[]) => hoisted.fetchTickets(...a) }));
vi.mock("@/lib/pocsApi", () => ({ fetchPocs: () => Promise.resolve({ status: "forbidden" }) }));
vi.mock("@/lib/seriesRunsApi", () => ({ fetchSeriesRuns: () => Promise.resolve([]) }));

import { AppTopBar } from "../../AppTopBar";

const conversation = { sessionId: "s1", project: "shop", turns: 1, lastActivityAt: "", title: "Faster coupons", subject: null, outcome: null, openDialogId: "d1", ticket: null };

beforeEach(() => {
  hoisted.push.mockReset();
  hoisted.tickets = list([], { needsYou: 0 });
  hoisted.conversations.mockReset().mockResolvedValue({ conversations: [conversation], total: 1 });
  hoisted.fetchTickets.mockReset().mockResolvedValue(list([ticket({ ticketId: "412", ticketKey: null, title: "Check the coupon" })]));
});

const input = () => screen.getByTestId("palette-input");
const type = (text: string) => fireEvent.change(input(), { target: { value: text } });
const key = (k: string, extra: Partial<KeyboardEventInit> = {}) => fireEvent.keyDown(input(), { key: k, ...extra });

describe("CommandPalette", () => {
  it("CommandK_And_CtrlK_OpenIt_EscClosesIt", () => {
    render(<AppTopBar />);
    expect(screen.queryByTestId("command-palette")).toBeNull();
    fireEvent.keyDown(window, { key: "k", metaKey: true });
    expect(screen.getByTestId("command-palette")).toBeInTheDocument();
    key("Escape");
    expect(screen.queryByTestId("command-palette")).toBeNull();
    expect(screen.getByTestId("topbar-search")).toHaveFocus();
    fireEvent.keyDown(window, { key: "K", ctrlKey: true });
    expect(screen.getByTestId("command-palette")).toBeInTheDocument();
  });

  it("TheField_OpensOnClick_NotOnFocus", () => {
    render(<AppTopBar />);
    act(() => screen.getByTestId("topbar-search").focus());
    expect(screen.queryByTestId("command-palette")).toBeNull();
    fireEvent.click(screen.getByTestId("topbar-search"));
    expect(screen.getByTestId("command-palette")).toBeInTheDocument();
  });

  it("TheFirstHitIsActive_DownEnter_GoesToTheSecondItem", async () => {
    render(<AppTopBar />);
    fireEvent.click(screen.getByTestId("topbar-search"));
    type("coupon");
    await waitFor(() => expect(screen.getByTestId("palette-option-ticket-shop-412")).toBeInTheDocument());
    await waitFor(() => expect(screen.getByTestId("palette-option-conversation-s1")).toBeInTheDocument());
    expect(screen.getByTestId("palette-option-conversation-s1")).toHaveAttribute("aria-selected", "true");
    key("ArrowDown");
    expect(input()).toHaveAttribute("aria-activedescendant", "tb-palette-option-1");
    expect(screen.getByTestId("palette-option-ticket-shop-412")).toHaveAttribute("aria-selected", "true");
    key("Enter");
    expect(hoisted.push).toHaveBeenCalledWith("/tickets/shop/412");
    expect(screen.queryByTestId("command-palette")).toBeNull();
  });

  it("ATicketNumber_PutsTheTicketFirst_EnterOpensIt", async () => {
    hoisted.conversations.mockResolvedValue({ conversations: [{ ...conversation, ticket: "412" }], total: 1 });
    render(<AppTopBar />);
    fireEvent.click(screen.getByTestId("topbar-search"));
    type("412");
    await screen.findByTestId("palette-option-conversation-s1");
    await waitFor(() => expect(screen.getByTestId("palette-option-ticket-shop-412")).toHaveAttribute("aria-selected", "true"));
    key("Enter");
    expect(hoisted.push).toHaveBeenCalledWith("/tickets/shop/412");
  });

  it("ArrowUp_FromTheFirst_WrapsToTheLast", async () => {
    render(<AppTopBar />);
    fireEvent.click(screen.getByTestId("topbar-search"));
    type("coupon");
    await screen.findByTestId("palette-option-ticket-shop-412");
    await screen.findByTestId("palette-option-conversation-s1");
    key("ArrowUp");
    expect(screen.getByTestId("palette-option-ticket-shop-412")).toHaveAttribute("aria-selected", "true");
  });

  it("CommandEnter_OnATicket_GoesToItsConversation", async () => {
    render(<AppTopBar />);
    fireEvent.click(screen.getByTestId("topbar-search"));
    type("412");
    await waitFor(() => expect(screen.getByTestId("palette-option-ticket-shop-412")).toHaveAttribute("aria-selected", "true"));
    key("Enter", { metaKey: true });
    expect(hoisted.push).toHaveBeenCalledWith("/spec-dialog?ticket=412&project=shop");
  });

  it("TheDiscussButton_GoesToTheTicketsConversation", async () => {
    render(<AppTopBar />);
    fireEvent.click(screen.getByTestId("topbar-search"));
    type("412");
    fireEvent.click(await screen.findByTestId("palette-discuss-ticket-shop-412"));
    expect(hoisted.push).toHaveBeenCalledWith("/spec-dialog?ticket=412&project=shop");
  });

  it("EnterOnAConversation_OpensItsAddress", async () => {
    render(<AppTopBar />);
    fireEvent.click(screen.getByTestId("topbar-search"));
    type("faster");
    await screen.findByTestId("palette-option-conversation-s1");
    key("Enter");
    expect(hoisted.push).toHaveBeenCalledWith("/spec-dialog?open=s1&on=d1");
  });

  it("EnterOnTheEscButton_Closes_AndGoesNowhere", async () => {
    render(<AppTopBar />);
    fireEvent.click(screen.getByTestId("topbar-search"));
    type("faster");
    await screen.findByTestId("palette-option-conversation-s1");
    const esc = screen.getByRole("button", { name: "Close the search" });
    fireEvent.keyDown(esc, { key: "Enter" });
    fireEvent.click(esc);
    expect(hoisted.push).not.toHaveBeenCalled();
    expect(screen.queryByTestId("command-palette")).toBeNull();
  });

  it("EnterWhileComposing_DoesNotGo", async () => {
    render(<AppTopBar />);
    fireEvent.click(screen.getByTestId("topbar-search"));
    type("faster");
    await screen.findByTestId("palette-option-conversation-s1");
    key("Enter", { isComposing: true });
    expect(hoisted.push).not.toHaveBeenCalled();
  });

  it("NothingMatches_SaysSo", async () => {
    render(<AppTopBar />);
    fireEvent.click(screen.getByTestId("topbar-search"));
    type("zzzqqq");
    expect(screen.getByTestId("palette-empty")).toHaveTextContent("Nothing found.");
    key("Enter");
    expect(hoisted.push).not.toHaveBeenCalled();
  });
});
