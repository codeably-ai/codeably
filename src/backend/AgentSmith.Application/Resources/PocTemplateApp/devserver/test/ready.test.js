"use strict";
const http = require("node:http");
const { waitForApp } = require("../src/ready");

function serve(status) {
  const server = http.createServer((request, response) => { response.writeHead(status); response.end(); });
  return new Promise((resolve) => server.listen(0, "127.0.0.1", () => resolve(server)));
}

const close = (server) => new Promise((resolve) => server.close(resolve));

test("ready when the web and the api answer below 500", async () => {
  const [web, api] = [await serve(200), await serve(404)];

  await expect(waitForApp({ webPort: web.address().port, apiPort: api.address().port })()).resolves.toBeUndefined();
  await Promise.all([close(web), close(api)]);
});

test("gives up naming the ports when the app never answers", async () => {
  const web = await serve(502);

  const ready = waitForApp({ webPort: web.address().port, apiPort: 1, probeEveryMs: 10, giveUpMs: 50 });

  await expect(ready()).rejects.toThrow(`ports ${web.address().port} and 1`);
  await close(web);
});
