// 2026-12-06-d153a: a chat account linked to the signed-in person. The code arrives in the page's address from a Slack
// or Teams direct message; the preview names the account it links. Neither answer carries a token secret.
// 2026-12-07-8c7f: the code rides in the address fragment and in the request body, never in a path a server logs.
// Confirming issues no token: it answers with a six-digit code, and the link takes effect when the chat account types
// that code in its direct message with the bot.

import { sendJson } from "@/lib/apiResponse";

export interface ChatLink {
  platform: string;
  chatUserId: string;
  /** The chat account's display name when the platform sent one (Teams); Slack names the id alone. */
  chatUserName: string | null;
  /** When the link code stops working — once confirmed, when the six-digit code does. */
  expiresAt: string;
  /** The six-digit code the chat account types to finish the link, once confirmed. */
  confirmationCode: string | null;
}

export function previewChatLink(code: string, signal?: AbortSignal): Promise<ChatLink> {
  return sendJson<ChatLink>("POST", "/api/chat-links/preview", { code }, signal);
}

export function confirmChatLink(code: string): Promise<ChatLink> {
  return sendJson<ChatLink>("POST", "/api/chat-links/confirm", { code });
}

/** The link code in a page address's fragment (`#link=…`), or null. */
export function linkCodeOf(hash: string): string | null {
  return new URLSearchParams(hash.replace(/^#/, "")).get("link");
}

/** The platform as people write it. */
export function platformName(platform: string): string {
  if (platform === "slack") return "Slack";
  if (platform === "teams") return "Teams";
  return platform;
}
