"use strict";
// Forwards a request, or a websocket upgrade (Vite's hot reload), to one of the app's processes on 127.0.0.1 — the app
// container's, beside the guard in the same pod. The guard's own cookie never reaches the app: the app's code must not
// learn the session that lets a browser into the preview. 2026-12-10-0bceb: a page the browser would show — a document
// request the app answers with a 5xx, or cannot answer because it restarts — gets a neutral page that reloads itself,
// never an error text: the person in the chat sees the app or "being updated", nothing else.
// 2026-12-20-7534a: every identity header a request carries is taken out (identity.js), so none the browser sends reaches
// the app, and the guard's own identity headers and viewer token are put in; both apply to upgrades as well.
const http = require("node:http");
const net = require("node:net");
const { isStripped, withoutGuardCookies, addedHeaders } = require("./identity");

/** The request's headers as the app is handed them: identity headers out, the guard's cookies out of Cookie, the
 *  guard's identity in. */
function appHeaders(headers, identity) {
  const copy = {};
  for (const [name, value] of Object.entries(headers)) if (!isStripped(name)) copy[name] = value;
  const cookie = withoutGuardCookies(copy.cookie);
  if (cookie === null) delete copy.cookie;
  else copy.cookie = cookie;
  return { ...copy, ...addedHeaders(identity) };
}

/** The raw header lines of an upgrade as the app is handed them, under the same rule. */
function appRawHeaders(rawHeaders, identity) {
  const lines = [];
  for (let i = 0; i < rawHeaders.length; i += 2) {
    const [name, value] = [rawHeaders[i], rawHeaders[i + 1]];
    if (isStripped(name)) continue;
    if (name.toLowerCase() !== "cookie") { lines.push(`${name}: ${value}`); continue; }
    const kept = withoutGuardCookies(value);
    if (kept !== null) lines.push(`${name}: ${kept}`);
  }
  for (const [name, value] of Object.entries(addedHeaders(identity))) lines.push(`${name}: ${value}`);
  return lines;
}

const UPDATING = `<!doctype html><html><head><meta charset="utf-8"><meta http-equiv="refresh" content="2">
<meta name="viewport" content="width=device-width,initial-scale=1"><title>Updating</title>
<style>html,body{height:100%;margin:0}body{display:grid;place-items:center;font:15px system-ui,sans-serif;color:#888;background:transparent}
.s{width:28px;height:28px;border:3px solid #8884;border-top-color:#888;border-radius:50%;animation:r .9s linear infinite;margin:0 auto 12px}
@keyframes r{to{transform:rotate(360deg)}}</style></head><body><div><div class="s"></div>Updating the app…</div></body></html>`;

/** A request whose answer the browser shows as a page: a GET or HEAD that accepts text/html. */
function isDocument(request) {
  return (request.method === "GET" || request.method === "HEAD") && /text\/html/i.test(request.headers.accept ?? "");
}

/** The neutral page, 200 and never cached, in place of an error a document request would show. */
function updating(response, headers) {
  response.writeHead(200, { ...headers, "content-type": "text/html; charset=utf-8", "cache-control": "no-store" });
  response.end(UPDATING);
}

function forward(request, response, port, headers, identity) {
  const document = isDocument(request);
  let upstream;
  try {
    upstream = sendToApp(request, port, identity, document, response, headers);
  } catch (error) {
    // A request Node will not send (a header it refuses) is this request's failure, never the whole guard's.
    console.warn(`a request to the app could not be sent: ${error.message}`);
    response.writeHead(502, { "content-type": "text/plain", ...headers });
    return void response.end("The request could not be passed to the app.");
  }
  upstream.on("error", () => {
    if (response.headersSent) return response.end();
    if (document) return updating(response, headers);
    response.writeHead(502, { "content-type": "text/plain", ...headers });
    response.end("The app is starting or restarting; try again in a moment.");
  });
  request.pipe(upstream);
}

function sendToApp(request, port, identity, document, response, headers) {
  return http.request(
    { host: "127.0.0.1", port, method: request.method, path: request.url, headers: appHeaders(request.headers, identity) },
    (answer) => {
      const status = answer.statusCode ?? 502;
      if (document && status >= 500) {
        answer.resume();
        return updating(response, headers);
      }
      response.writeHead(status, { ...answer.headers, ...headers });
      answer.pipe(response);
    });
}

function forwardUpgrade(request, socket, head, port, identity) {
  const upstream = net.connect(port, "127.0.0.1", () => {
    const lines = [`${request.method} ${request.url} HTTP/${request.httpVersion}`, ...appRawHeaders(request.rawHeaders, identity)];
    upstream.write(lines.join("\r\n") + "\r\n\r\n");
    if (head.length > 0) upstream.write(head);
    socket.pipe(upstream).pipe(socket);
  });
  upstream.on("error", () => socket.destroy());
  socket.on("error", () => upstream.destroy());
}

module.exports = { forward, forwardUpgrade, appHeaders, appRawHeaders, isDocument };
