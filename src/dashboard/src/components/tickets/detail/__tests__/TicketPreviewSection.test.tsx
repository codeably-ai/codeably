import { act, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { ApiResponseError } from "@/lib/apiResponse";

// 2026-12-20-7534j: the ticket page's Preview — a project without a preview block says so and wakes nothing; otherwise
// opening it wakes the branch preview, shows it once up, and Load latest wakes it again at the branch head.

const calls = vi.hoisted(() => ({
  state: vi.fn<() => Promise<unknown>>(),
  wake: vi.fn<(project: string, ticket: string, latest?: boolean) => Promise<unknown>>(),
  url: vi.fn<() => Promise<unknown>>(),
  touch: vi.fn<() => Promise<void>>(),
}));
vi.mock("@/lib/ticketPreviewApi", () => ({
  getTicketPreview: () => calls.state(),
  wakeTicketPreview: (project: string, ticket: string, latest?: boolean) => calls.wake(project, ticket, latest),
  getTicketPreviewUrl: () => calls.url(),
  touchTicketPreview: () => calls.touch(),
}));
vi.mock("@/lib/tickets/TicketPageStore", () => ({ useTicketDetail: () => ({ project: "web", ticketId: "42" }) }));
vi.mock("@/lib/runStepsApi", () => ({ fetchRunSteps: () => Promise.resolve([]) }));

const { TicketPreviewSection } = await import("../TicketPreviewSection");

const up = { project: "web", ticket: "42", branch: "codeably/42", state: "awake", runId: null };
const settle = () => act(() => vi.advanceTimersByTimeAsync(0));

beforeEach(() => {
  vi.useFakeTimers();
  calls.state.mockImplementation(() => Promise.resolve(up));
  calls.wake.mockImplementation(() => Promise.resolve(up));
  calls.url.mockImplementation(() => Promise.resolve({ url: "https://web-42-preview.poc.example/?codeably_view=t", expiresAt: "" }));
  calls.touch.mockImplementation(() => Promise.resolve());
});
afterEach(() => {
  vi.useRealTimers();
  for (const fn of Object.values(calls)) fn.mockClear();
});

describe("TicketPreviewSection", () => {
  it("TicketPreviewSection_NoPreviewBlock_SaysSo_AndWakesNothing", async () => {
    calls.state.mockImplementation(() => Promise.reject(new ApiResponseError("/api/tickets/web/42/preview", 404, "Not Found")));

    render(<TicketPreviewSection />);
    await settle();

    expect(screen.getByTestId("ticket-preview-none")).toBeTruthy();
    expect(calls.wake).not.toHaveBeenCalled();
  });

  it("TicketPreviewSection_Open_WakesAndShowsTheBranch_LoadLatestWakesAtTheHead", async () => {
    render(<TicketPreviewSection />);
    await settle();
    await settle();

    expect(calls.wake).toHaveBeenCalledWith("web", "42", false);
    expect(screen.getByTestId("ticket-preview-branch").textContent).toContain("codeably/42");
    expect(screen.getByTestId("poc-preview-frame").getAttribute("src")).toContain("web-42-preview");

    calls.wake.mockImplementation(() => Promise.resolve({ ...up, state: "waking", runId: "r-2" }));
    fireEvent.click(screen.getByTestId("ticket-preview-latest"));
    await settle();

    expect(calls.wake).toHaveBeenLastCalledWith("web", "42", true);
    expect(screen.getByTestId("poc-preview-waking")).toBeTruthy();
  });
});
