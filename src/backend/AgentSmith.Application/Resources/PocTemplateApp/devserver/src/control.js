"use strict";
// The app container's side of a sync that changed a package file: POST /install on 127.0.0.1:<controlPort> runs npm
// install in the working tree and restarts the app's processes, answering when that is done. The guard container
// asks it; npm install runs here, where the app's own code runs, never beside the guard's secrets.
const http = require("node:http");

function createControl({ install, restart }) {
  let running = Promise.resolve();
  return http.createServer((request, response) => {
    if (request.method !== "POST" || request.url !== "/install") {
      response.writeHead(404, { "content-type": "text/plain" });
      return void response.end("POST /install only");
    }
    // One install at a time: a second sync's install waits for the first.
    running = running.catch(() => {}).then(async () => {
      try {
        await install();
        restart();
        response.writeHead(200, { "content-type": "text/plain" });
        response.end("installed");
      } catch (error) {
        response.writeHead(500, { "content-type": "text/plain" });
        response.end(String(error?.message ?? error));
      }
    });
  });
}

/** The guard's call: resolves when the app container installed and restarted, rejects naming why not. */
function requestInstall(port) {
  return new Promise((resolve, reject) => {
    const request = http.request({ host: "127.0.0.1", port, method: "POST", path: "/install" }, (response) => {
      let said = "";
      response.on("data", (chunk) => { said += chunk; });
      response.on("end", () => (response.statusCode === 200 ? resolve() : reject(new Error(`npm install in the app container failed: ${said}`))));
    });
    request.on("error", (error) => reject(new Error(`the app container did not answer the install: ${error.message}`)));
    request.end();
  });
}

module.exports = { createControl, requestInstall };
