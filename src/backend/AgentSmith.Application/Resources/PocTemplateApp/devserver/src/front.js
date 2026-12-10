"use strict";
// The one port of the preview (the guard container): /__codeably/sync takes codeably's pushes and /__codeably/sync/status
// says how the latest one builds (2026-12-10-0bcea), /healthz is open for the platform, and every
// other request passes the view guard first — /api to the api, everything else to Vite. Every answer forbids framing
// by anyone but POC_FRAME_ANCESTORS.
const http = require("node:http");
const { forward, forwardUpgrade } = require("./proxy");
const { STATUS_PATH } = require("./sync");

const SYNC_PATH = "/__codeably/sync";

function createFront({ guard, sync, apiPort, webPort, frameAncestors }) {
  const headers = { "content-security-policy": `frame-ancestors ${frameAncestors}` };
  const portOf = (pathname) => (pathname === "/api" || pathname.startsWith("/api/") || pathname === "/healthz" ? apiPort : webPort);
  const server = http.createServer((request, response) => {
    const pathname = new URL(request.url, "http://preview").pathname;
    for (const [name, value] of Object.entries(headers)) response.setHeader(name, value);
    if (pathname === SYNC_PATH || pathname === STATUS_PATH) return void sync(request, response); // both need the sync token
    if (pathname === "/healthz") return forward(request, response, apiPort, headers);
    const verdict = guard.check(request);
    if (verdict.redirect) {
      response.writeHead(302, { location: verdict.redirect, "set-cookie": verdict.cookie, "cache-control": "no-store" });
      return void response.end();
    }
    if (!verdict.pass) {
      response.writeHead(verdict.status, { "content-type": "text/plain; charset=utf-8" });
      return void response.end(verdict.message);
    }
    forward(request, response, portOf(pathname), headers);
  });
  server.on("upgrade", (request, socket, head) => {
    if (!guard.check(request).pass) return void socket.end("HTTP/1.1 403 Forbidden\r\nConnection: close\r\n\r\n");
    forwardUpgrade(request, socket, head, portOf(new URL(request.url, "http://preview").pathname));
  });
  return server;
}

module.exports = { createFront, SYNC_PATH };
