"use strict";
// codeably's live preview of the app (Dockerfile.dev). Not part of the app: the published image never carries it.
const { readSettings, childEnv, SECRETS } = require("./settings");
const { seedWorkDir } = require("./seed");
const { createChildren } = require("./children");
const { npmInstall } = require("./install");
const { createSyncHandler } = require("./sync");
const { createViewGuard } = require("./view-guard");
const { createFront } = require("./front");

const settings = readSettings(process.env);
const env = childEnv(process.env);
for (const name of SECRETS) delete process.env[name];

seedWorkDir(settings.templateDir, settings.workDir);
const children = createChildren({ workDir: settings.workDir, env, apiPort: settings.apiPort, webPort: settings.webPort });
children.start();

const sync = createSyncHandler({
  root: settings.workDir,
  token: settings.syncToken,
  maxBytes: settings.syncMaxBytes,
  install: () => npmInstall(settings.workDir, env),
  restart: () => children.restart(),
});
const guard = createViewGuard({ key: settings.viewKey, sessionSeconds: settings.viewSessionSeconds });
const front = createFront({ guard, sync, apiPort: settings.apiPort, webPort: settings.webPort, frameAncestors: settings.frameAncestors });
front.listen(settings.port, "0.0.0.0", () => console.log(`codeably preview listening on ${settings.port}`));

for (const signal of ["SIGTERM", "SIGINT"]) process.on(signal, () => { children.stop(); front.close(); process.exit(0); });
