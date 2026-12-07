"use strict";
const { parseTar, TarError } = require("../src/tar");
const { tarOf } = require("./tar-builder");

test("reads files, folders and links with their kinds", () => {
  const entries = parseTar(tarOf([
    { path: "web/src/App.tsx", data: "export {}" },
    { path: "web/src/", flag: "5" },
    { path: "evil", flag: "2", link: "/etc/passwd" },
    { path: "hard", flag: "1", link: "web/src/App.tsx" },
    { path: "fifo", flag: "6" },
  ]));

  expect(entries.map((e) => [e.path, e.kind])).toEqual([
    ["web/src/App.tsx", "file"], ["web/src/", "directory"], ["evil", "symlink"], ["hard", "hardlink"], ["fifo", "other"],
  ]);
  expect(entries[0].data.toString()).toBe("export {}");
});

test("a pax header names a path longer than 100 bytes", () => {
  const long = "web/" + "a".repeat(120) + "/file.ts";

  expect(parseTar(tarOf([{ path: long, data: "x" }]))[0].path).toBe(long);
});

test("a damaged header is refused", () => {
  const tar = tarOf([{ path: "a.txt", data: "x" }]);
  tar[0] = "b".charCodeAt(0);

  expect(() => parseTar(tar)).toThrow(TarError);
});

test("a tar cut inside an entry is refused", () => {
  const tar = tarOf([{ path: "a.txt", data: "x".repeat(2000) }]).subarray(0, 1024);

  expect(() => parseTar(tar)).toThrow("the tar ends inside an entry");
});
