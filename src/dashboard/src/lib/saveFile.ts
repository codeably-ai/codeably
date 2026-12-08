// A file the browser saves for the reader: a temporary object URL clicked through a download link. Shared by the
// archive export (2026-10-01) and the PoC template download (2026-12-07-77d3a).

export function saveThroughALink(blob: Blob, fileName: string): void {
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = fileName;
  link.click();
  URL.revokeObjectURL(url);
}
