import type { SpecDialogMock } from "@/types/spec-dialog";

// 2026-12-14-666ca: a conversation's sketches (the code says mock) by the spec they belong to. The panel opens on the
// newest written version and offers a key choice only when the conversation holds sketches of more than one spec.

export interface SketchKey {
  specId: string;
  /** This spec's versions, newest first. */
  versions: SpecDialogMock[];
}

/** Which sketch is on show: a spec id and one of its versions. */
export interface SketchRef {
  specId: string;
  version: number;
}

const newer = (a: SpecDialogMock, b: SpecDialogMock) => b.at.localeCompare(a.at) || b.version - a.version;

/** 2026-12-17-c4a2: what the sketch slot shows — one version, or "all": the gallery of every sketch. */
export type SketchSlot = SketchRef | "all";

/** The slot, while the conversation still holds what it names; null otherwise. */
export function heldSlot(slot: SketchSlot | null, mocks: ReadonlyArray<SpecDialogMock>): SketchSlot | null {
  if (slot === null) return null;
  if (slot === "all") return mocks.length > 0 ? "all" : null;
  return mocks.some((m) => m.specId === slot.specId && m.version === slot.version) ? slot : null;
}

/** Where the sketch side opens: the gallery once there is more than one sketch, else the newest version. */
export function openingSlot(mocks: ReadonlyArray<SpecDialogMock>): SketchSlot | null {
  return sketchKeys(mocks).length > 1 ? "all" : newestSketch(mocks);
}

/** The sketches grouped by spec id, each newest version first, the spec with the newest version first. */
export function sketchKeys(mocks: ReadonlyArray<SpecDialogMock>): SketchKey[] {
  const bySpec = new Map<string, SpecDialogMock[]>();
  for (const mock of mocks) bySpec.set(mock.specId, [...(bySpec.get(mock.specId) ?? []), mock]);
  return [...bySpec.entries()]
    .map(([specId, versions]) => ({ specId, versions: [...versions].sort((a, b) => b.version - a.version) }))
    .sort((a, b) => newer([...a.versions].sort(newer)[0], [...b.versions].sort(newer)[0]));
}

/** The newest version written in the conversation, or null when it holds no sketch. */
export function newestSketch(mocks: ReadonlyArray<SpecDialogMock>): SketchRef | null {
  const newest = [...mocks].sort(newer)[0];
  return newest ? { specId: newest.specId, version: newest.version } : null;
}

/** A version's stable name, for telling the versions one read holds from those of the next. */
export const sketchName = (ref: SketchRef) => `${ref.specId}/v${ref.version}`;
