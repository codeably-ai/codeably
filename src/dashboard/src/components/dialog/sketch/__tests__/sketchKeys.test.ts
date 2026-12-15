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
