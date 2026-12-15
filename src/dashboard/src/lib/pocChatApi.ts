// 2026-12-07-77d3g: the Chat a PoC workspace's routes. A PoC conversation is opened on the PoCs group (a new one, or the
// PoC's own), read and written by its dialog id there — a PoC maker holds pocs.write and no dialog.write, so Work it
// out's own routes are not theirs. The preview is woken on open, touched while the page is visible, and shown from a
// short-lived address; Publish names the next revision from the PoC's branch.

import { apiFetch, readJson, refused } from "@/lib/apiResponse";
import { POCS_PATH, pocDetailPath } from "@/lib/pocsApi";
import type { SpecDialogImage, SpecDialogReferenceUpload, SpecDialogView } from "@/types/spec-dialog";

/** What opening a PoC conversation answers: the dialog id the page reads and writes it by, and the PoC it shaped. */
export interface PocChatOpened {
  dialogId: string;
  sessionId: string;
  project: string;
  pocId: number | null;
}

export const POC_CHAT_PATH = `${POCS_PATH}/chat`;

function json(method: string, body: unknown): RequestInit {
  return { method, headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) };
}

/** Opens a new PoC conversation with its first message (pocId absent), or the PoC's own one. */
export async function openPocChat(pocId?: number | null, message?: string, signal?: AbortSignal): Promise<PocChatOpened> {
  const path = pocId ? `${pocDetailPath(pocId)}/chat` : POC_CHAT_PATH;
  const res = await apiFetch(path, { ...json("POST", message ? { message } : {}), signal });
  if (!res.ok) throw await refused(res, path);
  return readJson<PocChatOpened>(res, path);
}

/** 2026-12-10-8f86: a conversation the caller left before it shaped its PoC — the PoC list shows it to resume. */
export interface PocOpenChat {
  dialogId: string;
  firstMessage: string;
  startedAt: string;
}

/** 2026-12-10-8f86: the caller's own open PoC conversations without a PoC, newest first. */
export async function listOpenPocChats(signal?: AbortSignal): Promise<PocOpenChat[]> {
  const res = await apiFetch(POC_CHAT_PATH, { signal });
  if (!res.ok) throw await refused(res, POC_CHAT_PATH);
  return readJson<PocOpenChat[]>(res, POC_CHAT_PATH);
}

export function pocChatDialogPath(dialogId: string): string {
  return `${POC_CHAT_PATH}/${encodeURIComponent(dialogId)}`;
}

/** 2026-12-12-7fb3: deletes the caller's open chat that shaped no PoC; "running" while a turn runs in it (409). */
export async function deletePocChat(dialogId: string, signal?: AbortSignal): Promise<"deleted" | "running"> {
  const path = pocChatDialogPath(dialogId);
  const res = await apiFetch(path, { method: "DELETE", signal });
  if (res.status === 409) return "running";
  if (!res.ok) throw await refused(res, path);
  return "deleted";
}

/** The conversation as Work it out's view; null when it is not open (any more) or not the caller's. */
export async function readPocChat(dialogId: string, signal?: AbortSignal): Promise<SpecDialogView | null> {
  const path = pocChatDialogPath(dialogId);
  const res = await apiFetch(path, { signal });
  if (res.status === 404) return null;
  if (!res.ok) throw await refused(res, path);
  return readJson<SpecDialogView>(res, path);
}

/** A message into the conversation; a 409 says who writes in it now (the writer claim). */
export async function sendPocChat(dialogId: string, message: string, signal?: AbortSignal): Promise<void> {
  const path = pocChatDialogPath(dialogId);
  const res = await apiFetch(path, { ...json("POST", { message }), signal });
  if (!res.ok) throw await refused(res, path);
}

/** 2026-12-10-0bcec: a screenshot into the PoC conversation; the body is the image. Work it out's store and cap. */
export async function uploadPocChatImage(dialogId: string, file: File, signal?: AbortSignal): Promise<SpecDialogImage> {
  const path = `${pocChatDialogPath(dialogId)}/images`;
  const res = await apiFetch(path, { method: "POST", headers: { "Content-Type": file.type || "application/octet-stream" }, body: file, signal });
  if (!res.ok) throw await refused(res, path);
  return readJson<SpecDialogImage>(res, path);
}

/** 2026-12-10-0bcec: files into the PoC conversation (sample data, a folder, one .zip), stored as one set. */
export async function uploadPocChatReferences(dialogId: string, files: File[], signal?: AbortSignal): Promise<SpecDialogReferenceUpload> {
  const path = `${pocChatDialogPath(dialogId)}/references`;
  const form = new FormData();
  for (const file of files) form.append("file", file, file.webkitRelativePath || file.name);
  const res = await apiFetch(path, { method: "POST", body: form, signal });
  if (!res.ok) throw await refused(res, path);
  return readJson<SpecDialogReferenceUpload>(res, path);
}

/** 2026-12-10-0bcec: where the transcript reads an image of this PoC conversation from. */
export function pocChatImagePath(dialogId: string, imageId: number): string {
  return `${pocChatDialogPath(dialogId)}/images/${imageId}`;
}

/** 2026-12-11-4f08: takes an image out of the PoC conversation; a refusal carries the server's reason. */
export async function deletePocChatImage(dialogId: string, imageId: number, signal?: AbortSignal): Promise<void> {
  const path = pocChatImagePath(dialogId, imageId);
  const res = await apiFetch(path, { method: "DELETE", signal });
  if (!res.ok) throw await refused(res, path);
}

/** POST preview/wake: the preview's state, and the wake run while one is under way. */
export interface PocPreviewWoken {
  pocId: number;
  state: string | null;
  runId: string | null;
}

/** GET preview/url: the iframe's address with its short-lived view token. */
export interface PocPreviewAddress {
  url: string;
  expiresAt: string;
}

function previewPath(pocId: number, what: "wake" | "touch" | "url"): string {
  return `${pocDetailPath(pocId)}/preview/${what}`;
}

export async function wakePocPreview(pocId: number, signal?: AbortSignal): Promise<PocPreviewWoken> {
  const path = previewPath(pocId, "wake");
  const res = await apiFetch(path, { method: "POST", signal });
  if (!res.ok) throw await refused(res, path);
  return readJson<PocPreviewWoken>(res, path);
}

export async function touchPocPreview(pocId: number, signal?: AbortSignal): Promise<void> {
  const path = previewPath(pocId, "touch");
  const res = await apiFetch(path, { method: "POST", signal });
  if (!res.ok) throw await refused(res, path);
}

export async function getPocPreviewUrl(pocId: number, signal?: AbortSignal): Promise<PocPreviewAddress> {
  const path = previewPath(pocId, "url");
  const res = await apiFetch(path, { signal });
  if (!res.ok) throw await refused(res, path);
  return readJson<PocPreviewAddress>(res, path);
}

/** POST publish: the revision written and the poc-publish run it queued. */
export interface PocPublished {
  pocId: number;
  revision: number;
  runId: string;
}

/** Publish the branch head as the PoC's next revision. */
export async function publishPoc(pocId: number, signal?: AbortSignal): Promise<PocPublished> {
  const path = `${pocDetailPath(pocId)}/publish`;
  const res = await apiFetch(path, { ...json("POST", {}), signal });
  if (!res.ok) throw await refused(res, path);
  return readJson<PocPublished>(res, path);
}

/** 2026-12-14-666cc: a PoC conversation's sketch version — screenshot or page — by its session id, key and number. */
export function pocSketchPath(sessionId: string, key: string, version: number, part: "shot" | "html"): string {
  return `${POCS_PATH}/sketches/${encodeURIComponent(sessionId)}/${encodeURIComponent(key)}/${version}/${part}`;
}

/** 2026-12-14-666cc: Build it like this — accepts one sketch version; a 404 or 409 throws the server's own sentence. */
export async function acceptPocSketch(sessionId: string, key: string, version: number, signal?: AbortSignal): Promise<void> {
  const path = `${POCS_PATH}/sketches/${encodeURIComponent(sessionId)}/${encodeURIComponent(key)}/accept`;
  const res = await apiFetch(path, { ...json("POST", { version }), signal });
  if (res.ok) return;
  if (res.status === 404 || res.status === 409) {
    const sentence = sentenceOf((await res.text()).trim());
    if (sentence) throw new Error(sentence);
  }
  throw await refused(res, path);
}

/** A refusal is plain text (the ratification's) or `{ error }` (the admission's writer claim or variable wait). */
function sentenceOf(text: string): string {
  if (!text.startsWith("{")) return text;
  try {
    const error = (JSON.parse(text) as { error?: unknown }).error;
    return typeof error === "string" ? error : text;
  } catch {
    return text;
  }
}
