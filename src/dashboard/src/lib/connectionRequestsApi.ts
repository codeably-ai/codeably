// 2026-12-21-09b1b: mailbox access requests — what codeably cannot grant goes to the admins with the exact PowerShell steps.
// A person asks from the PoC whose read Graph refused (the same 202 whatever became of it) and reads their own requests; the
// admin inbox (connections.write) lists them, open first, and marks one done or declines it with a note.

import { apiFetch, getJson, refused } from "@/lib/apiResponse";

export const CONNECTION_REQUESTS_PATH = "/config/connection-requests";

export type ConnectionRequestState = "open" | "done" | "declined";

export interface ConnectionAccessRequest {
  id: number;
  connection: string;
  mailbox: string;
  requester: string;
  pocId: number;
  steps: string;
  state: ConnectionRequestState;
  note: string | null;
  answeredBy: string | null;
  at: string;
  answeredAt: string | null;
}

export interface ConnectionRequestInbox {
  open: number;
  requests: ConnectionAccessRequest[];
}

export function fetchConnectionRequests(signal?: AbortSignal): Promise<ConnectionRequestInbox> {
  return getJson<ConnectionRequestInbox>("/api/connections/requests", signal);
}

export function answerConnectionRequest(id: number, answer: "done" | "decline", note: string | null): Promise<void> {
  return post(`/api/connections/requests/${id}/${answer}`, { note });
}

export function requestMailboxAccess(connection: string, poc: number): Promise<void> {
  return post(`/api/identity/connections/${encodeURIComponent(connection)}/requests`, { poc });
}

export function fetchOwnConnectionRequests(signal?: AbortSignal): Promise<ConnectionAccessRequest[]> {
  return getJson<ConnectionAccessRequest[]>("/api/identity/connections/requests", signal);
}

async function post(path: string, body: unknown): Promise<void> {
  const res = await apiFetch(path, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) });
  if (!res.ok) throw await refused(res, path);
}
