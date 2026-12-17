// 2026-12-14-666cb: the Sketches page's two doors and a sketch's share links. Work it out's sketches are read on
// dialog.write (/api/sketches and the conversation's mock routes), a PoC conversation's on pocs.write (/api/pocs/sketches);
// the page reads both and a door the caller is refused contributes nothing. A share link is served on this host without
// sign-in; the server answers its path, the page puts its own origin in front.

import { apiFetch, readJson, refused } from "@/lib/apiResponse";
import { POCS_PATH } from "@/lib/pocsApi";

export type SketchOrigin = "work-it-out" | "poc";

/** One key's sketch as the server lists it: its newest version and its tags. */
export interface SketchTile {
  origin: SketchOrigin;
  sessionId: string;
  key: string;
  version: number;
  hasShot: boolean;
  at: string;
  subject: string;
  author: string;
  openDialogId: string | null;
  pocId: number | null;
  ratified: boolean;
  shared: boolean;
  builtAsPoc: boolean;
}

/** One share link: its id (to revoke it), the path that serves it and the version it shows. */
export interface SketchShare {
  id: number;
  path: string;
  key: string;
  version: number;
  createdAt: string;
  createdBy: string;
}

export const SKETCHES_PATH = "/api/sketches";
export const POC_SKETCHES_PATH = `${POCS_PATH}/sketches`;

/** 2026-12-17-c4a2: the page that shows one version of a sketch full size, by its door, conversation, key and version. */
export const SKETCH_PAGE = "/sketches/view";

export function sketchPagePath(origin: SketchOrigin, sessionId: string, key: string, version: number): string {
  const query = new URLSearchParams({ origin, session: sessionId, key, v: String(version) });
  return `${SKETCH_PAGE}?${query.toString()}`;
}

/** The tiles' path of a door. */
export const tilesPath = (origin: SketchOrigin) => (origin === "poc" ? POC_SKETCHES_PATH : SKETCHES_PATH);

/** A door's tiles; a 403 (the caller lacks its permission) or 404 (PoCs off) is no tiles, anything else throws. */
export async function fetchSketchTiles(path: string, signal?: AbortSignal): Promise<SketchTile[]> {
  const res = await apiFetch(path, { signal });
  if (res.status === 403 || res.status === 404) return [];
  return readJson<SketchTile[]>(res, path);
}

/** Where one conversation's share links are made, listed and revoked: its mock routes, or the PoC sketch routes. */
export interface ShareRoutes {
  /** The key's links (any version). */
  list: (key: string) => Promise<SketchShare[]>;
  create: (key: string, version: number) => Promise<SketchShare>;
  revoke: (id: number) => Promise<void>;
}

function shareRoutes(base: string, keyPath: (key: string) => string): ShareRoutes {
  return {
    list: async (key) => readJson<SketchShare[]>(await apiFetch(`${keyPath(key)}/shares`), `${keyPath(key)}/shares`),
    create: async (key, version) => {
      const path = `${keyPath(key)}/${version}/shares`;
      return readJson<SketchShare>(await apiFetch(path, { method: "POST" }), path);
    },
    revoke: async (id) => {
      const path = `${base}/shares/${id}`;
      const res = await apiFetch(path, { method: "DELETE" });
      if (!res.ok) throw await refused(res, path);
    },
  };
}

export function workItOutShares(sessionId: string): ShareRoutes {
  const base = `/api/spec-dialog/conversations/${encodeURIComponent(sessionId)}`;
  return shareRoutes(base, (key) => `${base}/mocks/${encodeURIComponent(key)}`);
}

export function pocShares(sessionId: string): ShareRoutes {
  const base = `${POC_SKETCHES_PATH}/${encodeURIComponent(sessionId)}`;
  return shareRoutes(base, (key) => `${base}/${encodeURIComponent(key)}`);
}

/** The address a person copies: the served path on the dashboard's own origin. */
export function shareUrl(share: Pick<SketchShare, "path">, origin: string = window.location.origin): string {
  return `${origin}${share.path}`;
}
