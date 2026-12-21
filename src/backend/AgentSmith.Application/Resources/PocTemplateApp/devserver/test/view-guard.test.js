"use strict";
const { createViewGuard, signed } = require("../src/view-guard");
const { withoutGuardCookies } = require("../src/identity");

const KEY = "view-key-for-tests";
const NOW = 1_800_000_000;
const guard = createViewGuard({ key: KEY, sessionSeconds: 3600, now: () => NOW });
const request = (url, cookie) => ({ url, headers: cookie ? { cookie } : {} });

test("a valid token becomes a partitioned cookie and the address loses it", () => {
  const verdict = guard.check(request(`/page?x=1&codeably_view=${signed(KEY, "view", NOW + 60)}`));

  expect(verdict.redirect).toBe("/page?x=1");
  expect(verdict.cookies).toHaveLength(2);
  expect(verdict.cookies[0]).toMatch(/^codeably_view=\d+\.[\w-]+; Path=\/; Max-Age=3600; HttpOnly; Secure; SameSite=None; Partitioned$/);
});

test("the cookie it set lets the next request through", () => {
  const cookie = guard.check(request(`/?codeably_view=${signed(KEY, "view", NOW + 60)}`)).cookies[0].split(";")[0];

  expect(guard.check(request("/assets/app.js", `other=1; ${cookie}`))).toEqual({ pass: true });
});

test.each([
  ["an expired token", `/?codeably_view=${signed(KEY, "view", NOW - 1)}`],
  ["a token signed with another key", `/?codeably_view=${signed("other", "view", NOW + 60)}`],
  ["a cookie value passed as the token", `/?codeably_view=${signed(KEY, "session", NOW + 60)}`],
])("%s is refused", (_, url) => {
  expect(guard.check(request(url)).status).toBe(403);
});

test("no cookie, or a forged one, is refused", () => {
  expect(guard.check(request("/")).status).toBe(403);
  expect(guard.check(request("/", `codeably_view=${signed(KEY, "view", NOW + 60)}`)).status).toBe(403);
});

test("without POC_VIEW_KEY nobody is let in", () => {
  expect(createViewGuard({ key: "", sessionSeconds: 60 }).check(request("/")).status).toBe(503);
});

test("a path that normalises to two leading slashes is redirected to one, never to another host", () => {
  const verdict = guard.check(request(`/.//evil.com/x?codeably_view=${signed(KEY, "view", NOW + 60)}`));

  expect(verdict.redirect).toBe("/evil.com/x");
});

test("the guard's cookie is taken out of what the app is handed", () => {
  expect(withoutGuardCookies(`a=1; codeably_view=${signed(KEY, "session", NOW)}; b=2`)).toBe("a=1; b=2");
  expect(withoutGuardCookies(`codeably_view=${signed(KEY, "session", NOW)}`)).toBeNull();
  expect(withoutGuardCookies(undefined)).toBeNull();
});
