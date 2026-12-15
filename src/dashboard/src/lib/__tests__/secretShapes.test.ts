import { readFileSync } from "node:fs";
import { resolve } from "node:path";
import { describe, expect, it } from "vitest";
import { compileSecretShapes, findSecretShape, withReference, type SecretShape } from "../secretShapes";

// 2026-12-14-666ce: the server's own shape list, read from the file it embeds, through JavaScript's RegExp — the .NET
// suite runs the same examples and near misses through its engine, so one file proves both.
const FILE = resolve(process.cwd(), "../backend/AgentSmith.Application/Resources/SecretShapes/secret-shapes.json");
const shapes = (JSON.parse(readFileSync(FILE, "utf8")) as { shapes: SecretShape[] }).shapes;
const compiled = compileSecretShapes(shapes);

describe("secretShapes", () => {
  it.each(shapes.flatMap((shape) => shape.examples.map((example) => [shape.id, example] as const)))(
    "secretShapes_Example_%s_IsCaughtAsItsOwnShape", (id, example) => {
      expect(findSecretShape(example, compiled)?.shape.id).toBe(id);
    });

  it.each(shapes.flatMap((shape) => shape.near_misses))("secretShapes_NearMiss_IsNotCaught: %s", (nearMiss) => {
    expect(findSecretShape(nearMiss, compiled)).toBeNull();
  });

  // Every quantifier is bounded, so a long paste of near starts is scanned through in the composer's own engine.
  it("secretShapes_ALongPasteOfNearStarts_IsNoMatch", () => {
    const long = "a".repeat(200_000) + "eyJ".repeat(50_000) + "sk-".repeat(50_000) + "x://".repeat(30_000);
    expect(findSecretShape(long, compiled)).toBeNull();
  });

  it("secretShapes_AShapeWithAValueGroup_SpansOnlyTheValue_AndTheReferenceReplacesIt", () => {
    const text = "Server=db;Password=Hunter2Hunter2;";

    const match = findSecretShape(text, compiled)!;

    expect(text.slice(match.index, match.index + match.length)).toBe("Hunter2Hunter2");
    expect(withReference(text, match, "DB_PASSWORD")).toBe("Server=db;Password=${DB_PASSWORD};");
  });
});
