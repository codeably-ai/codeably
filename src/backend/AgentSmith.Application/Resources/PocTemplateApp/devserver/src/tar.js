"use strict";
// A reader for the tar a sync sends (ustar, with pax and GNU long names). It only reads: every entry comes back with
// its kind, and deciding what is allowed is the sync's job.

const BLOCK = 512;

class TarError extends Error {}

function text(block, start, length) {
  const slice = block.subarray(start, start + length);
  const end = slice.indexOf(0);
  return slice.subarray(0, end === -1 ? slice.length : end).toString("utf8");
}

function size(block) {
  const field = block.subarray(124, 136);
  if (field[0] & 0x80) throw new TarError("an entry declares a base-256 size, which a sync never needs");
  const value = text(field, 0, 12).trim();
  if (!/^[0-7]*$/.test(value)) throw new TarError(`an entry declares the size '${value}', which is not octal`);
  return value === "" ? 0 : parseInt(value, 8);
}

function checksumMatches(block) {
  const declared = parseInt(text(block, 148, 8).trim(), 8);
  let sum = 0;
  for (let i = 0; i < BLOCK; i++) sum += i >= 148 && i < 156 ? 32 : block[i];
  return declared === sum;
}

function paxPath(data) {
  let at = 0;
  let path = null;
  while (at < data.length) {
    const space = data.indexOf(32, at);
    const length = parseInt(data.subarray(at, space).toString("ascii"), 10);
    if (space === -1 || !Number.isInteger(length) || length <= 0) throw new TarError("a pax header is malformed");
    const record = data.subarray(space + 1, at + length - 1).toString("utf8");
    const equals = record.indexOf("=");
    if (record.slice(0, equals) === "path") path = record.slice(equals + 1);
    at += length;
  }
  return path;
}

const KINDS = { "0": "file", "\0": "file", "": "file", "7": "file", "5": "directory", "1": "hardlink", "2": "symlink" };

function kindOf(flag) {
  return KINDS[flag] ?? "other";
}

/** The entries of `buffer`: { path, kind, data } in order; kind is file, directory, symlink, hardlink or other. */
function parseTar(buffer) {
  const entries = [];
  let at = 0;
  let longPath = null;
  while (at + BLOCK <= buffer.length) {
    const header = buffer.subarray(at, at + BLOCK);
    if (header.every((byte) => byte === 0)) return entries;
    if (!checksumMatches(header)) throw new TarError(`the tar header at byte ${at} does not match its checksum`);
    const length = size(header);
    const data = buffer.subarray(at + BLOCK, at + BLOCK + length);
    if (data.length < length) throw new TarError("the tar ends inside an entry");
    at += BLOCK + Math.ceil(length / BLOCK) * BLOCK;
    const flag = text(header, 156, 1);
    if (flag === "x") { longPath = paxPath(data) ?? longPath; continue; }
    if (flag === "L") { longPath = text(data, 0, data.length); continue; }
    if (flag === "g") continue;
    const prefix = text(header, 345, 155);
    const name = longPath ?? (prefix ? `${prefix}/${text(header, 0, 100)}` : text(header, 0, 100));
    longPath = null;
    entries.push({ path: name, kind: kindOf(flag), data });
  }
  return entries;
}

module.exports = { parseTar, TarError };
