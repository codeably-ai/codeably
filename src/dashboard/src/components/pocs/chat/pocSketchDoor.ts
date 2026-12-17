import type { SketchDoor } from "@/components/dialog/sketch/sketchDoor";
import { acceptPocSketch, pocSketchPath } from "@/lib/pocChatApi";
import { pocShares, sketchPagePath } from "@/lib/sketchesApi";

/** 2026-12-14-666cc: a PoC conversation's sketches, on the pocs.write routes addressed by its session id (666cb: and its
 *  share links). */
export function pocSketchDoor(sessionId: string): SketchDoor {
  return {
    path: (key, version, part) => pocSketchPath(sessionId, key, version, part),
    accept: (key, version) => acceptPocSketch(sessionId, key, version),
    page: (key, version) => sketchPagePath("poc", sessionId, key, version),
    share: pocShares(sessionId),
  };
}
