"use strict";
// Forwards a request, or a websocket upgrade (Vite's hot reload), to one of the app's processes on 127.0.0.1.
const http = require("node:http");
const net = require("node:net");

function forward(request, response, port, headers) {
  const upstream = http.request(
    { host: "127.0.0.1", port, method: request.method, path: request.url, headers: request.headers },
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
    const lines = [`${request.method} ${request.url} HTTP/${request.httpVersion}`];
    for (let i = 0; i < request.rawHeaders.length; i += 2) lines.push(`${request.rawHeaders[i]}: ${request.rawHeaders[i + 1]}`);
    upstream.write(lines.join("\r\n") + "\r\n\r\n");
    if (head.length > 0) upstream.write(head);
    socket.pipe(upstream).pipe(socket);
  });
  upstream.on("error", () => socket.destroy());
  socket.on("error", () => upstream.destroy());
}

module.exports = { forward, forwardUpgrade };
