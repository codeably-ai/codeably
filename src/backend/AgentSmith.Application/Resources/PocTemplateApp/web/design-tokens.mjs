// The look comes from DESIGN.md at the root of the app: the colors block of its frontmatter becomes CSS custom
// properties in src/tokens.css, written before every build and again whenever DESIGN.md changes while developing.
// A key ending in -light is the light-mode value of the key without it (app-ground-light for app-ground).
import { readFileSync, writeFileSync } from "node:fs";
import { resolve } from "node:path";

const LIGHT = "-light";

/** The colors of a DESIGN.md frontmatter, as name -> value. */
export function colorsOf(markdown) {
  const frontmatter = /^---\r?\n([\s\S]*?)\r?\n---/.exec(markdown)?.[1] ?? "";
  const colors = {};
  let inColors = false;
  for (const line of frontmatter.split(/\r?\n/)) {
    if (/^\S/.test(line)) inColors = /^colors:\s*$/.test(line);
    const entry = inColors && /^\s+([A-Za-z0-9-]+):\s*["']?(#[0-9A-Fa-f]{3,8}|[a-z]+\([^)]*\))["']?\s*$/.exec(line);
    if (entry) colors[entry[1]] = entry[2];
  }
  return colors;
}

/** The CSS for those colors: the dark values on :root, the -light values for a light colour scheme. */
export function cssOf(colors) {
  const dark = Object.entries(colors).filter(([name]) => !name.endsWith(LIGHT));
  const light = Object.entries(colors).filter(([name]) => name.endsWith(LIGHT) && colors[name.slice(0, -LIGHT.length)]);
  const block = (entries, strip) => entries.map(([name, value]) => `  --${strip ? name.slice(0, -LIGHT.length) : name}: ${value};`).join("\n");
  const css = [`/* Generated from DESIGN.md by design-tokens.mjs; edit DESIGN.md, not this file. */`, `:root {\n${block(dark, false)}\n}`];
  if (light.length > 0) css.push(`@media (prefers-color-scheme: light) {\n  :root {\n${block(light, true).replace(/^/gm, "  ")}\n  }\n}`);
  return css.join("\n") + "\n";
}

/** A Vite plugin writing `output` from `design` (both relative to the web folder). */
export function designTokens(design, output) {
  let source;
  let target;
  const write = () => writeFileSync(target, cssOf(colorsOf(readFileSync(source, "utf8"))));
  return {
    name: "design-tokens",
    configResolved(config) {
      source = resolve(config.root, design);
      target = resolve(config.root, output);
      write();
    },
    configureServer(server) {
      server.watcher.add(source);
      server.watcher.on("change", (file) => { if (resolve(file) === source) write(); });
    },
  };
}
