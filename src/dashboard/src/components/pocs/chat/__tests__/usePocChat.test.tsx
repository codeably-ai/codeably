import { act, renderHook, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { SpecDialogView } from "@/types/spec-dialog";

// 2026-12-14-666cc: a PoC conversation's sketch versions stand among its turns by their moment, each with the session id
// its PoC sketch routes address; a message sent right after an acceptance stays shown until a read holds it.

const api = vi.hoisted(() => ({ openPocChat: vi.fn(), readPocChat: vi.fn(), sendPocChat: vi.fn() }));
vi.mock("@/lib/pocChatApi", async (original) => ({
  ...(await original<typeof import("@/lib/pocChatApi")>()),
  openPocChat: api.openPocChat, readPocChat: api.readPocChat, sendPocChat: api.sendPocChat,
}));

import { usePocChat } from "../usePocChat";

function view(transcript: Array<{ role: "user" | "assistant"; text: string; at: string }>): SpecDialogView {
  return {
    dialogId: "poc-chat-1",
    session: {
      sessionId: "s-1", scope: { name: "poc-ann", repos: [] } as never, transcript: transcript as never, lastActivityAt: "2026-12-14T10:00:00Z",
      subject: null, proposal: null, filing: null, proposalTurn: null, images: [], ticket: null, pocId: 7,
      mocks: [{ specId: "start-page", version: 1, name: "start-page-mock-v1", at: "2026-12-14T10:02:00Z", hasShot: true }],
    },
    projects: [], question: null, turn: { computing: false, elapsedSeconds: 0, steps: [], turnStartedAt: null },
  };
}

const asked = { role: "user" as const, text: "sketch the start page", at: "2026-12-14T10:00:00Z" };
const answered = { role: "assistant" as const, text: "here it is", at: "2026-12-14T10:03:00Z" };

beforeEach(() => {
  for (const mock of Object.values(api)) mock.mockReset();
  api.readPocChat.mockResolvedValue(view([asked, answered]));
  api.sendPocChat.mockResolvedValue(undefined);
});

describe("usePocChat", () => {
  it("PlacesTheSketchVersionsAmongTheTurns_WithTheirSessionId", async () => {
    const { result } = renderHook(() => usePocChat(null, "poc-chat-1"));

    await waitFor(() => expect(result.current.entries.map((e) => e.kind)).toEqual(["user", "mock", "agent"]));
    expect(result.current.entries[1].mock).toMatchObject({ sessionId: "s-1", specId: "start-page", version: 1 });
  });

  it("AMessageAfterAnAcceptance_StaysUntilAReadHoldsIt", async () => {
    const { result } = renderHook(() => usePocChat(null, "poc-chat-1"));
    await waitFor(() => expect(result.current.entries).toHaveLength(3));

    await act(async () => {
      await result.current.send("Build it like this: start-page v1", true);
    });
    expect(result.current.entries.at(-1)?.text).toBe("Build it like this: start-page v1");

    api.readPocChat.mockResolvedValue(view([asked, answered, { role: "user", text: "Ratified mock v1 of start-page.", at: "2026-12-14T10:04:00Z" }]));
    await act(async () => {
      await new Promise((resolve) => setTimeout(resolve, 3_100));
    });
    expect(result.current.entries.at(-1)?.text).toBe("Build it like this: start-page v1", "the acceptance alone does not hold the message");
  }, 10_000);
});
