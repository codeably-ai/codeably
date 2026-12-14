import type { SketchTile } from "@/lib/sketchesApi";

// 2026-12-14-666cb: the Sketches page's chips and search, run over the tiles both doors answered.

export type SketchChip = "all" | "work-it-out" | "poc" | "template";

export const SKETCH_CHIPS: readonly SketchChip[] = ["all", "work-it-out", "poc", "template"];

/** The tiles a chip and a query leave, newest first; the query matches the key and the subject. */
export function filterSketches(tiles: readonly SketchTile[], chip: SketchChip, query: string): SketchTile[] {
  const q = query.trim().toLowerCase();
  return tiles
    .filter((tile) => chip === "all" || (chip === "template" ? tile.ratified : tile.origin === chip))
    .filter((tile) => !q || `${tile.key} ${tile.subject}`.toLowerCase().includes(q))
    .sort((a, b) => b.at.localeCompare(a.at));
}
