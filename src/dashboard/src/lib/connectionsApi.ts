// 2026-12-20-7534b: the connections a PoC or a project may mount. Every route answers
// { connections: ConnectionChoice[] }, or { error } when it refuses — the owner rule (403), an
// unknown name (400), a missing PoC or project (404). No choice carries a secret name.

import { ApiResponseError, apiFetch, readJson, refused } from "@/lib/apiResponse";
import { pocDetailPath } from "@/lib/pocsApi";

export interface ConnectionChoice {
  name: string;
  type: string;
  mode: string;
  description: string | null;
  environment: string | null;
  /** The owner's display name, null when the connection names none. */
  owner: string | null;
  assigned: boolean;
  /** False when the caller may not ADD it (owner rule); an assigned one may still be removed. */
  assignable: boolean;
}

/** What the read found: the choices, or nothing the caller may see (403 or 404). */
export type ConnectionChoices = { status: "ok"; connections: ConnectionChoice[] } | { status: "hidden" };

export function pocConnectionsPath(pocId: number): string {
  return `${pocDetailPath(pocId)}/connections`;
}

/** GET /api/pocs/{pocId}/connections — hidden on 403 and 404, a fault otherwise. */
export async function getPocConnections(pocId: number, signal?: AbortSignal): Promise<ConnectionChoices> {
  const path = pocConnectionsPath(pocId);
  const res = await apiFetch(path, { signal });
  if (res.status === 403 || res.status === 404) return { status: "hidden" };
  if (!res.ok) throw await refused(res, path);
  return { status: "ok", connections: (await readJson<{ connections: ConnectionChoice[] }>(res, path)).connections };
}

/** PUT /api/pocs/{pocId}/connections — replaces the whole list; a refusal throws with the server's sentence. */
export async function putPocConnections(pocId: number, names: string[], signal?: AbortSignal): Promise<ConnectionChoice[]> {
  const path = pocConnectionsPath(pocId);
  const res = await apiFetch(path, {
    method: "PUT",
    signal,
    body: JSON.stringify({ connections: names }),
    headers: { "Content-Type": "application/json" },
  });
  if (res.status === 401) throw await refused(res, path);
  if (!res.ok) {
    const error = await statedError(res);
    throw new ApiResponseError(path, res.status, `HTTP ${res.status}${error ? ` — ${error}` : ""}`, error);
  }
  return (await readJson<{ connections: ConnectionChoice[] }>(res, path)).connections;
}

async function statedError(res: Response): Promise<string | null> {
  try {
    const text = (await res.text()).trim();
    if (!text) return null;
    try {
      const body = JSON.parse(text) as { error?: unknown } | null;
      return typeof body?.error === "string" ? body.error : null;
    } catch {
      return text.startsWith("<") ? null : text;
    }
  } catch {
    return null;
  }
}
