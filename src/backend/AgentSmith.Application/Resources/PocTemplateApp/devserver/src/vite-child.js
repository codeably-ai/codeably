"use strict";
// The web's Vite dev server in middleware mode on 127.0.0.1, with hot reload over the same port, so the front can
// pass both through one public port. The app's own vite.config.ts is loaded; the preview's file rules are not its
// to change: only the working tree may be served, and dotfiles, /proc and /etc never. Every host is allowed: requests
// reach Vite only through the guard, which has let the browser in already, under the host <address>-preview that
// Vite's own host check would refuse.
const http = require("node:http");
const fs = require("node:fs");
const path = require("node:path");
const { pathToFileURL } = require("node:url");

const workDir = process.env.POC_WORK_DIR || "/work";
const port = Number(process.env.POC_WEB_PORT || 5173);
const webDir = path.join(workDir, "web");
const DENY = [".env", ".env.*", "*.{crt,pem,key}", "**/.git/**", ".*", "/proc/**", "/etc/**"];

// The entry Vite's package.json exports for import.
function viteEntry() {
  const folder = path.join(workDir, "node_modules", "vite");
  let entry = JSON.parse(fs.readFileSync(path.join(folder, "package.json"), "utf8")).exports["."];
  while (typeof entry === "object") entry = entry.import ?? entry.default;
  return pathToFileURL(path.join(folder, entry)).href;
}

const fileRules = {
  name: "codeably-preview-file-rules",
  enforce: "post",
  configResolved(config) {
    config.server.fs.strict = true;
    config.server.fs.allow = [workDir];
    config.server.allowedHosts = true;
    // 2026-12-10-0bceb: Vite's error overlay never shows, whatever the app's own config says.
    if (config.server.hmr && typeof config.server.hmr === "object") config.server.hmr.overlay = false;
  },
};

/** The preview's server options over the app's: middleware mode, hot reload on `server` without the error overlay
 * (2026-12-10-0bceb: a broken edit must not show a debug page in the chat), only the working tree served. */
function serverOptions(server) {
  return { middlewareMode: true, hmr: { server, overlay: false }, allowedHosts: true, fs: { strict: true, allow: [workDir], deny: DENY } };
}

async function main() {
  const { createServer } = await import(viteEntry());
  const server = http.createServer();
  const vite = await createServer({
    root: webDir,
    cacheDir: path.join(workDir, "node_modules", ".vite"),
    appType: "spa",
    plugins: [fileRules],
    server: serverOptions(server),
  });
  server.on("request", vite.middlewares);
  server.listen(port, "127.0.0.1");
}

if (require.main === module) {
  main().catch((error) => {
    console.error(error);
    process.exit(1);
  });
}

module.exports = { serverOptions, fileRules };
