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

// 2026-12-10-0bceb: the person in the chat never sees an error page.
describe("a document request the app cannot serve", () => {
  let failing;
  let status;

  beforeEach(async () => {
    status = 500;
    failing = http.createServer((request, response) => { response.writeHead(status, { "content-type": "text/plain" }); response.end("Error: stack trace at App.tsx:12"); });
    await new Promise((resolve) => failing.listen(0, "127.0.0.1", resolve));
  });

  afterEach(async () => { await new Promise((resolve) => failing.close(resolve)); });

  async function through(port, accept) {
    const server = http.createServer((request, response) => forward(request, response, port, { "x-frame": "kept" }));
    await new Promise((resolve) => server.listen(0, "127.0.0.1", resolve));
    try {
      const answer = await fetch(`http://127.0.0.1:${server.address().port}/`, { headers: { accept } });
      return { status: answer.status, text: await answer.text(), frame: answer.headers.get("x-frame") };
    } finally {
      await new Promise((resolve) => server.close(resolve));
    }
  }

  test("a 5xx from the app becomes the neutral page, 200, no error text", async () => {
    const answer = await through(failing.address().port, "text/html,application/xhtml+xml");

    expect(answer.status).toBe(200);
    expect(answer.text).toContain("Updating the app");
    expect(answer.text).not.toContain("stack trace");
    expect(answer.frame).toBe("kept");
  });

  test("a restarting app (nothing listening) gives a document the neutral page", async () => {
    const port = failing.address().port;
    await new Promise((resolve) => failing.close(resolve));
    failing = http.createServer();
    await new Promise((resolve) => failing.listen(0, "127.0.0.1", resolve));

    const answer = await through(port, "text/html");

    expect(answer.status).toBe(200);
    expect(answer.text).toContain("Updating the app");
  });

  test("a request that is not a document keeps the app's status", async () => {
    const answer = await through(failing.address().port, "application/json");

    expect(answer.status).toBe(500);
  });

  test("a 401 or 403 is passed through unchanged", async () => {
    status = 403;
    const answer = await through(failing.address().port, "text/html");

    expect(answer.status).toBe(403);
  });
});
