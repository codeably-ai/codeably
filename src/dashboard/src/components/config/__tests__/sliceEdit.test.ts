import { describe, expect, it } from "vitest";
import { toggleColumn, toggleMasked, toggleTable } from "../sliceEdit";

// 2026-12-20-7534c: ticking a database connection's slice.
describe("sliceEdit", () => {
  const orders = { name: "public.orders", columns: ["id", "email"], masked: ["email"] };

  it("toggleTable adds a table with all its columns and removes it again", () => {
    const added = toggleTable([], "public.orders", ["id", "email"]);
    expect(added).toEqual([{ name: "public.orders", columns: ["id", "email"], masked: [] }]);
    expect(toggleTable(added, "PUBLIC.ORDERS", [])).toEqual([]);
  });

  it("toggleColumn drops a masked column's mask with it, and the last column drops the table", () => {
    const withoutEmail = toggleColumn([orders], "public.orders", "email");
    expect(withoutEmail).toEqual([{ name: "public.orders", columns: ["id"], masked: [] }]);
    expect(toggleColumn(withoutEmail, "public.orders", "id")).toEqual([]);
  });

  it("toggleMasked masks only a column in the slice", () => {
    expect(toggleMasked([orders], "public.orders", "email")[0].masked).toEqual([]);
    expect(toggleMasked([orders], "public.orders", "id")[0].masked).toEqual(["email", "id"]);
    expect(toggleMasked([orders], "public.orders", "secret")[0].masked).toEqual(["email"]);
  });
});
