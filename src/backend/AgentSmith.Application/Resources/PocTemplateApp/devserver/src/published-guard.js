"use strict";
// 2026-12-20-7534a: the guard in front of a published PoC (image poc-guard, role 'published'). A request without a session
// is sent to codeably's sign-in page with a fresh state kept in __Host-codeably-state; codeably sends the browser back to
// /__codeably/callback with a one-time code, which the guard exchanges at codeably's /exchange — proving itself with the key
// derived from POC_GUARD_KEY — for the person, and keeps them in __Host-codeably-session (HttpOnly, Secure, Lax, signed,
// pocs.sign_in.session_hours). Every request it passes carries that person's identity headers and a fresh viewer token.
// A public PoC passes everyone and names nobody. The guard's cookies and every identity header a browser sends are taken
// out before the app sees a request (proxy.js).
const crypto = require("node:crypto");
const { exchangePassword, viewerKey } = require("./guard-keys");
const signedValue = require("./signed-value");
const { cookieOf } = require("./identity");

const CALLBACK_PATH = "/__codeably/callback";
const STATE_COOKIE = "__Host-codeably-state";
const SESSION_COOKIE = "__Host-codeably-session";
const STATE_SECONDS = 600; // how long a sign-in may take between leaving and coming back
const VIEWER_SECONDS = 60;

const cookieLine = (name, value, seconds) => `${name}=${value}; Path=/; Max-Age=${seconds}; HttpOnly; Secure; SameSite=Lax`;
// A path on this host only: one leading '/', then printable ASCII without a second '/' or '\\' first — a tab or control
// character a browser drops could otherwise turn '/\t/evil.com' into '//evil.com', and Node refuses one in a Location.
const safePath = (path) => (typeof path === "string" && /^\/(?![/\\])[\x21-\x7e]*$/.test(path) ? path : "/");
const sameText = (a, b) => {
  const [x, y] = [Buffer.from(String(a ?? "")), Buffer.from(String(b ?? ""))];
  return x.length > 0 && x.length === y.length && crypto.timingSafeEqual(x, y);
};

function createPublishedGuard({ key, pocId, dashboardUrl, isPublic = false, post = postJson, now = () => Math.floor(Date.now() / 1000) }) {
  const viewer = key ? viewerKey(key) : null;
  const dashboard = String(dashboardUrl ?? "").replace(/\/+$/, "");

  function identityOf(session, at) {
    const claims = { poc: pocId, sub: session.sub, name: session.name, exp: at + VIEWER_SECONDS };
    return { person: { id: session.sub, email: session.email, name: session.name }, viewer: signedValue.sign(viewer, "viewer", claims) };
  }

  function signIn(request) {
    const state = crypto.randomBytes(32).toString("base64url");
    const query = new URLSearchParams({ poc: String(pocId), state, return: safePath(request.url) });
    return { redirect: `${dashboard}/poc-sign-in?${query}`, cookies: [cookieLine(STATE_COOKIE, state, STATE_SECONDS)] };
  }

  return {
    callbackPath: CALLBACK_PATH,
    check(request) {
      if (isPublic) return { pass: true };
      if (!key || !pocId || !dashboard) return { status: 503, message: "This PoC's sign-in is not set up (POC_GUARD_KEY, POC_ID, POC_DASHBOARD_URL)." };
      const at = now();
      const session = signedValue.read(viewer, "session", cookieOf(request.headers.cookie, SESSION_COOKIE), at);
      if (session) return { pass: true, identity: identityOf(session, at) };
      if (request.method !== "GET" && request.method !== "HEAD") return { status: 401, message: "Sign in to this PoC first." };
      return signIn(request);
    },
    async callback(request) {
      if (isPublic || !key) return { status: 404, message: "Not found." };
      const url = new URL(request.url, "http://guard");
      const state = url.searchParams.get("state");
      if (!sameText(state, cookieOf(request.headers.cookie, STATE_COOKIE)))
        return { status: 403, message: "This sign-in was not started here. Open the PoC again." };
      const answer = await post(`${dashboard}/api/poc-sign-in/exchange`, `${pocId}:${exchangePassword(key)}`,
        { code: url.searchParams.get("code") ?? "", state });
      const at = now();
      if (!answer || !answer.user || typeof answer.user.id !== "string" || !(answer.expires > at))
        return { status: 403, message: "The sign-in did not complete. Open the PoC again." };
      const session = { sub: answer.user.id, email: answer.user.email ?? null, name: answer.user.name ?? answer.user.id, exp: answer.expires };
      return { redirect: safePath(url.searchParams.get("return")),
        cookies: [cookieLine(SESSION_COOKIE, signedValue.sign(viewer, "session", session), answer.expires - at), cookieLine(STATE_COOKIE, "", 0)] };
    },
  };
}

/** POST a JSON body with Basic credentials; the parsed answer of a 2xx, null otherwise. */
async function postJson(address, credentials, body) {
  try {
    const answer = await fetch(address, {
      method: "POST", redirect: "error", signal: AbortSignal.timeout(10000),
      headers: { "content-type": "application/json", authorization: `Basic ${Buffer.from(credentials, "utf8").toString("base64")}` },
      body: JSON.stringify(body),
    });
    return answer.ok ? await answer.json() : null;
  } catch (error) {
    console.warn(`the sign-in exchange at ${address} failed: ${error.message}`);
    return null;
  }
}

module.exports = { createPublishedGuard, CALLBACK_PATH, STATE_COOKIE, SESSION_COOKIE };
