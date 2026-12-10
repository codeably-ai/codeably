"use strict";
const fs = require("node:fs");
const http = require("node:http");
const os = require("node:os");
const path = require("node:path");
const { createSyncHandler, DELETE_LIST, REPLACE } = require("../src/sync");
const { tarOf } = require("./tar-builder");

const TOKEN = "sync-token-for-tests";
let root;
let server;
let installs;

function start(maxBytes = 64 * 1024, { install = async () => { installs += 1; }, ready } = {}) {
  installs = 0;
  const handler = createSyncHandler({ root, token: TOKEN, maxBytes, install, ready });
  server = http.createServer(handler);
  return new Promise((resolve) => server.listen(0, "127.0.0.1", resolve));
}

function post(body, token = TOKEN) {
  const { port } = server.address();
  return fetch(`http://127.0.0.1:${port}/__codeably/sync`, {
    method: "POST",
    headers: { "content-type": "application/x-tar", ...(token ? { authorization: `Bearer ${token}` } : {}) },
    body,
  }).then(async (response) => ({ status: response.status, body: await response.json() }));
}

function status(token = TOKEN) {
  const { port } = server.address();
  return fetch(`http://127.0.0.1:${port}/__codeably/sync/status`, { headers: token ? { authorization: `Bearer ${token}` } : {} })
    .then(async (response) => ({ status: response.status, body: await response.json() }));
}

async function restart(options) {
  await new Promise((resolve) => server.close(resolve));
  await start(64 * 1024, options);
}

const read = (relative) => fs.readFileSync(path.join(root, relative), "utf8");
const exists = (relative) => fs.existsSync(path.join(root, relative));

beforeEach(async () => {
  root = fs.mkdtempSync(path.join(os.tmpdir(), "poc-sync-"));
  fs.mkdirSync(path.join(root, "web/src"), { recursive: true });
  fs.writeFileSync(path.join(root, "web/src/old.ts"), "old");
  fs.writeFileSync(path.join(root, "web/src/keep.ts"), "keep");
  await start();
});

afterEach(async () => {
  await new Promise((resolve) => server.close(resolve));
  fs.rmSync(root, { recursive: true, force: true });
});

test("writes the files of the tar and applies the delete list", async () => {
  const answer = await post(tarOf([
    { path: "web/src/App.tsx", data: "export const App = 1;" },
    { path: "api/src/new/deep.ts", data: "deep" },
    { path: DELETE_LIST, data: "web/src/old.ts\n" },
  ]));

  expect(answer).toEqual({ status: 202, body: { written: 2, deleted: 1, installed: false, revision: 1 } });
  expect(read("web/src/App.tsx")).toBe("export const App = 1;");
  expect(read("api/src/new/deep.ts")).toBe("deep");
  expect(exists("web/src/old.ts")).toBe(false);
  expect(read("web/src/keep.ts")).toBe("keep");
});

test("a wrong token is refused and nothing is written", async () => {
  const answer = await post(tarOf([{ path: "web/src/App.tsx", data: "x" }]), "not-the-token");

  expect(answer.status).toBe(401);
  expect(exists("web/src/App.tsx")).toBe(false);
});

test("a missing token is refused", async () => {
  expect((await post(tarOf([{ path: "a.ts", data: "x" }]), null)).status).toBe(401);
});

test("a tar over the bound is refused naming POC_SYNC_MAX_BYTES", async () => {
  const answer = await post(tarOf([{ path: "big.txt", data: "x".repeat(70 * 1024) }]));

  expect(answer.status).toBe(413);
  expect(answer.body.error).toContain("POC_SYNC_MAX_BYTES (65536 bytes)");
  expect(exists("big.txt")).toBe(false);
});

test.each([
  [{ path: "link", flag: "2", link: "/etc/passwd" }, "is a symlink"],
  [{ path: "hard", flag: "1", link: "web/src/keep.ts" }, "is a hardlink"],
  [{ path: "../outside.txt", data: "x" }, "climbs out with '..'"],
  [{ path: "web/../../outside.txt", data: "x" }, "climbs out with '..'"],
  [{ path: "/etc/passwd", data: "x" }, "is absolute"],
  [{ path: "node_modules/vite/index.js", data: "x" }, "lies in node_modules"],
])("a hostile entry is refused and nothing of the tar is written (%o)", async (hostile, why) => {
  const answer = await post(tarOf([{ path: "web/src/App.tsx", data: "first" }, hostile]));

  expect(answer.status).toBe(400);
  expect(answer.body.error).toContain(why);
  expect(exists("web/src/App.tsx")).toBe(false);
  expect(fs.existsSync(path.join(path.dirname(root), "outside.txt"))).toBe(false);
});

test("a delete list climbing out is refused", async () => {
  const answer = await post(tarOf([{ path: DELETE_LIST, data: "../../etc/passwd\n" }]));

  expect(answer.status).toBe(400);
  expect(answer.body.error).toContain("the delete list");
});

test("a write under a link the app made that leads out is refused", async () => {
  const outside = fs.mkdtempSync(path.join(os.tmpdir(), "poc-outside-"));
  fs.symlinkSync(outside, path.join(root, "escape"));

  const answer = await post(tarOf([{ path: "escape/x.txt", data: "x" }]));

  expect(answer.status).toBe(400);
  expect(fs.existsSync(path.join(outside, "x.txt"))).toBe(false);
  fs.rmSync(outside, { recursive: true, force: true });
});

test("a changed package.json has the app container install and restart", async () => {
  const answer = await post(tarOf([{ path: "web/package.json", data: "{}" }]));

  expect(answer.body.installed).toBe(true);
  expect(installs).toBe(1);
});

test("a package.json pushed again unchanged installs nothing", async () => {
  await post(tarOf([{ path: "web/package.json", data: "{}" }]));
  const answer = await post(tarOf([{ path: "web/package.json", data: "{}" }]));

  expect(answer.body.installed).toBe(false);
  expect(installs).toBe(1);
});

test("a replace deletes every file the push does not hold, and leaves what npm and a build generate", async () => {
  fs.mkdirSync(path.join(root, "node_modules/vite"), { recursive: true });
  fs.writeFileSync(path.join(root, "node_modules/vite/index.js"), "vite");
  fs.mkdirSync(path.join(root, "api/dist"), { recursive: true });
  fs.writeFileSync(path.join(root, "api/dist/main.js"), "built");
  fs.writeFileSync(path.join(root, "web/src/tokens.css"), ":root{}");

  const answer = await post(tarOf([{ path: REPLACE, data: "" }, { path: "web/src/keep.ts", data: "kept" }]));

  expect(answer.status).toBe(202);
  expect(answer.body.deleted).toBe(1);
  expect(exists("web/src/old.ts")).toBe(false);
  expect(read("web/src/keep.ts")).toBe("kept");
  expect([exists("node_modules/vite/index.js"), exists("api/dist/main.js"), exists("web/src/tokens.css")]).toEqual([true, true, true]);
});

test("without the replace entry a push deletes nothing it does not name", async () => {
  await post(tarOf([{ path: "web/src/keep.ts", data: "kept" }]));

  expect(read("web/src/old.ts")).toBe("old");
});

// 2026-12-10-0bcea: the sync answers before the app is built; its status says when it is.
test("a push answers 202 before the install ends, and the status goes building, then ready", async () => {
  let finish;
  await restart({ install: () => new Promise((resolve) => { finish = resolve; }) });

  const answer = await post(tarOf([{ path: "web/package.json", data: "{\"a\":1}" }]));

  expect(answer.status).toBe(202);
  expect(answer.body.installed).toBe(true);
  expect((await status()).body).toEqual({ state: "building", revision: 1, error: null });
  finish();
  await new Promise((resolve) => setImmediate(resolve));
  expect((await status()).body).toEqual({ state: "ready", revision: 1, error: null });
});

test("a failed install leaves the status failed, naming why", async () => {
  await restart({ install: async () => { throw new Error("npm install ended with 1"); } });

  await post(tarOf([{ path: "web/package.json", data: "{\"b\":1}" }]));
  await new Promise((resolve) => setImmediate(resolve));

  expect((await status()).body).toEqual({ state: "failed", revision: 1, error: "npm install ended with 1" });
});

test("the status waits for the app to answer", async () => {
  let up;
  await restart({ ready: () => new Promise((resolve) => { up = resolve; }) });

  await post(tarOf([{ path: "web/src/App.tsx", data: "x" }]));
  expect((await status()).body.state).toBe("building");
  up();
  await new Promise((resolve) => setImmediate(resolve));
  expect((await status()).body.state).toBe("ready");
});

test("an older push finishing late does not mark a newer one ready", async () => {
  const ups = [];
  await restart({ ready: () => new Promise((resolve) => { ups.push(resolve); }) });

  await post(tarOf([{ path: "a.ts", data: "1" }]));
  await post(tarOf([{ path: "a.ts", data: "2" }]));
  ups[0]();
  await new Promise((resolve) => setImmediate(resolve));

  expect((await status()).body).toEqual({ state: "building", revision: 2, error: null });
});

test("the status needs the sync token", async () => {
  expect((await status(null)).status).toBe(401);
  expect((await status("not-the-token")).status).toBe(401);
});
