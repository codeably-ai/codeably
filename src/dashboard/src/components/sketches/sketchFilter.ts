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

/** 2026-12-17-c4a2: one conversation's tiles, under the subject it is known by. */
export interface SketchGroup {
  id: string;
  origin: SketchTile["origin"];
  subject: string;
  tiles: SketchTile[];
}

/** Newest-first tiles grouped by the conversation they came from; a group keeps its newest tile's place. */
export function groupByConversation(tiles: readonly SketchTile[]): SketchGroup[] {
  const groups = new Map<string, SketchGroup>();
  for (const tile of tiles) {
    const id = `${tile.origin}/${tile.sessionId}`;
    const group = groups.get(id) ?? { id, origin: tile.origin, subject: tile.subject, tiles: [] };
    group.tiles.push(tile);
    groups.set(id, group);
  }
  return [...groups.values()];
}
