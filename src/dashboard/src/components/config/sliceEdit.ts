import type { ConnectionSliceTable } from "@/lib/configApi";

// 2026-12-20-7534c: pure edits of a database connection's slice — a table ticked in or out, a column ticked in or out
// (the last one out drops the table), a column masked or not (only a column in the slice can be masked).

const same = (a: string, b: string) => a.toLowerCase() === b.toLowerCase();

export function sliceTable(slice: readonly ConnectionSliceTable[], table: string): ConnectionSliceTable | undefined {
  return slice.find((t) => same(t.name, table));
}

export function toggleTable(slice: readonly ConnectionSliceTable[], table: string, columns: readonly string[]): ConnectionSliceTable[] {
  return sliceTable(slice, table)
    ? slice.filter((t) => !same(t.name, table))
    : [...slice, { name: table, columns: [...columns], masked: [] }];
}

export function toggleColumn(slice: readonly ConnectionSliceTable[], table: string, column: string): ConnectionSliceTable[] {
  const current = sliceTable(slice, table);
  if (!current) return [...slice, { name: table, columns: [column], masked: [] }];
  const has = current.columns.some((c) => same(c, column));
  const columns = has ? current.columns.filter((c) => !same(c, column)) : [...current.columns, column];
  const masked = (current.masked ?? []).filter((m) => columns.some((c) => same(c, m)));
  if (columns.length === 0) return slice.filter((t) => !same(t.name, table));
  return slice.map((t) => (same(t.name, table) ? { ...t, columns, masked } : t));
}

export function toggleMasked(slice: readonly ConnectionSliceTable[], table: string, column: string): ConnectionSliceTable[] {
  return slice.map((t) => {
    if (!same(t.name, table) || !t.columns.some((c) => same(c, column))) return t;
    const masked = t.masked ?? [];
    return { ...t, masked: masked.some((m) => same(m, column)) ? masked.filter((m) => !same(m, column)) : [...masked, column] };
  });
}
