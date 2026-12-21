// 2026-12-20-7534d: delegated connections a person holds — Your connections on the identity page, and the consents the
// PoC sign-in page asks for. Every call acts on the caller's own grants; no token ever reaches the browser.

import { apiFetch, getJson, refused } from "@/lib/apiResponse";

export type DelegatedGrantState = "live" | "expired";

export interface DelegatedConsent {
  pocId: number;
  title: string;
  at: string;
}

export interface DelegatedGrant {
  id: number;
  connection: string;
  /** The mailbox it reads; null: the person's own. */
  mailbox: string | null;
  state: DelegatedGrantState;
  grantedAt: string;
  lastUsed: string | null;
  pocs: DelegatedConsent[];
  /** 2026-12-21-09b1b: the person's latest read of the mailbox was refused by Exchange — Request access is offered. */
  mailboxRefused?: boolean;
}

/** One consent a PoC needs before its code reads a delegated connection with the person's access. */
export interface PocConsentPrompt {
  poc: number;
  title: string;
  makers: string[];
  connection: string;
  mailbox: string;
}

const BASE = "/api/identity/connections";

export function fetchDelegatedGrants(signal?: AbortSignal): Promise<DelegatedGrant[]> {
  return getJson<DelegatedGrant[]>(BASE, signal);
}

export function connectDelegated(connection: string): Promise<void> {
  return send("POST", `${BASE}/${encodeURIComponent(connection)}/connect`);
}

/** Records the consent, then the first read: 2026-12-21-09b1b answers 200 {mailboxRefused} when Exchange refused it. */
export async function allowPoc(connection: string, poc: number): Promise<{ mailboxRefused: boolean }> {
  const path = `${BASE}/${encodeURIComponent(connection)}/consents/${poc}`;
  const res = await apiFetch(path, { method: "POST" });
  if (!res.ok) throw await refused(res, path);
  if (res.status !== 200) return { mailboxRefused: false };
  const body = (await res.json()) as { mailboxRefused?: boolean };
  return { mailboxRefused: body.mailboxRefused === true };
}

export function withdrawPoc(connection: string, poc: number): Promise<void> {
  return send("DELETE", `${BASE}/${encodeURIComponent(connection)}/consents/${poc}`);
}

export function revokeGrant(id: number): Promise<void> {
  return send("DELETE", `${BASE}/grants/${id}`);
}

export function fetchConsentPrompts(poc: number, signal?: AbortSignal): Promise<PocConsentPrompt[]> {
  return getJson<PocConsentPrompt[]>(`/api/poc-sign-in/consents?poc=${poc}`, signal);
}

async function send(method: string, path: string): Promise<void> {
  const res = await apiFetch(path, { method });
  if (!res.ok) throw await refused(res, path);
}
