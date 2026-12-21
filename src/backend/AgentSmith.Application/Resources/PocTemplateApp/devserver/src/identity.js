"use strict";
// 2026-12-20-7534a: what the guard takes out of every request and upgrade before the app sees it, and what it puts in.
// Out: every header whose name — lower-cased, '_' read as '-' (WSGI and CGI read X_Forwarded_User as X-Forwarded-User) — is
// one of the template's identity headers (api/src/auth/sign-in-headers.json, fixed here in the image) or x-codeably-viewer,
// and the guard's own cookies from Cookie. In: the signed-in person's headers and a fresh viewer token.
const IDENTITY = { id: "x-forwarded-user", email: "x-forwarded-email", name: "x-forwarded-preferred-username" };
const VIEWER = "x-codeably-viewer";
const STRIPPED = new Set([...Object.values(IDENTITY), VIEWER]);
const COOKIES = new Set(["codeably_view", "codeably_viewer", "__Host-codeably-session", "__Host-codeably-state"]);

const isStripped = (name) => STRIPPED.has(String(name).toLowerCase().replace(/_/g, "-"));

/** The Cookie header without the guard's cookies, or null when nothing else is left. */
function withoutGuardCookies(header) {
  if (header === undefined || header === null) return null;
  const rest = String(header).split(";").map((part) => part.trim())
    .filter((part) => part !== "" && !COOKIES.has(part.split("=")[0]));
  return rest.length > 0 ? rest.join("; ") : null;
}

// A header carries bytes: a value is put on the wire as its UTF-8 bytes, which is what a proxy in front sends too. A
// control character (a claim may hold one) becomes a space: Node refuses it in a header, and CR or LF would end the line.
const wire = (value) => Buffer.from(String(value), "utf8").toString("latin1").replace(/[\x00-\x08\x0a-\x1f\x7f]/g, " ");

/** The headers the guard adds for a person: { id, email, name } and the viewer token. */
function addedHeaders(identity) {
  if (!identity) return {};
  const added = {};
  if (identity.person) {
    added[IDENTITY.id] = wire(identity.person.id);
    if (identity.person.email) added[IDENTITY.email] = wire(identity.person.email);
    if (identity.person.name) added[IDENTITY.name] = wire(identity.person.name);
  }
  if (identity.viewer) added[VIEWER] = identity.viewer;
  return added;
}

/** The value of one cookie in a Cookie header, or null. */
function cookieOf(header, name) {
  for (const part of String(header ?? "").split(";")) {
    const [key, ...value] = part.trim().split("=");
    if (key === name) return value.join("=");
  }
  return null;
}

module.exports = { IDENTITY, VIEWER, isStripped, withoutGuardCookies, addedHeaders, cookieOf };
