"use strict";
const { createFront } = require("../src/front");

// 2026-12-10-0bcea: the sync status goes to the sync handler (which asks the sync token), never past the view guard.
test("the sync and its status reach the sync handler, not the view guard", async () => {
  const seen = [];
  const guard = { check: () => ({ pass: false, status: 403, message: "guarded" }) };
  const sync = (request, response) => { seen.push(request.url); response.writeHead(204); response.end(); };
  const front = createFront({ guard, sync, apiPort: 1, webPort: 1, frameAncestors: "'none'" });
  await new Promise((resolve) => front.listen(0, "127.0.0.1", resolve));
  const base = `http://127.0.0.1:${front.address().port}`;

  const answers = [await fetch(`${base}/__codeably/sync/status`), await fetch(`${base}/__codeably/sync`, { method: "POST" }), await fetch(`${base}/`)];

  expect(answers.map((a) => a.status)).toEqual([204, 204, 403]);
  expect(seen).toEqual(["/__codeably/sync/status", "/__codeably/sync"]);
  await new Promise((resolve) => front.close(resolve));
});
