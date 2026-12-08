"use strict";
// Which names a sync may write or delete: relative paths that stay inside the working tree, outside the folders the
// preview itself manages. A name that is refused names why.
const path = require("node:path");

const MANAGED = new Set(["node_modules", ".git"]);

/** The path normalised to forward slashes without ./ segments, or { refusal } naming why it may not be used. */
function checkedPath(name) {
  if (typeof name !== "string" || name.trim() === "") return { refusal: "an entry has an empty name" };
  if (name.includes("\0")) return { refusal: `'${name}' holds a NUL byte` };
  if (name.includes("\\")) return { refusal: `'${name}' holds a backslash; a sync names paths with /` };
  if (name.startsWith("/") || /^[A-Za-z]:/.test(name)) return { refusal: `'${name}' is absolute; a sync names paths inside the app` };
  const segments = name.split("/").filter((segment) => segment !== "" && segment !== ".");
  if (segments.includes("..")) return { refusal: `'${name}' climbs out with '..'` };
  const managed = segments.find((segment) => MANAGED.has(segment));
  if (managed) return { refusal: `'${name}' lies in ${managed}, which the preview manages itself` };
  if (segments.length === 0) return { refusal: `'${name}' names the app's root folder` };
  return { path: segments.join("/") };
}

/** The absolute path of a checked relative path under root. */
function inside(root, relative) {
  const absolute = path.resolve(root, relative);
  if (!absolute.startsWith(path.resolve(root) + path.sep)) throw new Error(`'${relative}' resolves outside ${root}`);
  return absolute;
}

module.exports = { checkedPath, inside };
