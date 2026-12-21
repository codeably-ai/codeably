"use strict";
// 2026-12-20-7534a: the published guard in front of an app, end to end over real sockets: what the app is handed, what is
// refused before it, and the sign-in round trip with codeably's exchange stood in for.
const http = require("node:http");
const net = require("node:net");
const { createFront } = require("../src/front");
const { createPublishedGuard, STATE_COOKIE, SESSION_COOKIE } = require("../src/published-guard");
const { createViewGuard, signed } = require("../src/view-guard");
const { viewerKey, exchangePassword } = require("../src/guard-keys");
const signedValue = require("../src/signed-value");

const KEY = "guard-key-for-tests";
const NOW = 1_800_000_000;
let app, front, seen, posts, exchangeAnswer;

async function listen(server) { await new Promise((resolve) => server.listen(0, "127.0.0.1", resolve)); return server.address().port; }
async function close(server) { await new Promise((resolve) => server.close(resolve)); }

function request(port, { method = "GET", path = "/", headers = {} } = {}) {
  return new Promise((resolve, reject) => {
    const req = http.request({ host: "127.0.0.1", port, method, path, headers }, (res) => {
      let body = ""; res.on("data", (c) => (body += c)); res.on("end", () => resolve({ status: res.statusCode, headers: res.headers, body }));
    });
    req.on("error", reject); req.end();
  });
}

const sessionCookie = (claims = { sub: "sub-1", email: "ada@example.test", name: "Ada", exp: NOW + 3600 }) =>
  `${SESSION_COOKIE}=${signedValue.sign(viewerKey(KEY), "session", claims)}`;

beforeEach(async () => {
  seen = null; posts = []; exchangeAnswer = { user: { id: "sub-1", email: "ada@example.test", name: "Ada" }, expires: NOW + 3600 };
  app = http.createServer((req, res) => { seen = req.headers; res.end("app"); });
  app.on("upgrade", (req, socket) => { seen = req.headers; socket.end("HTTP/1.1 101 Switching Protocols\r\nConnection: Upgrade\r\nUpgrade: websocket\r\n\r\n"); });
  const post = async (address, credentials, body) => { posts.push({ address, credentials, body }); return exchangeAnswer; };
  const guard = createPublishedGuard({ key: KEY, pocId: 7, dashboardUrl: "https://codeably.test/", post, now: () => NOW });
  front = createFront({ guard, appPort: await listen(app) });
  await listen(front);
});

afterEach(async () => { await close(front); await close(app); });

const port = () => front.address().port;

test("without a session a page is sent to codeably's sign-in with a state cookie", async () => {
  const answer = await request(port(), { path: "/orders?x=1" });

  expect(answer.status).toBe(302);
  const location = new URL(answer.headers.location);
  expect(`${location.origin}${location.pathname}`).toBe("https://codeably.test/poc-sign-in");
  expect(location.searchParams.get("poc")).toBe("7");
  expect(location.searchParams.get("return")).toBe("/orders?x=1");
  expect(answer.headers["set-cookie"][0]).toMatch(new RegExp(`^${STATE_COOKIE}=${location.searchParams.get("state")}; Path=/; Max-Age=600; HttpOnly; Secure; SameSite=Lax$`));
  expect(seen).toBeNull();
});

test("an identity header sent by the browser never reaches the app, with dashes or underscores", async () => {
  await request(port(), { headers: { cookie: sessionCookie(), X_Forwarded_User: "mallory", "x-forwarded-email": "m@evil.test", "X-Codeably-Viewer": "forged", "X_FORWARDED_PREFERRED_USERNAME": "M" } });

  expect(seen["x-forwarded-user"]).toBe("sub-1");
  expect(seen["x-forwarded-email"]).toBe("ada@example.test");
  expect(seen["x-forwarded-preferred-username"]).toBe("Ada");
  expect(Object.keys(seen).filter((name) => name.includes("_"))).toEqual([]);
  expect(signedValue.read(viewerKey(KEY), "viewer", seen["x-codeably-viewer"], NOW)).toEqual({ poc: 7, sub: "sub-1", name: "Ada", exp: NOW + 60 });
});

test("the guard's cookies are taken out of Cookie and the app keeps its own", async () => {
  await request(port(), { headers: { cookie: `theme=dark; ${sessionCookie()}; ${STATE_COOKIE}=s; codeably_view=1.a` } });

  expect(seen.cookie).toBe("theme=dark");
});

test("an upgrade is guarded and stripped like a request", async () => {
  const lines = await new Promise((resolve, reject) => {
    const socket = net.connect(port(), "127.0.0.1", () => socket.write(["GET /ws HTTP/1.1", "Host: poc.test", "Connection: Upgrade",
      "Upgrade: websocket", "X_Forwarded_User: mallory", `Cookie: ${sessionCookie()}`, "", ""].join("\r\n")));
    let text = ""; socket.on("data", (c) => { text += c; if (text.includes("\r\n\r\n")) { socket.destroy(); resolve(text); } });
    socket.on("error", reject);
  });

  expect(lines).toMatch(/^HTTP\/1.1 101/);
  expect(seen["x-forwarded-user"]).toBe("sub-1");
  expect(seen.cookie).toBeUndefined();
});

test("an upgrade without a session, or from another site, is refused", async () => {
  const upgrade = (extra) => new Promise((resolve) => {
    const socket = net.connect(port(), "127.0.0.1", () => socket.write(["GET /ws HTTP/1.1", "Host: poc.test", "Connection: Upgrade",
      "Upgrade: websocket", ...extra, "", ""].join("\r\n")));
    let text = ""; socket.on("data", (c) => (text += c)); socket.on("close", () => resolve(text));
  });

  expect(await upgrade([])).toMatch(/^HTTP\/1.1 403/);
  expect(await upgrade([`Cookie: ${sessionCookie()}`, "Origin: https://evil.test"])).toMatch(/^HTTP\/1.1 403/);
  expect(seen).toBeNull();
});

test("a POST another site's page sends is refused before the guard; the PoC's own passes", async () => {
  const headers = { cookie: sessionCookie(), host: "poc.test" };

  expect((await request(port(), { method: "POST", headers: { ...headers, origin: "https://evil.test" } })).status).toBe(403);
  expect((await request(port(), { method: "POST", headers: { ...headers, "sec-fetch-site": "cross-site" } })).status).toBe(403);
  expect(seen).toBeNull();
  expect((await request(port(), { method: "POST", headers: { ...headers, origin: "https://poc.test", "sec-fetch-site": "same-origin" } })).status).toBe(200);
});

test("a callback whose state is not this browser's is refused without asking codeably", async () => {
  const answer = await request(port(), { path: "/__codeably/callback?code=c&state=other&return=/", headers: { cookie: `${STATE_COOKIE}=mine` } });

  expect(answer.status).toBe(403);
  expect(posts).toEqual([]);
});

test("a callback exchanges the code once and sets the session", async () => {
  const answer = await request(port(), { path: "/__codeably/callback?code=c1&state=s1&return=//evil.test/x", headers: { cookie: `${STATE_COOKIE}=s1` } });

  expect(answer.status).toBe(302);
  expect(answer.headers.location).toBe("/");
  expect(posts).toEqual([{ address: "https://codeably.test/api/poc-sign-in/exchange", credentials: `7:${exchangePassword(KEY)}`, body: { code: "c1", state: "s1" } }]);
  const session = answer.headers["set-cookie"][0];
  expect(session).toMatch(new RegExp(`^${SESSION_COOKIE}=v1\\.[\\w-]+\\.[\\w-]+; Path=/; Max-Age=3600; HttpOnly; Secure; SameSite=Lax$`));
  expect(answer.headers["set-cookie"][1]).toMatch(new RegExp(`^${STATE_COOKIE}=; Path=/; Max-Age=0`));
  await request(port(), { headers: { cookie: session.split(";")[0] } });
  expect(seen["x-forwarded-user"]).toBe("sub-1");
});

test("a return with a control character or a second slash goes to the root, and the guard keeps serving", async () => {
  for (const back of ["/%01", "/%09/evil.test", "/\\evil.test"]) {
    const answer = await request(port(), { path: `/__codeably/callback?code=c&state=s1&return=${back}`, headers: { cookie: `${STATE_COOKIE}=s1` } });
    expect([answer.status, answer.headers.location]).toEqual([302, "/"]);
  }
});

test("a request target no URL parses is answered 400, and the guard keeps serving", async () => {
  expect((await request(port(), { path: "//" })).status).toBe(400);
  expect((await request(port(), { path: "/", headers: { cookie: sessionCookie() } })).status).toBe(200);
});

test("a name with control characters reaches the app as spaces", async () => {
  await request(port(), { headers: { cookie: sessionCookie({ sub: "sub-1", name: "A\u0001d\u007fa", exp: NOW + 3600 }) } });

  expect(seen["x-forwarded-preferred-username"]).toBe("A d a");
});

test("the published guard answers /healthz itself, never the app", async () => {
  const answer = await request(port(), { path: "/healthz" });

  expect([answer.status, answer.body]).toEqual([200, "ok"]);
  expect(seen).toBeNull();
});

test("an expired or refused code sets no session", async () => {
  exchangeAnswer = null;
  const refused = await request(port(), { path: "/__codeably/callback?code=old&state=s1", headers: { cookie: `${STATE_COOKIE}=s1` } });
  exchangeAnswer = { user: { id: "sub-1", name: "Ada" }, expires: NOW - 1 };
  const expired = await request(port(), { path: "/__codeably/callback?code=old&state=s1", headers: { cookie: `${STATE_COOKIE}=s1` } });

  expect([refused.status, expired.status]).toEqual([403, 403]);
  expect(refused.headers["set-cookie"]).toBeUndefined();
  expect(expired.headers["set-cookie"]).toBeUndefined();
});

test("a session cookie signed with another key, or for another purpose, is no session", async () => {
  const forged = `${SESSION_COOKIE}=${signedValue.sign(viewerKey("other"), "session", { sub: "x", name: "x", exp: NOW + 60 })}`;
  const viewerAsSession = `${SESSION_COOKIE}=${signedValue.sign(viewerKey(KEY), "viewer", { sub: "x", name: "x", exp: NOW + 60 })}`;

  expect((await request(port(), { headers: { cookie: forged } })).status).toBe(302);
  expect((await request(port(), { headers: { cookie: viewerAsSession } })).status).toBe(302);
});

test("a public PoC passes everyone, names nobody and still strips identity headers", async () => {
  const open = createFront({ guard: createPublishedGuard({ key: KEY, pocId: 7, dashboardUrl: "https://codeably.test", isPublic: true }), appPort: app.address().port });
  const openPort = await listen(open);
  try {
    const answer = await request(openPort, { headers: { "x-forwarded-user": "mallory" } });
    expect(answer.status).toBe(200);
    expect(seen["x-forwarded-user"]).toBeUndefined();
    expect(seen["x-codeably-viewer"]).toBeUndefined();
  } finally { await close(open); }
});

describe("the preview guard", () => {
  const VIEW = "view-key-for-tests";
  const guard = createViewGuard({ key: VIEW, sessionSeconds: 3600, now: () => NOW });
  const ask = (url, cookie) => guard.check({ url, headers: cookie ? { cookie } : {} });

  test("an old preview address without a maker still opens, names nobody and clears an earlier maker", () => {
    const entered = ask(`/?codeably_view=${signed(VIEW, "view", NOW + 60)}`);
    const verdict = ask("/", entered.cookies[0].split(";")[0]);

    expect(entered.cookies).toHaveLength(2);
    expect(entered.cookies[1]).toMatch(/^codeably_viewer=; Path=\/; Max-Age=0;/);
    expect(verdict.pass).toBe(true);
    expect(verdict.identity).toBeUndefined();
  });

  test("a maker codeably signed is kept for the session and named to the app", () => {
    const maker = signedValue.sign(viewerKey(VIEW), "maker", { poc: 7, sub: "sub-1", name: "Ada", exp: NOW + 120 });
    const entered = ask(`/?codeably_view=${signed(VIEW, "view", NOW + 60)}&codeably_viewer=${maker}`);
    const verdict = ask("/", entered.cookies.map((c) => c.split(";")[0]).join("; "));

    expect(entered.redirect).toBe("/");
    expect(signedValue.read(viewerKey(VIEW), "viewer", verdict.identity.viewer, NOW)).toEqual({ poc: 7, sub: "sub-1", name: "Ada", exp: NOW + 60 });
  });

  test("a maker signed with another key is ignored", () => {
    const maker = signedValue.sign(viewerKey("other"), "maker", { poc: 7, sub: "sub-1", name: "Ada", exp: NOW + 120 });

    expect(ask(`/?codeably_view=${signed(VIEW, "view", NOW + 60)}&codeably_viewer=${maker}`).cookies[1]).toMatch(/^codeably_viewer=; Path=\/; Max-Age=0;/);
  });
});

// The same token codeably's PocViewerTokensTests reads: both sides sign and read one format.
test("the viewer token format matches codeably's", () => {
  expect(signedValue.sign(viewerKey(KEY), "viewer", { poc: 7, sub: "sub-1", name: "Ada", exp: NOW + 60 })).toBe(
    "v1.eyJwb2MiOjcsInN1YiI6InN1Yi0xIiwibmFtZSI6IkFkYSIsImV4cCI6MTgwMDAwMDA2MH0.WVtLcUC7hv-CmA8xxxO6MwGfcusL2dhpuj37s4Gf14I");
});

// The same password codeably's PocGuardKeysTests derives: the exchange proves the guard with one derivation on both sides.
test("the exchange password matches codeably's", () => {
  expect(exchangePassword(KEY)).toBe("BKzYPPmxpr-DrwC2s0ZA3L6R0XeBA4L88Y1UwOlIrbA");
});

test("the identity headers fixed in the guard are the template's", () => {
  const { IDENTITY } = require("../src/identity");

  expect(IDENTITY).toEqual(require("../../api/src/auth/sign-in-headers.json"));
});
