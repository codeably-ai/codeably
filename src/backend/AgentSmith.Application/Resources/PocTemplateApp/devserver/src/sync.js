"use strict";
// POST /__codeably/sync: codeably pushes the files that changed as one tar. The request carries the bearer
// POC_SYNC_TOKEN; the tar is bounded by POC_SYNC_MAX_BYTES; it may hold regular files and folders only, each inside
// the working tree, and one entry named DELETE_LIST listing paths to remove, one per line. Every entry is checked
// before anything is written, so a refused tar changes nothing. A changed package.json or package-lock.json runs
// npm install, then the app restarts.
const crypto = require("node:crypto");
const fs = require("node:fs/promises");
const path = require("node:path");
const { parseTar, TarError } = require("./tar");
const { checkedPath, inside } = require("./sync-paths");

const DELETE_LIST = ".codeably-sync-delete";
const PACKAGE_FILES = new Set(["package.json", "package-lock.json"]);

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

/** What a tar asks for: { writes: [{ path, data }], folders: [path], deletes: [path] }, or a SyncRefusal. */
function planOf(entries) {
  const plan = { writes: [], folders: [], deletes: [] };
  for (const entry of entries) {
    if (entry.kind !== "file" && entry.kind !== "directory")
      throw new SyncRefusal(400, `'${entry.path}' is a ${entry.kind}; a sync carries regular files and folders only`);
    const checked = checkedPath(entry.path);
    if (checked.refusal) throw new SyncRefusal(400, checked.refusal);
    if (checked.path === DELETE_LIST) plan.deletes.push(...deletesIn(entry.data));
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

async function apply(plan, root) {
  const targets = [...plan.folders, ...plan.writes.map((w) => w.path), ...plan.deletes].map((p) => inside(root, p));
  for (const target of targets) await assertParentInside(root, target);
  for (const folder of plan.folders) await fs.mkdir(inside(root, folder), { recursive: true });
  for (const write of plan.writes) {
    const target = inside(root, write.path);
    await fs.mkdir(path.dirname(target), { recursive: true });
    if ((await fs.lstat(target).catch(() => null))?.isSymbolicLink()) await fs.unlink(target);
    await fs.writeFile(target, write.data, { mode: 0o644 });
  }
  for (const gone of plan.deletes) await fs.rm(inside(root, gone), { recursive: true, force: true });
}

function touchesPackages(plan) {
  return [...plan.writes.map((w) => w.path), ...plan.deletes].some((p) => PACKAGE_FILES.has(path.posix.basename(p)));
}

/** The handler of POST /__codeably/sync. `install` runs npm install and resolves when it is done; `restart` restarts
 *  the app's processes. */
function createSyncHandler({ root, token, maxBytes, install, restart }) {
  return async function sync(request, response) {
    try {
      if (request.method !== "POST") throw new SyncRefusal(405, "the sync takes POST only");
      if (!token) throw new SyncRefusal(503, "POC_SYNC_TOKEN is not set, so the sync is off");
      if (!tokenMatches(request.headers.authorization, token)) throw new SyncRefusal(401, "the sync token is missing or wrong");
      const body = await readBounded(request, maxBytes);
      if (body === null)
        throw new SyncRefusal(413, `the sync is over POC_SYNC_MAX_BYTES (${maxBytes} bytes), the bound on one sync's tar`);
      const plan = planOf(parseTar(body));
      await apply(plan, root);
      const installed = touchesPackages(plan);
      if (installed) { await install(); restart(); }
      send(response, 200, { written: plan.writes.length, deleted: plan.deletes.length, installed });
    } catch (error) {
      if (error instanceof TarError) return send(response, 400, { error: error.message });
      if (error instanceof SyncRefusal) return send(response, error.status, { error: error.message });
      send(response, 500, { error: String(error?.message ?? error) });
    }
  };
}

function send(response, status, body) {
  response.writeHead(status, { "content-type": "application/json", ...(status === 413 ? { connection: "close" } : {}) });
  response.end(JSON.stringify(body));
}

module.exports = { createSyncHandler, planOf, DELETE_LIST };
