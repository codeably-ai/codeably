import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

// 2026-12-11-4f08: a PoC conversation's image is removed by its id on the PoC route, and a refusal carries its reason.
describe("deletePocChatImage", () => {
  const fetchMock = vi.fn();

  beforeEach(() => {
    vi.resetModules();
    fetchMock.mockReset();
    vi.stubGlobal("fetch", fetchMock);
  });

  afterEach(() => vi.unstubAllGlobals());

  it("pocChatApi_DeleteImage_UsesThePocRoute", async () => {
    fetchMock.mockResolvedValue({ ok: true, status: 204 });
    const { deletePocChatImage } = await import("@/lib/pocChatApi");

    await deletePocChatImage("d 1", 31);

    const call = fetchMock.mock.calls.find(([path]) => String(path).includes("/api/pocs/"));
    expect(call?.[0]).toBe("/api/pocs/chat/d%201/images/31");
    expect(call?.[1].method).toBe("DELETE");
  });

  it("pocChatApi_DeleteImage_ARefusalThrows", async () => {
    fetchMock.mockResolvedValue(new Response(JSON.stringify({ error: "a turn is running" }), { status: 409 }));
    const { deletePocChatImage } = await import("@/lib/pocChatApi");

    await expect(deletePocChatImage("d-1", 31)).rejects.toThrow();
  });
});
