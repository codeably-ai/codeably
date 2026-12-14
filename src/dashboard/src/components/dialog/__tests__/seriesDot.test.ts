import { describe, it, expect } from "vitest";
import { seriesDot } from "../seriesDot";

// 2026-12-14-666cg: green done, red stuck, amber while it moves, none without a series.
describe("seriesDot", () => {
  it("SeriesDot_EachState_HasItsColour", () => {
    expect(seriesDot({ state: "done", question: null })).toBe("green");
    expect(seriesDot({ state: "stopped", question: null })).toBe("red");
    expect(seriesDot({ state: "running", question: "which one?" })).toBe("red");
    for (const state of ["running", "verifying", "delivering", "paused"])
      expect(seriesDot({ state, question: null })).toBe("amber");
    expect(seriesDot(null)).toBeNull();
  });
});
