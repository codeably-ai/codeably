"use strict";
// 2026-12-10-0bcea: whether the app answers again after a sync — the web (Vite) and the api (nest --watch) each give
// any answer below 500 on 127.0.0.1. A sync that changed no package file finds both up at once; after npm install the
// restarted processes take a while.
const http = require("node:http");

const PROBE_EVERY_MS = 500; // not a limit: how often the guard asks the app's ports while it restarts
const GIVE_UP_MS = 300000; // not a limit: codeably's pocs.preview.wake_deadline_seconds ends the wait first

function answers(port, path) {
  return new Promise((resolve) => {
    const request = http.get({ host: "127.0.0.1", port, path, timeout: 2000 }, (response) => {
      response.resume();
      resolve(response.statusCode < 500);
    });
    request.on("timeout", () => request.destroy());
    request.on("error", () => resolve(false));
  });
}

function waitForApp({ webPort, apiPort, probeEveryMs = PROBE_EVERY_MS, giveUpMs = GIVE_UP_MS }) {
  return async function ready() {
    const until = Date.now() + giveUpMs;
    for (;;) {
      if ((await answers(webPort, "/")) && (await answers(apiPort, "/healthz"))) return;
      if (Date.now() >= until) throw new Error(`the app did not answer on ports ${webPort} and ${apiPort} within ${giveUpMs / 1000} s`);
      await new Promise((resolve) => setTimeout(resolve, probeEveryMs));
    }
  };
}

module.exports = { waitForApp };
