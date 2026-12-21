"use strict";
// What the preview's platform hands the dev server, read once. The two secrets are handed to the guard container only
// (codeably's preview chart); childEnv leaves them out of the app's processes all the same, and the guard removes
// them from its own environment after reading them.

// 2026-12-20-7534a: and POC_GUARD_KEY, which only the published guard is handed.
const SECRETS = ["POC_SYNC_TOKEN", "POC_VIEW_KEY", "POC_GUARD_KEY"];
const DEFAULT_SYNC_MAX_BYTES = 26214400; // 25 MB unless the platform sets POC_SYNC_MAX_BYTES
const DEFAULT_VIEW_SESSION_SECONDS = 28800; // 8 hours unless the platform sets POC_VIEW_SESSION_SECONDS
const DEFAULT_APP_PORT = 3000; // the published app's port beside the guard unless the platform sets POC_APP_PORT

function positive(value, fallback) {
  const number = Number(value);
  return Number.isInteger(number) && number > 0 ? number : fallback;
}

function readSettings(env) {
  return Object.freeze({
    workDir: env.POC_WORK_DIR || "/work",
    templateDir: env.POC_TEMPLATE_DIR || "/opt/poc-app",
    port: positive(env.PORT, 8080),
    apiPort: 3000,
    webPort: 5173,
    controlPort: 3999,
    syncToken: env.POC_SYNC_TOKEN || "",
    viewKey: env.POC_VIEW_KEY || "",
    syncMaxBytes: positive(env.POC_SYNC_MAX_BYTES, DEFAULT_SYNC_MAX_BYTES),
    viewSessionSeconds: positive(env.POC_VIEW_SESSION_SECONDS, DEFAULT_VIEW_SESSION_SECONDS),
    frameAncestors: env.POC_FRAME_ANCESTORS || "'none'",
    // 2026-12-20-7534a: the published guard's settings (codeably's guarded chart sets them).
    guardKey: env.POC_GUARD_KEY || "",
    pocId: positive(env.POC_ID, 0),
    dashboardUrl: env.POC_DASHBOARD_URL || "",
    appPort: positive(env.POC_APP_PORT, DEFAULT_APP_PORT),
    isPublic: String(env.POC_GUARD_PUBLIC ?? "").trim().toLowerCase() === "true",
  });
}

/** The environment of the app's processes: everything but the secrets. */
function childEnv(env) {
  const copy = { ...env };
  for (const name of SECRETS) delete copy[name];
  return copy;
}

module.exports = { readSettings, childEnv, SECRETS };
