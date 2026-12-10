"use strict";
const { serverOptions, fileRules } = require("../src/vite-child");

// 2026-12-10-0bceb: a broken edit never shows Vite's error overlay in the chat's preview.
test("the preview's Vite server has the error overlay off", () => {
  const server = {};

  expect(serverOptions(server).hmr).toEqual({ server, overlay: false });
});

test("an app config that turns the overlay on is overruled", () => {
  const config = { server: { fs: {}, hmr: { overlay: true } } };

  fileRules.configResolved(config);

  expect(config.server.hmr.overlay).toBe(false);
});
