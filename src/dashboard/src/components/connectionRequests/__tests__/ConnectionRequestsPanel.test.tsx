import { render, screen, waitFor, fireEvent } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { ConnectionRequestsPanel } from "../ConnectionRequestsPanel";
import type { ConnectionAccessRequest, ConnectionRequestInbox } from "@/lib/connectionRequestsApi";

// 2026-12-21-09b1b: the admin inbox — open requests first with their PowerShell steps, Done or Decline with a note.

const api = vi.hoisted(() => ({
  list: vi.fn<() => Promise<ConnectionRequestInbox>>(),
  answer: vi.fn<(id: number, answer: "done" | "decline", note: string | null) => Promise<void>>(),
}));
vi.mock("@/lib/connectionRequestsApi", () => ({
  fetchConnectionRequests: () => api.list(),
  answerConnectionRequest: (id: number, answer: "done" | "decline", note: string | null) => api.answer(id, answer, note),
}));

const request = (over: Partial<ConnectionAccessRequest> = {}): ConnectionAccessRequest => ({
  id: 4, connection: "mailbox", mailbox: "shared@example.test", requester: "Ada", pocId: 7,
  steps: "Add-MailboxPermission -Identity 'shared@example.test' -User 'ada@example.test' -AccessRights ReadPermission",
  state: "open", note: null, answeredBy: null, at: "2026-12-21T10:00:00Z", answeredAt: null, ...over,
});

describe("ConnectionRequestsPanel", () => {
  beforeEach(() => {
    api.list.mockReset();
    api.answer.mockReset();
  });

  it("ConnectionRequestsPanel_ShowsTheStepsWithACopyButton", async () => {
    api.list.mockResolvedValue({ open: 1, requests: [request()] });
    const write = vi.fn(async () => {});
    Object.defineProperty(navigator, "clipboard", { configurable: true, value: { writeText: write } });
    render(<ConnectionRequestsPanel />);

    expect(await screen.findByTestId("connection-request-steps-4-text")).toHaveTextContent("Add-MailboxPermission");
    screen.getByTestId("connection-request-steps-4-copy").click();
    await waitFor(() => expect(write).toHaveBeenCalledWith(request().steps));
  });

  it("ConnectionRequestsPanel_DoneWithNote_AnswersAndReloads", async () => {
    api.list.mockResolvedValueOnce({ open: 1, requests: [request()] })
      .mockResolvedValue({ open: 0, requests: [request({ state: "done", note: "Granted until March." })] });
    api.answer.mockResolvedValue(undefined);
    render(<ConnectionRequestsPanel />);

    fireEvent.change(await screen.findByTestId("connection-request-note-4"), { target: { value: " Granted until March. " } });
    screen.getByTestId("connection-request-done-4").click();

    await waitFor(() => expect(api.answer).toHaveBeenCalledWith(4, "done", "Granted until March."));
    expect(await screen.findByTestId("connection-request-answer-4")).toHaveTextContent("Granted until March.");
    expect(screen.queryByTestId("connection-request-done-4")).not.toBeInTheDocument();
  });

  it("ConnectionRequestsPanel_DeclineWithoutNote_SendsNoNote", async () => {
    api.list.mockResolvedValue({ open: 1, requests: [request()] });
    api.answer.mockResolvedValue(undefined);
    render(<ConnectionRequestsPanel />);

    (await screen.findByTestId("connection-request-decline-4")).click();
    await waitFor(() => expect(api.answer).toHaveBeenCalledWith(4, "decline", null));
  });
});
