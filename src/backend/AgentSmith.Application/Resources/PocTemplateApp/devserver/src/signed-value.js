"use strict";
// 2026-12-20-7534a: a signed JSON value — 'v1.<base64url(json)>.<base64url(HMAC-SHA256(key, purpose + ".v1." + payload))>'.
// The version leads, so a later format is told apart and this one stays readable; the purpose keeps a value signed for one
// use (a viewer token, a session cookie, a preview's maker) from passing as another.
const crypto = require("node:crypto");

const VERSION = "v1";

function mac(key, purpose, payload) {
  return crypto.createHmac("sha256", key).update(`${purpose}.${VERSION}.${payload}`).digest("base64url");
}

function sign(key, purpose, value) {
  const payload = Buffer.from(JSON.stringify(value), "utf8").toString("base64url");
  return `${VERSION}.${payload}.${mac(key, purpose, payload)}`;
}

/** The value when the key signed it for this purpose and its exp (unix seconds) is not past; null otherwise. */
function read(key, purpose, text, now) {
  const parts = String(text ?? "").split(".");
  if (parts.length !== 3 || parts[0] !== VERSION) return null;
  const expected = Buffer.from(mac(key, purpose, parts[1]));
  const given = Buffer.from(parts[2]);
  if (given.length !== expected.length || !crypto.timingSafeEqual(given, expected)) return null;
  let value;
  try { value = JSON.parse(Buffer.from(parts[1], "base64url").toString("utf8")); } catch { return null; }
  return value && typeof value.exp === "number" && value.exp >= now ? value : null;
}

module.exports = { sign, read };
