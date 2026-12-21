import { apiFetch, readJson } from "@/lib/apiResponse";
import { pocDetailPath, refusedAsSaid, type PocSignInMode } from "@/lib/pocsApi";

// 2026-12-20-7534e: who views a named-mode PoC — its viewers (people picked from those the installation has seen sign in,
// or typed emails), the open access requests, its technical connections' frames and the privacy notice a maker confirms
// before a PoC showing their data deploys. Each change answers the Audience panel as it now stands; a refusal throws with
// the server's sentence.

export interface PocViewer {
  id: number;
  name: string;
  email: string | null;
  /** A sign-in has tied the viewer to a person (a picked viewer always is). */
  pinned: boolean;
}

export interface PocAccessRequest {
  id: number;
  name: string;
  email: string | null;
  at: string;
}

export interface PocConnectionFrame {
  name: string;
  maxPeople: number | null;
  note: string | null;
}

export interface PocPrivacyNotice {
  en: string;
  de: string;
  /** The PoC shows a technical connection's data, so a maker confirms the notice before it deploys. */
  needed: boolean;
  /** What the confirm route expects back: the notice as it was read. */
  token: string;
  confirmedBy: string | null;
  confirmedAt: string | null;
  /** Why the audience or its confirmation is not current; null when it is. */
  refusal: string | null;
}

export interface PocAudience {
  mode: PocSignInMode;
  viewers: PocViewer[];
  requests: PocAccessRequest[];
  connections: PocConnectionFrame[];
  notice: PocPrivacyNotice;
  /** A removed viewer keeps the app's own pages this long; its data stops at once. */
  sessionHours: number;
}

export interface PocViewerCandidate {
  subject: string;
  name: string;
}

const audiencePath = (pocId: number) => `${pocDetailPath(pocId)}/audience`;

export async function getPocAudience(pocId: number, signal?: AbortSignal): Promise<PocAudience> {
  return send(audiencePath(pocId), "GET", undefined, signal);
}

export async function getPocViewerCandidates(pocId: number, signal?: AbortSignal): Promise<PocViewerCandidate[]> {
  const path = `${audiencePath(pocId)}/candidates`;
  const res = await apiFetch(path, { signal });
  if (!res.ok) throw await refusedAsSaid(res, path);
  return (await readJson<{ candidates: PocViewerCandidate[] }>(res, path)).candidates;
}

export async function addPocViewer(pocId: number, viewer: { subject: string } | { email: string }, signal?: AbortSignal): Promise<PocAudience> {
  return send(`${audiencePath(pocId)}/viewers`, "POST", viewer, signal);
}

export async function removePocViewer(pocId: number, viewerId: number, signal?: AbortSignal): Promise<PocAudience> {
  return send(`${audiencePath(pocId)}/viewers/${encodeURIComponent(String(viewerId))}`, "DELETE", undefined, signal);
}

export async function confirmPocPrivacy(pocId: number, token: string, signal?: AbortSignal): Promise<PocAudience> {
  return send(`${audiencePath(pocId)}/confirm`, "POST", { token }, signal);
}

export async function settlePocAccessRequest(
  pocId: number, requestId: number, answer: "accept" | "decline", signal?: AbortSignal,
): Promise<PocAudience> {
  return send(`${audiencePath(pocId)}/requests/${encodeURIComponent(String(requestId))}/${answer}`, "POST", undefined, signal);
}

async function send(path: string, method: string, body: object | undefined, signal?: AbortSignal): Promise<PocAudience> {
  const res = await apiFetch(path, {
    method, signal, ...(body ? { body: JSON.stringify(body), headers: { "Content-Type": "application/json" } } : {}),
  });
  if (!res.ok) throw await refusedAsSaid(res, path);
  return readJson<PocAudience>(res, path);
}
