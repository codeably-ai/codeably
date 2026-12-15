import { render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { TicketListView } from "@/types/tickets";
import { list } from "@/components/tickets/__tests__/ticketFixtures";

// 2026-11-16-0440c: the top bar — the field opens the search (2026-12-14-666ch, CommandPalette.test), and the bell opens what waits on you with a dot while anything does.

const hoisted = vi.hoisted(() => ({ tickets: null as TicketListView | null }));
vi.mock("@/lib/tickets/TicketListProvider", () => ({ useTicketList: () => ({ list: hoisted.tickets }) }));

import { AppTopBar } from "../AppTopBar";

beforeEach(() => {
  hoisted.tickets = list([], { needsYou: 2 });
});

describe("AppTopBar", () => {
  // 2026-12-14-666ch: the field is a trigger for the search; finding pages by name moved into it (paletteResults).
  it("Search_IsAButton_NamingWhatItSearches", () => {
    render(<AppTopBar />);
    const field = screen.getByTestId("topbar-search");
    expect(field.tagName).toBe("BUTTON");
    expect(field).toHaveAttribute("aria-haspopup", "dialog");
    expect(field).toHaveTextContent("Search conversations, tickets, PoCs, settings");
  });

  it("Bell_OpensNeedsYou_WithADotWhileAnythingWaits", () => {
    const view = render(<AppTopBar />);
    expect(screen.getByTestId("topbar-bell")).toHaveAttribute("href", "/tickets?bucket=needs-you");
    expect(screen.getByTestId("topbar-bell")).toHaveAttribute("aria-label", "2 waiting on you");
    expect(screen.getByTestId("topbar-bell-dot")).toBeInTheDocument();
    view.unmount();

    hoisted.tickets = list([], { needsYou: 0 });
    render(<AppTopBar />);
    expect(screen.queryByTestId("topbar-bell-dot")).not.toBeInTheDocument();
  });
});
