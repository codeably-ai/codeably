// 2026-12-14-666ce: the known secret shapes the server refuses a message for, fetched from GET /api/secret-shapes — the
// file the server embeds — once per page load. The composer checks a message against them before it is sent; while the
// list is not loaded, or failed to load, a message goes unchecked and the route's own 422 is what the person sees.
// Patterns are written in the dialect .NET and JavaScript read alike; ignore_case is a field, value_group the group
// holding the value (0: the whole match).

import { useEffect, useState } from "react";
import { apiFetch, readJson, refused } from "@/lib/apiResponse";

export const SECRET_SHAPES_PATH = "/api/secret-shapes";

export interface SecretShape {
  id: string;
  label: string;
  pattern: string;
  ignore_case: boolean;
  suggested_name: string;
  value_group: number;
  examples: string[];
  near_misses: string[];
}

export interface CompiledSecretShape {
  shape: SecretShape;
  regex: RegExp;
}

/** Where a text holds a shape: the shape and the value's span. */
export interface SecretShapeMatch {
  shape: SecretShape;
  index: number;
  length: number;
}

export function compileSecretShapes(shapes: SecretShape[]): CompiledSecretShape[] {
  // "d" gives each group's indices, so the span is the value's own even where the shape names a group.
  return shapes.map((shape) => ({ shape, regex: new RegExp(shape.pattern, shape.ignore_case ? "di" : "d") }));
}

/** The first listed shape the text holds, in list order; null when it holds none. */
export function findSecretShape(text: string, shapes: CompiledSecretShape[]): SecretShapeMatch | null {
  for (const { shape, regex } of shapes) {
    const match = regex.exec(text);
    const span = match?.indices?.[shape.value_group];
    if (match && span) return { shape, index: span[0], length: span[1] - span[0] };
  }
  return null;
}

/** The text with the matched value replaced by a reference to the name it is stored under. */
export function withReference(text: string, match: SecretShapeMatch, name: string): string {
  return `${text.slice(0, match.index)}\${${name}}${text.slice(match.index + match.length)}`;
}

let loading: Promise<CompiledSecretShape[] | null> | null = null;

/** The list, fetched once per page load; null when it could not be read. */
export function loadSecretShapes(): Promise<CompiledSecretShape[] | null> {
  loading ??= fetchShapes().catch(() => null);
  return loading;
}

async function fetchShapes(): Promise<CompiledSecretShape[]> {
  const res = await apiFetch(SECRET_SHAPES_PATH);
  if (!res.ok) throw await refused(res, SECRET_SHAPES_PATH);
  return compileSecretShapes((await readJson<{ shapes: SecretShape[] }>(res, SECRET_SHAPES_PATH)).shapes);
}

/** The compiled list once loaded; null before that or when it failed. */
export function useSecretShapes(): CompiledSecretShape[] | null {
  const [shapes, setShapes] = useState<CompiledSecretShape[] | null>(null);
  useEffect(() => {
    let live = true;
    void loadSecretShapes().then((loaded) => { if (live) setShapes(loaded); });
    return () => { live = false; };
  }, []);
  return shapes;
}

/** For tests: forget the fetched list. */
export function resetSecretShapes(): void {
  loading = null;
}
