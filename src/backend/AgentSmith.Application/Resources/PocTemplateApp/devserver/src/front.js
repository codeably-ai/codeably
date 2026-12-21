"use strict";
// The one port of the preview (the guard container): /__codeably/sync takes codeably's pushes and /__codeably/sync/status
// says how the latest one builds (2026-12-10-0bcea), /healthz is open for the platform, and every
// other request passes the view guard first — /api to the api, everything else to Vite. Every answer forbids framing
// by anyone but POC_FRAME_ANCESTORS.
// 2026-12-20-7534a: the same front serves a published PoC's guard (no sync, one app port, its sign-in callback). On both,
// a request with an unsafe method or an upgrade that another site's page sent — its Origin another host, or
// Sec-Fetch-Site neither same-origin nor none — is refused 403 before the guard, so no other site acts as the viewer.
const http = require("node:http");
const { forward, forwardUpgrade } = require("./proxy");
const { STATUS_PATH } = require("./sync");

const SYNC_PATH = "/__codeably/sync";
const SAFE = new Set(["GET", "HEAD", "OPTIONS"]);

/** Whether another site's page sent this request: unsafe methods and upgrades only. */
function isCrossSite(request, upgrade = false) {
  if (!upgrade && SAFE.has(request.method)) return false;
  const origin = request.headers.origin;
  if (origin !== undefined && origin !== `https://${request.headers.host}` && origin !== `http://${request.headers.host}`) return true;
  const site = request.headers["sec-fetch-site"];
  return site !== undefined && site !== "same-origin" && site !== "none";
}

/** The request's path, or null for a target no URL parses (such as '//'), which is answered 400 rather than thrown. */
function pathOf(url) {
  try {
    return new URL(url, "http://preview").pathname;
  } catch {
    return null;
  }
}

function answerVerdict(response, verdict) {
  if (verdict.redirect) {
    response.writeHead(302, { location: verdict.redirect, "set-cookie": verdict.cookies ?? [], "cache-control": "no-store" });
    return void response.end();
  }
  response.writeHead(verdict.status, { "content-type": "text/plain; charset=utf-8", "cache-control": "no-store" });
  response.end(verdict.message);
}

function createFront({ guard, sync, apiPort, webPort, appPort, frameAncestors }) {
  const headers = frameAncestors ? { "content-security-policy": `frame-ancestors ${frameAncestors}` } : {};
  const portOf = (pathname) => appPort
    ?? (pathname === "/api" || pathname.startsWith("/api/") || pathname === "/healthz" ? apiPort : webPort);
  const server = http.createServer((request, response) => {
    const pathname = pathOf(request.url);
    for (const [name, value] of Object.entries(headers)) response.setHeader(name, value);
    if (pathname === null) return answerVerdict(response, { status: 400, message: "Bad request." });
    if (sync && (pathname === SYNC_PATH || pathname === STATUS_PATH)) return void sync(request, response); // both need the sync token
    // The published guard answers its own health: the app's /healthz would otherwise be open to anyone.
    if (pathname === "/healthz") return appPort ? answerVerdict(response, { status: 200, message: "ok" }) : forward(request, response, portOf(pathname), headers);
    if (isCrossSite(request)) return answerVerdict(response, { status: 403, message: "Refused: sent from another site." });
    if (guard.callback && pathname === guard.callbackPath) {
      const failed = () => !response.headersSent && answerVerdict(response, { status: 502, message: "The sign-in did not complete. Open the PoC again." });
      return void guard.callback(request).then((verdict) => answerVerdict(response, verdict)).catch(failed);
    }
    const verdict = guard.check(request);
    if (!verdict.pass) return answerVerdict(response, verdict);
    forward(request, response, portOf(pathname), headers, verdict.identity);
  });
  server.on("upgrade", (request, socket, head) => {
    const pathname = pathOf(request.url);
    if (pathname === null) return void socket.end("HTTP/1.1 400 Bad Request\r\nConnection: close\r\n\r\n");
    const verdict = isCrossSite(request, true) ? { pass: false } : guard.check(request);
    if (!verdict.pass) return void socket.end("HTTP/1.1 403 Forbidden\r\nConnection: close\r\n\r\n");
    forwardUpgrade(request, socket, head, portOf(pathname), verdict.identity);
  });
  return server;
}

module.exports = { createFront, isCrossSite, SYNC_PATH };
