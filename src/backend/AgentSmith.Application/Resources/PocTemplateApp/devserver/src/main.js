"use strict";
// codeably's live preview of the app (Dockerfile.dev). Not part of the app: the published image never carries it.
// One image, three roles, each a container of the preview pod (codeably's preview chart):
//   seed  — the init container: copies the template into the working tree /work once.
//   guard — the dev server in front: the view guard, POST /__codeably/sync writing into /work, the proxy to the app.
//           It alone is handed POC_SYNC_TOKEN and POC_VIEW_KEY.
//   app   — nest --watch and Vite on 127.0.0.1, and npm install when a sync changed a package file. It is handed no
//           secret of the preview, and as a container of its own it cannot see the guard's processes or environment.
// 2026-12-20-7534a: one more role, in its own image (poc-guard, devserver/Dockerfile):
//   published — the guard in front of a published PoC: the sign-in, the identity headers, the proxy to the app's port.
//           It alone is handed POC_GUARD_KEY.
const { readSettings, childEnv, SECRETS } = require("./settings");

const role = process.argv[2];

function seed(settings) {
  const { seedWorkDir } = require("./seed");
  seedWorkDir(settings.templateDir, settings.workDir);
}

function guard(settings) {
  const { createSyncHandler } = require("./sync");
  const { createViewGuard } = require("./view-guard");
  const { createFront } = require("./front");
  const { requestInstall } = require("./control");
  const { waitForApp } = require("./ready");
  for (const name of SECRETS) delete process.env[name];
  const sync = createSyncHandler({
    root: settings.workDir,
    token: settings.syncToken,
    maxBytes: settings.syncMaxBytes,
    install: () => requestInstall(settings.controlPort),
    ready: waitForApp({ webPort: settings.webPort, apiPort: settings.apiPort }),
  });
  const viewGuard = createViewGuard({ key: settings.viewKey, sessionSeconds: settings.viewSessionSeconds });
  const front = createFront({ guard: viewGuard, sync, apiPort: settings.apiPort, webPort: settings.webPort, frameAncestors: settings.frameAncestors });
  front.listen(settings.port, "0.0.0.0", () => console.log(`codeably preview guard listening on ${settings.port}`));
  for (const signal of ["SIGTERM", "SIGINT"]) process.on(signal, () => { front.close(); process.exit(0); });
}

function app(settings) {
  const { createChildren } = require("./children");
  const { npmInstall } = require("./install");
  const { createControl } = require("./control");
  const env = childEnv(process.env);
  const children = createChildren({ workDir: settings.workDir, env, apiPort: settings.apiPort, webPort: settings.webPort });
  children.start();
  const control = createControl({ install: () => npmInstall(settings.workDir, env), restart: () => children.restart() });
  control.listen(settings.controlPort, "127.0.0.1");
  for (const signal of ["SIGTERM", "SIGINT"]) process.on(signal, () => { children.stop(); control.close(); process.exit(0); });
}

function published(settings) {
  const { createPublishedGuard } = require("./published-guard");
  const { createFront } = require("./front");
  for (const name of SECRETS) delete process.env[name];
  const guard = createPublishedGuard({ key: settings.guardKey, pocId: settings.pocId, dashboardUrl: settings.dashboardUrl, isPublic: settings.isPublic });
  const front = createFront({ guard, appPort: settings.appPort });
  front.listen(settings.port, "0.0.0.0", () => console.log(`codeably guard listening on ${settings.port}`));
  for (const signal of ["SIGTERM", "SIGINT"]) process.on(signal, () => { front.close(); process.exit(0); });
}

const roles = { seed, guard, app, published };
if (!roles[role]) {
  console.error(`Name a role: node main.js ${Object.keys(roles).join("|")} (got '${role ?? ""}').`);
  process.exit(2);
}
roles[role](readSettings(process.env));
