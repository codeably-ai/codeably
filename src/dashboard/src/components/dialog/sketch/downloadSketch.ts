import { fetchBlob } from "@/lib/referenceFilesApi";

/** A sketch version's page, saved under its derived name, as an upload's file is saved. */
export async function downloadSketch(htmlPath: string, name: string): Promise<void> {
  const url = URL.createObjectURL(await fetchBlob(htmlPath));
  const link = document.createElement("a");
  link.href = url;
  link.download = `${name}.html`;
  link.click();
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
}
