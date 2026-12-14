// 2026-12-14-21afa: what a paste into the composer carries as files. A screenshot, an image copied in the browser and
// files copied in Finder or Explorer are uploads; a selection copied out of Word or Excel brings an image of itself
// beside its text and is text. So: files with no plain text, or plain text that is only the files' names (what a file
// manager puts beside the files) or one address (what Safari's Copy Image adds), or any file that is not an image, are
// files; otherwise the paste is text.

/** The subset of DataTransfer a paste carries that this reads; DataTransfer itself satisfies it. */
export interface PastedData {
  files: ArrayLike<File>;
  getData(format: string): string;
}

/** The pasted files, or null when the paste is text and should land in the field as usual. */
export function clipboardFiles(data: PastedData | null, now: Date = new Date()): File[] | null {
  if (!data) return null;
  const files = Array.from(data.files);
  if (files.length === 0) return null;
  const text = data.getData("text/plain").trim();
  const onlyNames = text.length > 0 && (sameNames(text, files) || isOneAddress(text));
  const allImages = files.every((file) => file.type.startsWith("image/"));
  if (text.length > 0 && !onlyNames && allImages) return null;
  return files.map((file) => named(file, now));
}

function sameNames(text: string, files: File[]): boolean {
  // Finder separates several names by a bare carriage return, other file managers by a newline.
  const said = text.split(/\r\n|\r|\n/).map((line) => line.trim()).filter((line) => line.length > 0);
  const names = files.map((file) => file.name);
  return said.length === names.length && said.every((name) => names.includes(name));
}

/** Safari's Copy Image puts the image's address beside it as text. */
function isOneAddress(text: string): boolean {
  return /^(https?|data|blob):\S+$/.test(text);
}

/** A browser names every pasted image image.png; each gets the moment it was pasted instead, so they stay apart. */
function named(file: File, now: Date): File {
  if (!/^image\.\w+$/.test(file.name)) return file;
  const ext = file.name.slice(file.name.lastIndexOf(".") + 1);
  const pad = (n: number) => String(n).padStart(2, "0");
  const stamp = `${now.getFullYear()}${pad(now.getMonth() + 1)}${pad(now.getDate())}-${pad(now.getHours())}${pad(now.getMinutes())}${pad(now.getSeconds())}`;
  return new File([file], `pasted-${stamp}.${ext}`, { type: file.type, lastModified: file.lastModified });
}
