"use client";

import { useEffect, useState } from "react";
import { useT } from "@/hooks/useT";
import { fetchBlob } from "@/lib/referenceFilesApi";

// 2026-12-14-666ca: a sketch as the clickable page it is. The HTML is fetched through the bearer token and handed to the
// frame as srcdoc under sandbox="allow-scripts allow-forms" — never allow-same-origin — so the page runs with an opaque
// origin: its scripts and forms work, and it can neither read the dashboard's sessionStorage, where the token lives, nor
// send it. A failed read says so in one sentence; the HTML is never shown as text.
// 2026-12-14-666cc: the page is read from the path its conversation's door names (Work it out's or a PoC conversation's).

export const SKETCH_SANDBOX = "allow-scripts allow-forms";

type Read = { state: "reading" } | { state: "read"; html: string } | { state: "failed" };

/** The page's text, through FileReader — the one Blob reader every environment the dashboard runs in has. */
export function readText(blob: Blob): Promise<string> {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(String(reader.result ?? ""));
    reader.onerror = () => reject(reader.error);
    reader.readAsText(blob);
  });
}

export function SketchFrame({ htmlPath, specId, version }: { htmlPath: string; specId: string; version: number }) {
  const t = useT();
  const [read, setRead] = useState<Read>({ state: "reading" });

  useEffect(() => {
    let current = true;
    setRead({ state: "reading" });
    fetchBlob(htmlPath)
      .then(readText)
      .then(
        (html) => current && setRead({ state: "read", html }),
        () => current && setRead({ state: "failed" }),
      );
    return () => {
      current = false;
    };
  }, [htmlPath]);

  if (read.state === "failed") {
    return <p className="dl-sketch-note" role="alert" data-testid="sketch-frame-failed">{t("dialog.sketch.failed")}</p>;
  }
  if (read.state === "reading") {
    return <p className="dl-sketch-note" role="status" data-testid="sketch-frame-reading">{t("dialog.sketch.reading")}</p>;
  }
  return (
    <iframe
      className="dl-sketch-frame"
      sandbox={SKETCH_SANDBOX}
      referrerPolicy="no-referrer"
      srcDoc={read.html}
      title={t("dialog.sketch.frameTitle", { spec: specId, version })}
      data-testid="sketch-frame"
    />
  );
}
