// 2026-12-06-d153a: a chat account linked to the signed-in person. The code arrives in the page's address from a Slack
// or Teams direct message; the preview names the account it links, the confirmation issues a personal token in the
// person's name and links the account to it. Neither answer carries a token secret.

import { getJson, sendJson } from "@/lib/apiResponse";

export interface ChatLink {
  platform: string;
  chatUserId: string;
  /** The chat account's display name when the platform sent one (Teams); Slack names the id alone. */
  chatUserName: string | null;
  expiresAt: string;
  /** The id of the personal token issued for the link, once confirmed. */
  tokenId: string | null;
}

const path = (code: string) => `/api/chat-links/${encodeURIComponent(code)}`;

export function previewChatLink(code: string, signal?: AbortSignal): Promise<ChatLink> {
  return getJson<ChatLink>(path(code), signal);
}

export function confirmChatLink(code: string): Promise<ChatLink> {
  return sendJson<ChatLink>("POST", `${path(code)}/confirm`, {});
}

/** The platform as people write it. */
export function platformName(platform: string): string {
  if (platform === "slack") return "Slack";
  if (platform === "teams") return "Teams";
  return platform;
}
