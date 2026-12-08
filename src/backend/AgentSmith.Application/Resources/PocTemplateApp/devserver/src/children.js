"use strict";
// The app's two development processes — the api under nest --watch and the web under Vite — started, restarted
// after npm install, and started again when one ends on its own.
const { spawn } = require("node:child_process");
const path = require("node:path");

const RESPAWN_MS = 1000;

function createChildren({ workDir, env, apiPort, webPort }) {
  const specs = [
    { name: "api", args: [path.join(workDir, "node_modules/@nestjs/cli/bin/nest.js"), "start", "--watch", "--preserveWatchOutput"],
      cwd: path.join(workDir, "api"), env: { ...env, PORT: String(apiPort) } },
    { name: "web", args: [path.join(__dirname, "vite-child.js")],
      cwd: path.join(workDir, "web"), env: { ...env, POC_WORK_DIR: workDir, POC_WEB_PORT: String(webPort) } },
  ];
  const running = new Map();
  let stopping = false;

  function launch(spec) {
    const child = spawn(process.execPath, spec.args, { cwd: spec.cwd, env: spec.env, stdio: "inherit" });
    running.set(spec.name, child);
    child.on("exit", () => {
      if (running.get(spec.name) !== child || stopping) return;
      running.delete(spec.name);
      setTimeout(() => { if (!stopping && !running.has(spec.name)) launch(spec); }, RESPAWN_MS);
    });
  }

  function stop() {
    for (const child of running.values()) child.kill("SIGTERM");
    running.clear();
  }

  return {
    start() { stopping = false; specs.forEach(launch); },
    restart() { stop(); specs.forEach(launch); },
    stop() { stopping = true; stop(); },
  };
}

module.exports = { createChildren };
