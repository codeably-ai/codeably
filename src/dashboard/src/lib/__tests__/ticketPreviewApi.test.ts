import { afterEach, describe, expect, it, vi } from "vitest";
import { getTicketPreview, getTicketPreviewUrl, touchTicketPreview, wakeTicketPreview } from "@/lib/ticketPreviewApi";

// 2026-12-20-7534j: a ticket's branch preview routes under /api/tickets/{project}/{ticketId}/preview.

const answer = { project: "web", ticket: "42", branch: "codeably/42", state: "waking", runId: "r-1" };

function stubFetch(status = 200, body: unknown = answer) {
  const fetch = vi.fn(() => Promise.resolve(new Response(status === 204 ? null : JSON.stringify(body), { status, headers: { "Content-Type": "application/json" } })));
  vi.stubGlobal("fetch", fetch);
  return fetch;
}

afterEach(() => vi.unstubAllGlobals());

describe("ticketPreviewApi", () => {
  it("ticketPreviewApi_EachCall_HitsItsRoute", async () => {
    const fetch = stubFetch();

    expect(await getTicketPreview("web", "42")).toEqual(answer);
    await wakeTicketPreview("web", "42");
    await wakeTicketPreview("web", "42", true);
    await getTicketPreviewUrl("web", "42");
    stubFetch(204);
    await touchTicketPreview("web", "42");

    const urls = fetch.mock.calls.map((call) => String((call as unknown[])[0])).filter((url) => url.startsWith("/api/"));
    expect(urls).toEqual([
      "/api/tickets/web/42/preview", "/api/tickets/web/42/preview/wake", "/api/tickets/web/42/preview/wake?latest=true",
      "/api/tickets/web/42/preview/url",
    ]);
  });

  it("ticketPreviewApi_A404_Throws", async () => {
    stubFetch(404, {});

    await expect(getTicketPreview("web", "42")).rejects.toMatchObject({ status: 404 });
  });
});
