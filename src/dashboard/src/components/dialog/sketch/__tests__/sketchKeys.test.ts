import { describe, expect, it } from "vitest";
import type { SpecDialogMock } from "@/types/spec-dialog";
import { newestSketch, sketchKeys, sketchName } from "../sketchKeys";

// 2026-12-14-666ca: a conversation's sketches by spec, newest first.

const mock = (specId: string, version: number, at: string): SpecDialogMock => ({ specId, version, name: `${specId}-mock-v${version}`, at, hasShot: true });

describe("sketchKeys", () => {
  it("GroupsBySpec_NewestVersionFirst_NewestSpecFirst", () => {
    const keys = sketchKeys([
      mock("a", 1, "2026-12-14T10:00:00Z"),
      mock("b", 1, "2026-12-14T10:01:00Z"),
      mock("a", 2, "2026-12-14T10:02:00Z"),
    ]);
    expect(keys.map((k) => k.specId)).toEqual(["a", "b"]);
    expect(keys[0].versions.map((v) => v.version)).toEqual([2, 1]);
  });

  it("NewestSketch_IsTheLastWritten_NullWithNone", () => {
    expect(newestSketch([mock("a", 2, "2026-12-14T10:00:00Z"), mock("b", 1, "2026-12-14T11:00:00Z")])).toEqual({ specId: "b", version: 1 });
    expect(newestSketch([])).toBeNull();
  });

  it("SketchName_NamesSpecAndVersion", () => {
    expect(sketchName({ specId: "a", version: 3 })).toBe("a/v3");
  });
});

// 2026-12-17-c4a2: the slot's gallery and where the sketch side opens.
import { heldSlot, openingSlot } from "../sketchKeys";

describe("sketch slot", () => {
  const m = (specId: string, version: number) => ({ specId, version, name: `${specId}-mock-v${version}`, at: `2026-12-14T10:0${version}:00Z`, hasShot: true });

  it("HeldSlot_KeepsWhatTheConversationStillHolds", () => {
    expect(heldSlot("all", [m("a", 1)])).toBe("all");
    expect(heldSlot("all", [])).toBeNull();
    expect(heldSlot({ specId: "a", version: 1 }, [m("a", 1)])).toEqual({ specId: "a", version: 1 });
    expect(heldSlot({ specId: "a", version: 2 }, [m("a", 1)])).toBeNull();
    expect(heldSlot(null, [m("a", 1)])).toBeNull();
  });

  it("OpeningSlot_IsTheGallery_OnceThereIsMoreThanOneSketch", () => {
    expect(openingSlot([])).toBeNull();
    expect(openingSlot([m("a", 1), m("a", 2)])).toEqual({ specId: "a", version: 2 });
    expect(openingSlot([m("a", 1), m("b", 2)])).toBe("all");
  });
});
