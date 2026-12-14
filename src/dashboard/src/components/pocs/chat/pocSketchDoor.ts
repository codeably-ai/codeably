import type { SketchDoor } from "@/components/dialog/sketch/sketchDoor";
import { acceptPocSketch, pocSketchPath } from "@/lib/pocChatApi";

/** 2026-12-14-666cc: a PoC conversation's sketches, on the pocs.write routes addressed by its session id. */
export function pocSketchDoor(sessionId: string): SketchDoor {
  return {
    path: (key, version, part) => pocSketchPath(sessionId, key, version, part),
    accept: (key, version) => acceptPocSketch(sessionId, key, version),
  };
}
