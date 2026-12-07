import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { resetLanguage } from "@/lib/i18n/language";
import type { ChatLink } from "@/lib/chatLinksApi";
import { LinkChat } from "../LinkChat";

// 2026-12-06-d153a: the page a chat direct message links to names the platform and the chat account before the
// person confirms, and says when the account is theirs — in English and German.

const api = vi.hoisted(() => ({
  preview: vi.fn<(code: string) => Promise<ChatLink>>(),
  confirm: vi.fn<(code: string) => Promise<ChatLink>>(),
}));
vi.mock("@/lib/chatLinksApi", async (importOriginal) => ({
  ...(await importOriginal<typeof import("@/lib/chatLinksApi")>()),
  previewChatLink: (code: string) => api.preview(code),
  confirmChatLink: (code: string) => api.confirm(code),
}));

const teams: ChatLink = {
  platform: "teams", chatUserId: "29:1abc", chatUserName: "Ada Lovelace", expiresAt: "2999-01-01T00:00:00Z", tokenId: null,
};

describe("LinkChat", () => {
  beforeEach(() => {
    api.preview.mockReset();
    api.confirm.mockReset();
  });
  afterEach(() => resetLanguage("en"));

  it("names the chat account and confirms", async () => {
    api.preview.mockResolvedValue(teams);
    api.confirm.mockResolvedValue({ ...teams, tokenId: "abcdefghijklmnop" });
    render(<LinkChat code="the-code" />);

    expect(await screen.findByTestId("link-chat-ask")).toHaveTextContent("Link this Teams account to your sign-in: Ada Lovelace (29:1abc)");
    fireEvent.click(screen.getByTestId("link-chat-confirm"));

    await waitFor(() => expect(screen.getByTestId("link-chat-done")).toHaveTextContent("Linked. This Teams account is now yours"));
    expect(api.confirm).toHaveBeenCalledWith("the-code");
  });

  it("names a Slack account by its id", async () => {
    api.preview.mockResolvedValue({ ...teams, platform: "slack", chatUserId: "U0123", chatUserName: null });
    render(<LinkChat code="the-code" />);

    expect(await screen.findByTestId("link-chat-account")).toHaveTextContent(/^U0123$/);
    expect(screen.getByTestId("link-chat-confirm")).toHaveTextContent("Link Slack account");
  });

  it("names the chat account and confirms in German", async () => {
    resetLanguage("de");
    api.preview.mockResolvedValue(teams);
    api.confirm.mockResolvedValue({ ...teams, tokenId: "abcdefghijklmnop" });
    render(<LinkChat code="the-code" />);

    expect(await screen.findByTestId("link-chat-ask")).toHaveTextContent("Dieses Teams-Konto mit deiner Anmeldung verknüpfen: Ada Lovelace");
    fireEvent.click(screen.getByTestId("link-chat-confirm"));
    await waitFor(() => expect(screen.getByTestId("link-chat-done")).toHaveTextContent("Verknüpft."));
  });

  it("says why when the code is spent", async () => {
    api.preview.mockRejectedValue(Object.assign(new Error("HTTP 410"), { reason: "This link has expired or was used already." }));
    render(<LinkChat code="old" />);

    expect(await screen.findByTestId("link-chat-error")).toHaveTextContent("expired or was used");
    expect(screen.queryByTestId("link-chat-confirm")).toBeNull();
  });

  it("says so when the address carries no code", () => {
    render(<LinkChat code={null} />);

    expect(screen.getByTestId("link-chat-error")).toHaveTextContent("carries no link");
    expect(api.preview).not.toHaveBeenCalled();
  });
});
