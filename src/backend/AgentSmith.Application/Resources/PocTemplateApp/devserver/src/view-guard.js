"use strict";
// Only the people codeably lets in see the preview. codeably hands the dashboard an iframe address carrying
// ?codeably_view=<token>, a short-lived token signed with POC_VIEW_KEY; the dev server exchanges it for a cookie
// (Partitioned, SameSite=None, Secure, HttpOnly) that carries its own signed expiry, and answers 403 without one.
//   token  = <exp>.<base64url(HMAC-SHA256(POC_VIEW_KEY, "view:" + exp))>      exp in unix seconds
//   cookie = <exp>.<base64url(HMAC-SHA256(POC_VIEW_KEY, "session:" + exp))>
const crypto = require("node:crypto");

const PARAM = "codeably_view";
const COOKIE = "codeably_view";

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

function cookieOf(header) {
  for (const part of String(header ?? "").split(";")) {
    const [name, ...value] = part.trim().split("=");
    if (name === COOKIE) return value.join("=");
  }
  return null;
}

/** The guard: check(request) answers { pass: true }, { redirect, cookie } or { status, message }. */
function createViewGuard({ key, sessionSeconds, now = () => Math.floor(Date.now() / 1000) }) {
  return {
    check(request) {
      if (!key) return { status: 503, message: "POC_VIEW_KEY is not set, so nobody can be let in." };
      const url = new URL(request.url, "http://preview");
      const token = url.searchParams.get(PARAM);
      if (token !== null) {
        if (!valid(key, "view", token, now())) return { status: 403, message: "This preview link has expired. Open the preview from codeably again." };
        url.searchParams.delete(PARAM);
        const exp = now() + sessionSeconds;
        const cookie = `${COOKIE}=${signed(key, "session", exp)}; Path=/; Max-Age=${sessionSeconds}; HttpOnly; Secure; SameSite=None; Partitioned`;
        // One leading slash: a path such as '/.//evil.com' normalises to '//evil.com', which a browser reads as a host.
        return { redirect: `/${url.pathname.replace(/^\/+/, "")}${url.search}`, cookie };
      }
      if (valid(key, "session", cookieOf(request.headers.cookie), now())) return { pass: true };
      return { status: 403, message: "Open this preview from codeably." };
    },
  };
}

/** The Cookie header without the guard's own cookie, or null when nothing else is left — what the app is handed. */
function withoutGuardCookie(header) {
  if (header === undefined || header === null) return null;
  const rest = String(header).split(";").map((part) => part.trim()).filter((part) => part !== "" && part.split("=")[0] !== COOKIE);
  return rest.length > 0 ? rest.join("; ") : null;
}

module.exports = { createViewGuard, withoutGuardCookie, signed, PARAM, COOKIE };
