"use strict";
// Builds tars for the tests: ustar headers with any type flag, and a pax header for a long path.
const BLOCK = 512;

function header(name, size, flag, linkName = "") {
  const block = Buffer.alloc(BLOCK);
  block.write(name.slice(0, 100), 0, "utf8");
  block.write("0000644\0", 100);
  block.write("0000000\0", 108);
  block.write("0000000\0", 116);
  block.write(size.toString(8).padStart(11, "0") + "\0", 124);
  block.write("00000000000\0", 136);
  block.write(flag, 156);
  block.write(linkName, 157);
  block.write("ustar\0", 257);
  block.write("00", 263);
  block.fill(32, 148, 156);
  let sum = 0;
  for (const byte of block) sum += byte;
  block.write(sum.toString(8).padStart(6, "0") + "\0 ", 148);
  return block;
}

function padded(data) {
  const rest = data.length % BLOCK;
  return rest === 0 ? data : Buffer.concat([data, Buffer.alloc(BLOCK - rest)]);
}

/** entries: { path, data?, flag? = "0", link? }; a path over 100 bytes gets a pax header. */
function tarOf(entries) {
  const parts = [];
  for (const entry of entries) {
    const data = Buffer.from(entry.data ?? "");
    if (Buffer.byteLength(entry.path) > 100) {
      const body = `path=${entry.path}\n`;
      let length = body.length + 3;
      while (`${length} ${body}`.length !== length) length = `${length} ${body}`.length;
      const record = Buffer.from(`${length} ${body}`);
      parts.push(header("PaxHeader", record.length, "x"), padded(record));
    }
    parts.push(header(entry.path, data.length, entry.flag ?? "0", entry.link ?? ""), padded(data));
  }
  parts.push(Buffer.alloc(BLOCK * 2));
  return Buffer.concat(parts);
}

module.exports = { tarOf };
