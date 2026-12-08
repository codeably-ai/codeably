import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { resetLanguage } from "@/lib/i18n/language";
import type { ChatLink } from "@/lib/chatLinksApi";
import { linkCodeOf } from "@/lib/chatLinksApi";
import { LinkChat } from "../LinkChat";

// 2026-12-06-d153a: the page a chat direct message links to names the platform and the chat account before the
// person confirms — in English and German. 2026-12-07-8c7f: confirming shows the six-digit code the chat account types.
// 2026-12-08-f845: two step cards; the code is copyable; the signed-in name shows when it is readable.

const api = vi.hoisted(() => ({
  preview: vi.fn<(code: string) => Promise<ChatLink>>(),
  confirm: vi.fn<(code: string) => Promise<ChatLink>>(),
}));
const caller = vi.hoisted(() => ({ identity: null as null | { authenticated: boolean; subject: string | null; nameIsReadable?: boolean } }));
vi.mock("@/hooks/useAccessToken", () => ({ useAccessToken: () => "token" }));
vi.mock("@/hooks/useCallerIdentity", () => ({
  useCallerIdentity: () => ({ identity: caller.identity, refusal: null, failure: null, loading: false }),
}));
vi.mock("@/lib/chatLinksApi", async (importOriginal) => ({
  ...(await importOriginal<typeof import("@/lib/chatLinksApi")>()),
  previewChatLink: (code: string) => api.preview(code),
  confirmChatLink: (code: string) => api.confirm(code),
}));

const teams: ChatLink = {
  platform: "teams", chatUserId: "29:1abc", chatUserName: "Ada Lovelace", expiresAt: "2999-01-01T00:00:00Z", confirmationCode: null,
};

describe("LinkChat", () => {
  beforeEach(() => {
    api.preview.mockReset();
    api.confirm.mockReset();
    caller.identity = null;
  });
  afterEach(() => resetLanguage("en"));

  it("names the chat account and confirms", async () => {
    api.preview.mockResolvedValue(teams);
    api.confirm.mockResolvedValue({ ...teams, confirmationCode: "042917" });
    render(<LinkChat code="the-code" />);

    expect(await screen.findByText("Step 1 of 2")).toBeTruthy();
    expect(screen.getByTestId("link-chat-ask")).toHaveTextContent("Teams account");
    expect(screen.getByTestId("link-chat-account")).toHaveTextContent("Ada Lovelace (29:1abc)");
    expect(screen.getByText(/Nothing is linked without the code/)).toBeTruthy();
    fireEvent.click(screen.getByTestId("link-chat-confirm"));

    await waitFor(() => expect(screen.getByTestId("link-chat-code")).toHaveTextContent(/^042917$/));
    expect(screen.getByText("Step 2 of 2")).toBeTruthy();
    expect(screen.getByTestId("link-chat-step-2")).toHaveFocus();
    expect(screen.getByTestId("link-chat-code")).toHaveAttribute("aria-hidden", "true");
    expect(screen.getByText("Code 0 4 2 9 1 7")).toBeTruthy();
    expect(screen.getByTestId("link-chat-code-ask")).toHaveTextContent(
      "Type the code in your direct message with the bot, from the Teams account Ada Lovelace (29:1abc).");
    expect(screen.getByText(/Never give it to anyone/)).toBeTruthy();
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
    api.confirm.mockResolvedValue({ ...teams, confirmationCode: "042917" });
    render(<LinkChat code="the-code" />);

    expect(await screen.findByText("Teams mit codeably verknüpfen")).toBeTruthy();
    expect(screen.getByTestId("link-chat-ask")).toHaveTextContent("Teams-Konto");
    fireEvent.click(screen.getByTestId("link-chat-confirm"));
    await waitFor(() => expect(screen.getByText("Schritt 2 von 2")).toBeTruthy());
    expect(screen.getByTestId("link-chat-code-ask")).toHaveTextContent(
      "Gib den Code in deiner Direktnachricht an den Bot ein, vom Teams-Konto Ada Lovelace (29:1abc).");
    expect(screen.getByTestId("link-chat-copy")).toHaveTextContent("Kopieren");
    expect(screen.getByText(/Gib ihn niemandem/)).toBeTruthy();
  });

  it("copies the code and says so", async () => {
    const writeText = vi.fn<(text: string) => Promise<void>>().mockResolvedValue(undefined);
    Object.defineProperty(navigator, "clipboard", { value: { writeText }, configurable: true });
    api.preview.mockResolvedValue(teams);
    api.confirm.mockResolvedValue({ ...teams, confirmationCode: "042917" });
    render(<LinkChat code="the-code" />);

    fireEvent.click(await screen.findByTestId("link-chat-confirm"));
    fireEvent.click(await screen.findByTestId("link-chat-copy"));

    await waitFor(() => expect(screen.getByTestId("link-chat-copy-state")).toHaveTextContent("Copied"));
    expect(screen.getByTestId("link-chat-copy-state")).toHaveAttribute("aria-live", "polite");
    expect(writeText).toHaveBeenCalledWith("042917");
    await waitFor(() => expect(screen.getByTestId("link-chat-copy-state")).toHaveTextContent(/^$/), { timeout: 4500 });
  });

  it("says so when the clipboard refuses", async () => {
    const writeText = vi.fn<(text: string) => Promise<void>>().mockRejectedValue(new Error("denied"));
    Object.defineProperty(navigator, "clipboard", { value: { writeText }, configurable: true });
    api.preview.mockResolvedValue(teams);
    api.confirm.mockResolvedValue({ ...teams, confirmationCode: "042917" });
    render(<LinkChat code="the-code" />);

    fireEvent.click(await screen.findByTestId("link-chat-confirm"));
    fireEvent.click(await screen.findByTestId("link-chat-copy"));

    await waitFor(() => expect(screen.getByTestId("link-chat-copy-state")).toHaveTextContent("Copy failed: select the code and copy it."));
  });

  it("names the signed-in person when the name is readable, and not an opaque id", async () => {
    caller.identity = { authenticated: true, subject: "ada@example.org", nameIsReadable: true };
    api.preview.mockResolvedValue(teams);
    const { unmount } = render(<LinkChat code="the-code" />);
    expect(await screen.findByTestId("link-chat-signed-in")).toHaveTextContent("ada@example.org");
    unmount();

    caller.identity = { authenticated: true, subject: "0f1e-opaque", nameIsReadable: false };
    render(<LinkChat code="the-code" />);
    await screen.findByTestId("link-chat-confirm");
    expect(screen.queryByTestId("link-chat-signed-in")).toBeNull();
  });

  it("says why when the code is spent", async () => {
    api.preview.mockRejectedValue(Object.assign(new Error("HTTP 410"), { reason: "This link has expired or was used already." }));
    render(<LinkChat code="old" />);

    expect(await screen.findByTestId("link-chat-error")).toHaveTextContent("expired or was used");
    expect(screen.getByRole("alert")).toBe(screen.getByTestId("link-chat-error"));
    expect(screen.queryByTestId("link-chat-confirm")).toBeNull();
  });

  it("reads the code from the address fragment", () => {
    expect(linkCodeOf("#link=abc-_123")).toBe("abc-_123");
    expect(linkCodeOf("")).toBeNull();
  });

  it("says so when the address carries no code", () => {
    render(<LinkChat code={null} />);

    expect(screen.getByTestId("link-chat-error")).toHaveTextContent("carries no link");
    expect(api.preview).not.toHaveBeenCalled();
  });
});
