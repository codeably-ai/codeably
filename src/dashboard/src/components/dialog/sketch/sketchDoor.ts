import { mockPath } from "@/lib/referenceFilesApi";
import { sketchPagePath, workItOutShares, type ShareRoutes } from "@/lib/sketchesApi";
import { ratifySpecMock } from "@/lib/specDialogApi";

// 2026-12-14-666cc: where a conversation's sketches are read and accepted. Work it out's door is its mock routes on
// dialog.write; a PoC conversation's is /api/pocs/sketches on pocs.write, since a PoC maker holds no dialog.write. One
// panel, one card and one frame take the door they are handed.

export type SketchPart = "shot" | "html";

export interface SketchDoor {
  /** A version's screenshot or page, by key (a spec id or a screen name) and number. */
  path: (key: string, version: number, part: SketchPart) => string;
  /** The person accepts one version — Use as template in Work it out, Build it like this in a PoC conversation. */
  accept: (key: string, version: number) => Promise<void>;
  /** 2026-12-17-c4a2: the dashboard page that shows one version full size. */
  page: (key: string, version: number) => string;
  /** 2026-12-14-666cb: the conversation's share links, on the same door. */
  share?: ShareRoutes;
}

export function workItOutDoor(sessionId: string): SketchDoor {
  return {
    path: (key, version, part) => mockPath(sessionId, key, version, part),
    accept: (key, version) => ratifySpecMock(sessionId, key, version),
    page: (key, version) => sketchPagePath("work-it-out", sessionId, key, version),
    share: workItOutShares(sessionId),
  };
}
