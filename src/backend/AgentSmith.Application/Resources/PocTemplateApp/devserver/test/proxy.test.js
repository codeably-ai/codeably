"use strict";
const http = require("node:http");
const { forward } = require("../src/proxy");

let app;
let front;
let seen;

beforeEach(async () => {
  app = http.createServer((request, response) => { seen = request.headers; response.end("ok"); });
  await new Promise((resolve) => app.listen(0, "127.0.0.1", resolve));
  front = http.createServer((request, response) => forward(request, response, app.address().port, {}));
  await new Promise((resolve) => front.listen(0, "127.0.0.1", resolve));
});

afterEach(async () => {
  await new Promise((resolve) => front.close(resolve));
  await new Promise((resolve) => app.close(resolve));
});

test("the app never sees the codeably_view cookie, and keeps its own", async () => {
  await fetch(`http://127.0.0.1:${front.address().port}/page`, { headers: { cookie: "theme=dark; codeably_view=123.abc" } });

  expect(seen.cookie).toBe("theme=dark");
});

test("a request carrying only the guard's cookie reaches the app with none", async () => {
  await fetch(`http://127.0.0.1:${front.address().port}/page`, { headers: { cookie: "codeably_view=123.abc" } });

  expect(seen.cookie).toBeUndefined();
});
