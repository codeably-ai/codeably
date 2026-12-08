"use strict";
// Forwards a request, or a websocket upgrade (Vite's hot reload), to one of the app's processes on 127.0.0.1 — the app
// container's, beside the guard in the same pod. The guard's own cookie never reaches the app: the app's code must not
// learn the session that lets a browser into the preview.
const http = require("node:http");
const net = require("node:net");
const { withoutGuardCookie } = require("./view-guard");

/** The request's headers as the app is handed them: the guard's cookie taken out of Cookie. */
function appHeaders(headers) {
  const copy = { ...headers };
  const cookie = withoutGuardCookie(copy.cookie);
  if (cookie === null) delete copy.cookie;
  else copy.cookie = cookie;
  return copy;
}

/** The raw header lines of an upgrade as the app is handed them, Cookie without the guard's cookie. */
function appRawHeaders(rawHeaders) {
  const lines = [];
  for (let i = 0; i < rawHeaders.length; i += 2) {
    const [name, value] = [rawHeaders[i], rawHeaders[i + 1]];
    if (name.toLowerCase() !== "cookie") { lines.push(`${name}: ${value}`); continue; }
    const kept = withoutGuardCookie(value);
    if (kept !== null) lines.push(`${name}: ${kept}`);
  }
  return lines;
}

function forward(request, response, port, headers) {
  const upstream = http.request(
    { host: "127.0.0.1", port, method: request.method, path: request.url, headers: appHeaders(request.headers) },
    (answer) => {
      response.writeHead(answer.statusCode ?? 502, { ...answer.headers, ...headers });
      answer.pipe(response);
    });
  upstream.on("error", () => {
    if (!response.headersSent) response.writeHead(502, { "content-type": "text/plain", ...headers });
    response.end("The app is starting or restarting; try again in a moment.");
  });
  request.pipe(upstream);
}

function forwardUpgrade(request, socket, head, port) {
  const upstream = net.connect(port, "127.0.0.1", () => {
    const lines = [`${request.method} ${request.url} HTTP/${request.httpVersion}`, ...appRawHeaders(request.rawHeaders)];
    upstream.write(lines.join("\r\n") + "\r\n\r\n");
    if (head.length > 0) upstream.write(head);
    socket.pipe(upstream).pipe(socket);
  });
  upstream.on("error", () => socket.destroy());
  socket.on("error", () => upstream.destroy());
}

module.exports = { forward, forwardUpgrade, appHeaders, appRawHeaders };
