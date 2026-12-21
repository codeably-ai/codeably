import { apiFetch, readJson, refused } from "@/lib/apiResponse";
import { ticketPath } from "@/lib/tickets/ticketAddress";

// 2026-12-20-7534j: a ticket's branch preview — GET …/preview (its state), POST …/wake (?latest=true wakes an up one again
// at the branch head), POST …/touch (the heartbeat) and GET …/url (the iframe's address). Each answers 404 when the
// ticket's project has no preview block, PoCs are off, or the reader does not read runs in the project.

/** GET preview and POST preview/wake: the branch shown, its state (null: never woken) and the run under way, if any. */
export interface TicketPreviewState {
  project: string;
  ticket: string;
  branch: string;
  state: string | null;
  runId: string | null;
}

export interface TicketPreviewAddress {
  url: string;
  expiresAt: string;
}

export function ticketPreviewPath(project: string, ticketId: string): string {
  return `/api${ticketPath(project, ticketId)}/preview`;
}

export async function getTicketPreview(project: string, ticketId: string, signal?: AbortSignal): Promise<TicketPreviewState> {
  const path = ticketPreviewPath(project, ticketId);
  const res = await apiFetch(path, { signal });
  if (!res.ok) throw await refused(res, path);
  return readJson<TicketPreviewState>(res, path);
}

export async function wakeTicketPreview(project: string, ticketId: string, latest = false, signal?: AbortSignal): Promise<TicketPreviewState> {
  const path = `${ticketPreviewPath(project, ticketId)}/wake${latest ? "?latest=true" : ""}`;
  const res = await apiFetch(path, { method: "POST", signal });
  if (!res.ok) throw await refused(res, path);
  return readJson<TicketPreviewState>(res, path);
}

export async function touchTicketPreview(project: string, ticketId: string, signal?: AbortSignal): Promise<void> {
  const path = `${ticketPreviewPath(project, ticketId)}/touch`;
  const res = await apiFetch(path, { method: "POST", signal });
  if (!res.ok) throw await refused(res, path);
}

export async function getTicketPreviewUrl(project: string, ticketId: string, signal?: AbortSignal): Promise<TicketPreviewAddress> {
  const path = `${ticketPreviewPath(project, ticketId)}/url`;
  const res = await apiFetch(path, { signal });
  if (!res.ok) throw await refused(res, path);
  return readJson<TicketPreviewAddress>(res, path);
}
