"use strict";
// The image carries the template with its dependencies installed in /opt/poc-app; the working tree is a writable
// folder (an emptyDir in the cluster). The first start copies the template there; a restart keeps what was synced.
const fs = require("node:fs");
const path = require("node:path");

const MARKER = "node_modules/.codeably-seeded";

function seedWorkDir(templateDir, workDir) {
  if (fs.existsSync(path.join(workDir, MARKER))) return false;
  fs.cpSync(templateDir, workDir, { recursive: true, verbatimSymlinks: true });
  fs.writeFileSync(path.join(workDir, MARKER), new Date().toISOString());
  return true;
}

module.exports = { seedWorkDir };
