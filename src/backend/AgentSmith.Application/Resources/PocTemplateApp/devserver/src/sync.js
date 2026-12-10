"use strict";
// POST /__codeably/sync: codeably pushes the files that changed as one tar. The request carries the bearer
// POC_SYNC_TOKEN; the tar is bounded by POC_SYNC_MAX_BYTES; it may hold regular files and folders only, each inside
// the working tree, and one entry named DELETE_LIST listing paths to remove, one per line. A tar carrying the entry
// REPLACE is the whole folder: every file of the working tree it does not hold is deleted, except what npm and a build
// generate (GENERATED, the template's .gitignore). Every entry is checked before anything is written, so a refused tar
// changes nothing. A package.json or package-lock.json whose content changed runs npm install, then the app restarts.
const crypto = require("node:crypto");
const fs = require("node:fs/promises");
const path = require("node:path");
const { parseTar, TarError } = require("./tar");
const { checkedPath, inside } = require("./sync-paths");

const DELETE_LIST = ".codeably-sync-delete";
const REPLACE = ".codeably-sync-replace";
const PACKAGE_FILES = new Set(["package.json", "package-lock.json"]);
// What a whole-folder sync leaves in place: what npm, Vite and nest generate in the working tree (the template's
// .gitignore), never part of a push.
const GENERATED_SEGMENTS = new Set(["node_modules", ".git", "dist"]);
const GENERATED_FILES = new Set(["web/src/tokens.css"]);

class SyncRefusal extends Error {
  constructor(status, message) {
    super(message);
    this.status = status;
  }
}

function tokenMatches(header, token) {
  const presented = /^Bearer (.+)$/.exec(header ?? "")?.[1] ?? "";
  const digest = (value) => crypto.createHash("sha256").update(value).digest();
  return crypto.timingSafeEqual(digest(presented), digest(token));
}

function readBounded(request, maxBytes) {
  return new Promise((resolve, reject) => {
    if (Number(request.headers["content-length"] ?? 0) > maxBytes) return resolve(null);
    const chunks = [];
    let total = 0;
    request.on("data", (chunk) => {
      total += chunk.length;
      if (total > maxBytes) { request.removeAllListeners("data"); request.pause(); resolve(null); return; }
      chunks.push(chunk);
    });
    request.on("end", () => resolve(Buffer.concat(chunks)));
    request.on("error", reject);
  });
}

/** What a tar asks for: { writes: [{ path, data }], folders: [path], deletes: [path], replace }, or a SyncRefusal. */
function planOf(entries) {
  const plan = { writes: [], folders: [], deletes: [], replace: false };
  for (const entry of entries) {
    if (entry.kind !== "file" && entry.kind !== "directory")
      throw new SyncRefusal(400, `'${entry.path}' is a ${entry.kind}; a sync carries regular files and folders only`);
    const checked = checkedPath(entry.path);
    if (checked.refusal) throw new SyncRefusal(400, checked.refusal);
    if (checked.path === DELETE_LIST) plan.deletes.push(...deletesIn(entry.data));
    else if (checked.path === REPLACE) plan.replace = true;
    else if (entry.kind === "directory") plan.folders.push(checked.path);
    else plan.writes.push({ path: checked.path, data: entry.data });
  }
  return plan;
}

function deletesIn(data) {
  return data.toString("utf8").split("\n").map((line) => line.replace(/\r$/, "")).filter((line) => line !== "").map((line) => {
    const checked = checkedPath(line);
    if (checked.refusal) throw new SyncRefusal(400, `the delete list: ${checked.refusal}`);
    return checked.path;
  });
}

// The folder that will hold `target` must resolve inside root, symlinks followed, so no link the app made leads out.
async function assertParentInside(root, target) {
  let folder = path.dirname(target);
  while (!(await exists(folder))) folder = path.dirname(folder);
  const real = await fs.realpath(folder);
  const realRoot = await fs.realpath(root);
  if (real !== realRoot && !real.startsWith(realRoot + path.sep))
    throw new SyncRefusal(400, `'${path.relative(root, target)}' lies under a link that leads out of the app`);
}

async function exists(file) {
  try { await fs.lstat(file); return true; } catch { return false; }
}

function generated(relative) {
  return GENERATED_FILES.has(relative) || relative.split("/").some((segment) => GENERATED_SEGMENTS.has(segment)) || relative.endsWith(".tsbuildinfo");
}

// Every file under root (relative, forward slashes) that is not generated; links are listed, never followed.
async function filesUnder(root, relative = "") {
  const found = [];
  for (const entry of await fs.readdir(path.join(root, relative), { withFileTypes: true })) {
    const name = relative ? `${relative}/${entry.name}` : entry.name;
    if (generated(name)) continue;
    if (entry.isDirectory()) found.push(...(await filesUnder(root, name)));
    else found.push(name);
  }
  return found;
}

// A replace deletes what the push does not hold; the deletes join the plan, so they are checked like a delete list.
async function withReplaced(plan, root) {
  if (!plan.replace) return plan;
  const kept = new Set(plan.writes.map((w) => w.path));
  const gone = (await filesUnder(root)).filter((file) => !kept.has(file) && !plan.deletes.includes(file));
  return { ...plan, deletes: [...plan.deletes, ...gone] };
}

async function sameContent(target, data) {
  const current = await fs.readFile(target).catch(() => null);
  return current !== null && current.equals(data);
}

/** Applies the plan; answers whether a package file's content changed. */
async function apply(plan, root) {
  const targets = [...plan.folders, ...plan.writes.map((w) => w.path), ...plan.deletes].map((p) => inside(root, p));
  for (const target of targets) await assertParentInside(root, target);
  let packages = plan.deletes.some((p) => PACKAGE_FILES.has(path.posix.basename(p)));
  for (const folder of plan.folders) await fs.mkdir(inside(root, folder), { recursive: true });
  for (const write of plan.writes) {
    const target = inside(root, write.path);
    if (PACKAGE_FILES.has(path.posix.basename(write.path)) && !(await sameContent(target, write.data))) packages = true;
    await fs.mkdir(path.dirname(target), { recursive: true });
    if ((await fs.lstat(target).catch(() => null))?.isSymbolicLink()) await fs.unlink(target);
    await fs.writeFile(target, write.data, { mode: 0o644 });
  }
  for (const gone of plan.deletes) await fs.rm(inside(root, gone), { recursive: true, force: true });
  return packages;
}

/** The handler of POST /__codeably/sync and GET /__codeably/sync/status. 2026-12-10-0bcea: a POST writes the tar, then
 *  answers 202 at once — npm install (when a package file changed) and the app's restart run after the answer, and
 *  `ready` resolves once the app answers again. The status says where the latest sync is: building, ready or failed
 *  (with why), and its revision, so codeably's wake waits for the app instead of holding one request open. `install`
 *  has the app container run npm install and restart the app's processes. Both paths need the sync token. */
function createSyncHandler({ root, token, maxBytes, install, ready = async () => {} }) {
  const status = { state: "ready", revision: 0, error: null };

  async function build(revision, installed) {
    try {
      if (installed) await install();
      await ready();
      if (status.revision === revision) Object.assign(status, { state: "ready", error: null });
    } catch (error) {
      if (status.revision === revision) Object.assign(status, { state: "failed", error: String(error?.message ?? error) });
    }
  }

  return async function sync(request, response) {
    try {
      const statusAsked = new URL(request.url, "http://preview").pathname === STATUS_PATH;
      if (statusAsked ? request.method !== "GET" : request.method !== "POST")
        throw new SyncRefusal(405, statusAsked ? "the sync status takes GET only" : "the sync takes POST only");
      if (!token) throw new SyncRefusal(503, "POC_SYNC_TOKEN is not set, so the sync is off");
      if (!tokenMatches(request.headers.authorization, token)) throw new SyncRefusal(401, "the sync token is missing or wrong");
      if (statusAsked) return send(response, 200, { ...status });
      const body = await readBounded(request, maxBytes);
      if (body === null)
        throw new SyncRefusal(413, `the sync is over POC_SYNC_MAX_BYTES (${maxBytes} bytes), the bound on one sync's tar`);
      const plan = await withReplaced(planOf(parseTar(body)), root);
      const installed = await apply(plan, root);
      const revision = status.revision + 1;
      Object.assign(status, { state: "building", revision, error: null });
      send(response, 202, { written: plan.writes.length, deleted: plan.deletes.length, installed, revision });
      await build(revision, installed);
    } catch (error) {
      if (error instanceof TarError) return send(response, 400, { error: error.message });
      if (error instanceof SyncRefusal) return send(response, error.status, { error: error.message });
      send(response, 500, { error: String(error?.message ?? error) });
    }
  };
}

const STATUS_PATH = "/__codeably/sync/status";

function send(response, status, body) {
  response.writeHead(status, { "content-type": "application/json", ...(status === 413 ? { connection: "close" } : {}) });
  response.end(JSON.stringify(body));
}

module.exports = { createSyncHandler, planOf, DELETE_LIST, REPLACE, STATUS_PATH };
