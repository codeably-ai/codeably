"use strict";
// 2026-12-20-7534a: the keys a guard works with, derived from one secret the way codeably derives them (PocGuardKeys):
// HKDF-SHA256 over the secret's text, no salt, info 'exchange' or 'viewer', 32 bytes. The exchange key's base64url is the
// Basic password the guard presents to codeably's /exchange; the viewer key signs x-codeably-viewer and the session cookie.
const crypto = require("node:crypto");

function derive(secret, info) {
  return Buffer.from(crypto.hkdfSync("sha256", Buffer.from(String(secret), "utf8"), Buffer.alloc(0), info, 32));
}

const exchangePassword = (secret) => derive(secret, "exchange").toString("base64url");
const viewerKey = (secret) => derive(secret, "viewer");

module.exports = { derive, exchangePassword, viewerKey };
