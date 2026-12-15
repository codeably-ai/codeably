import { describe, expect, it } from "vitest";
import { hasSectionBar } from "../sectionBarPage";

describe("hasSectionBar", () => {
  it("hasSectionBar_TicketAndSeriesPages_HaveTheirOwnBar", () => {
    expect(hasSectionBar("/tickets/shop/101")).toBe(true);
    expect(hasSectionBar("/series/sr-1")).toBe(true); // 2026-11-23-31dcd
  });

  it("hasSectionBar_ListsAndOtherPages_DoNot", () => {
    expect(hasSectionBar("/tickets")).toBe(false);
    expect(hasSectionBar("/spec-dialog/conversations")).toBe(false);
    expect(hasSectionBar("/spec-dialog")).toBe(false); // 2026-12-14-666cg: its bar became the picker
    expect(hasSectionBar("/runs")).toBe(false);
    expect(hasSectionBar("/series")).toBe(false);
  });
});
