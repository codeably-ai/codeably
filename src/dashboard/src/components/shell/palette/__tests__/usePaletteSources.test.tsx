import { renderHook, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { ticket } from "@/components/tickets/__tests__/ticketFixtures";

// 2026-12-14-666ch: every open reads the four list routes; a refused or off read drops its group, close aborts.

const hoisted = vi.hoisted(() => ({
  conversations: vi.fn(),
  tickets: vi.fn(),
  pocs: vi.fn(),
  series: vi.fn(),
}));
vi.mock("@/lib/specDialogApi", () => ({ fetchSpecDialogConversations: (...a: unknown[]) => hoisted.conversations(...a) }));
vi.mock("@/lib/ticketsApi", () => ({ fetchTickets: (...a: unknown[]) => hoisted.tickets(...a) }));
vi.mock("@/lib/pocsApi", () => ({ fetchPocs: (...a: unknown[]) => hoisted.pocs(...a) }));
vi.mock("@/lib/seriesRunsApi", () => ({ fetchSeriesRuns: (...a: unknown[]) => hoisted.series(...a) }));

import { PALETTE_LIST_LIMIT, usePaletteSources } from "../usePaletteSources";

const row = { sessionId: "s1", project: "shop", turns: 1, lastActivityAt: "", title: "t", subject: null, outcome: null, openDialogId: null, ticket: null };

beforeEach(() => {
  hoisted.conversations.mockReset().mockResolvedValue({ conversations: [row], total: 1 });
  hoisted.tickets.mockReset().mockResolvedValue({ tickets: [ticket()], nextCursor: null, counts: {} });
  hoisted.pocs.mockReset().mockResolvedValue({ status: "on", list: { pocs: [{ id: 1 }] } });
  hoisted.series.mockReset().mockResolvedValue([{ id: "sr1" }]);
});

describe("usePaletteSources", () => {
  it("Open_ReadsTheFourLists_WithTheRoutesCeiling", async () => {
    const { result } = renderHook(() => usePaletteSources(true));
    await waitFor(() => expect(result.current.series).toHaveLength(1));
    await waitFor(() => expect(result.current.pocs).toHaveLength(1));
    expect(result.current.conversations).toHaveLength(1);
    expect(result.current.tickets).toHaveLength(1);
    expect(hoisted.conversations.mock.calls[0][0]).toBe(PALETTE_LIST_LIMIT);
    expect(hoisted.tickets.mock.calls[0][0]).toEqual({ limit: PALETTE_LIST_LIMIT });
  });

  it("ARefusedTicketRead_DropsTheGroup_TheOthersStillShow", async () => {
    hoisted.tickets.mockRejectedValue(new Error("403"));
    const { result } = renderHook(() => usePaletteSources(true));
    expect(result.current.tickets).toBeUndefined();
    await waitFor(() => expect(result.current.tickets).toBeNull());
    await waitFor(() => expect(result.current.series).toHaveLength(1));
    expect(result.current.conversations).toHaveLength(1);
  });

  it("PocsOff_DropsTheGroup", async () => {
    hoisted.pocs.mockResolvedValue({ status: "off" });
    const { result } = renderHook(() => usePaletteSources(true));
    await waitFor(() => expect(result.current.pocs).toBeNull());
    await waitFor(() => expect(result.current.series).toHaveLength(1));
  });

  it("Closed_ReadsNothing_ASecondOpenReadsAgain_CloseAborts", async () => {
    const { result, rerender } = renderHook(({ open }) => usePaletteSources(open), { initialProps: { open: false } });
    expect(hoisted.tickets).not.toHaveBeenCalled();
    rerender({ open: true });
    await waitFor(() => expect(result.current.tickets).toHaveLength(1));
    const signal = hoisted.tickets.mock.calls[0][1] as AbortSignal;
    rerender({ open: false });
    expect(signal.aborted).toBe(true);
    expect(result.current.tickets).toBeUndefined();
    rerender({ open: true });
    await waitFor(() => expect(result.current.tickets).toHaveLength(1));
    expect(hoisted.tickets).toHaveBeenCalledTimes(2);
  });
});
