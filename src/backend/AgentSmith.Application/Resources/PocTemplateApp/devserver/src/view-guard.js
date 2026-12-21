"use strict";
// Only the people codeably lets in see the preview. codeably hands the dashboard an iframe address carrying
// ?codeably_view=<token>, a short-lived token signed with POC_VIEW_KEY; the dev server exchanges it for a cookie
// (Partitioned, SameSite=None, Secure, HttpOnly) that carries its own signed expiry, and answers 403 without one.
//   token  = <exp>.<base64url(HMAC-SHA256(POC_VIEW_KEY, "view:" + exp))>      exp in unix seconds
//   cookie = <exp>.<base64url(HMAC-SHA256(POC_VIEW_KEY, "session:" + exp))>
// 2026-12-20-7534a: the address may carry a second parameter, codeably_viewer — the maker who opened it, signed by codeably
// with the viewer key derived from POC_VIEW_KEY (signed-value.js, purpose 'maker'); a guard before this one ignores it.
// Its maker is kept in a second cookie for the session, and every request the guard passes carries a fresh
// x-codeably-viewer naming them, signed with the same viewer key. An address without it works as before, naming nobody.
const crypto = require("node:crypto");
const { viewerKey } = require("./guard-keys");
const signedValue = require("./signed-value");
const { cookieOf } = require("./identity");

const PARAM = "codeably_view";
const COOKIE = "codeably_view";
const MAKER_PARAM = "codeably_viewer";
const MAKER_COOKIE = "codeably_viewer";
const VIEWER_SECONDS = 60;

function signature(key, purpose, exp) {
  return crypto.createHmac("sha256", key).update(`${purpose}:${exp}`).digest("base64url");
}

function signed(key, purpose, exp) {
  return `${exp}.${signature(key, purpose, exp)}`;
}

function valid(key, purpose, value, now) {
  const [exp, presented, extra] = String(value ?? "").split(".");
  if (extra !== undefined || !/^\d+$/.test(exp ?? "") || Number(exp) < now) return false;
  const expected = Buffer.from(signature(key, purpose, exp));
  const given = Buffer.from(presented ?? "");
  return given.length === expected.length && crypto.timingSafeEqual(given, expected);
}

const cookieLine = (name, value, seconds) =>
  `${name}=${value}; Path=/; Max-Age=${seconds}; HttpOnly; Secure; SameSite=None; Partitioned`;

/** The guard: check(request) answers { pass: true, identity? }, { redirect, cookies } or { status, message }. */
function createViewGuard({ key, sessionSeconds, now = () => Math.floor(Date.now() / 1000) }) {
  const viewer = key ? viewerKey(key) : null;

  function enter(url, at) {
    url.searchParams.delete(PARAM);
    const maker = signedValue.read(viewer, "maker", url.searchParams.get(MAKER_PARAM), at);
    url.searchParams.delete(MAKER_PARAM);
    const exp = at + sessionSeconds;
    const cookies = [cookieLine(COOKIE, signed(key, "session", exp), sessionSeconds)];
    // No maker named: an earlier maker's cookie in this browser is cleared, so nobody is named in their place.
    cookies.push(maker ? cookieLine(MAKER_COOKIE, signedValue.sign(viewer, "maker-session", { ...maker, exp }), sessionSeconds) : cookieLine(MAKER_COOKIE, "", 0));
    // One leading slash: a path such as '/.//evil.com' normalises to '//evil.com', which a browser reads as a host.
    return { redirect: `/${url.pathname.replace(/^\/+/, "")}${url.search}`, cookies };
  }

  function identity(header, at) {
    const maker = signedValue.read(viewer, "maker-session", cookieOf(header, MAKER_COOKIE), at);
    if (!maker) return undefined;
    const claims = { poc: maker.poc, sub: maker.sub, name: maker.name, exp: at + VIEWER_SECONDS };
    return { viewer: signedValue.sign(viewer, "viewer", claims) };
  }

  return {
    check(request) {
      if (!key) return { status: 503, message: "POC_VIEW_KEY is not set, so nobody can be let in." };
      const url = new URL(request.url, "http://preview");
      const token = url.searchParams.get(PARAM);
      const at = now();
      if (token !== null) {
        if (!valid(key, "view", token, at)) return { status: 403, message: "This preview link has expired. Open the preview from codeably again." };
        return enter(url, at);
      }
      if (valid(key, "session", cookieOf(request.headers.cookie, COOKIE), at)) return { pass: true, identity: identity(request.headers.cookie, at) };
      return { status: 403, message: "Open this preview from codeably." };
    },
  };
}

module.exports = { createViewGuard, signed, PARAM, COOKIE, MAKER_PARAM, MAKER_COOKIE };
