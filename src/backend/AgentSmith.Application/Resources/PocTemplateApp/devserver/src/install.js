"use strict";
// npm install in the working tree, after a sync changed a package.json or the lockfile. It needs the npm registry,
// as building the app does.
const { spawn } = require("node:child_process");

function npmInstall(workDir, env) {
  return new Promise((resolve, reject) => {
    const child = spawn("npm", ["install", "--no-audit", "--no-fund"], { cwd: workDir, env, stdio: ["ignore", "pipe", "pipe"] });
    let output = "";
    const keep = (chunk) => { output = (output + chunk).slice(-4000); process.stdout.write(chunk); };
    child.stdout.on("data", keep);
    child.stderr.on("data", keep);
    child.on("error", reject);
    child.on("exit", (code) => (code === 0 ? resolve() : reject(new Error(`npm install ended with ${code}: ${output}`))));
  });
}

module.exports = { npmInstall };
