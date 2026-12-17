"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { AuthedImage } from "@/components/dialog/AuthedImage";
import { SketchFrame } from "@/components/dialog/sketch/SketchFrame";
import { SketchShareLinks } from "@/components/dialog/sketch/SketchShareLinks";
import { downloadSketch } from "@/components/dialog/sketch/downloadSketch";
import { workItOutDoor, type SketchDoor } from "@/components/dialog/sketch/sketchDoor";
import { pocSketchDoor } from "@/components/pocs/chat/pocSketchDoor";
import { ago } from "@/components/tickets/ticketFormat";
import { useT } from "@/hooks/useT";
import { fetchSketchTiles, sketchPagePath, tilesPath, type SketchOrigin, type SketchTile } from "@/lib/sketchesApi";
import { sketchConversationHref } from "./SketchTileCard";
import "@/styles/sketches.css";

// 2026-12-17-c4a2: one sketch on a page of its own — the version full size in the same sandboxed frame the panel uses,
// its versions as pictures, the way back to the library and on to its conversation, Share and the download. The sketch
// is found among its door's tiles, so the page shows only what the caller may read there.

type Read = { kind: "loading" } | { kind: "missing" } | { kind: "failed"; message: string } | { kind: "read"; tile: SketchTile };

export function doorOf(origin: SketchOrigin, sessionId: string): SketchDoor {
  return origin === "poc" ? pocSketchDoor(sessionId) : workItOutDoor(sessionId);
}

export function SketchPage({ origin, sessionId, sketchKey, version }: {
  origin: SketchOrigin;
  sessionId: string;
  sketchKey: string;
  /** The version asked for; null is the newest. */
  version: number | null;
}) {
  const t = useT();
  const router = useRouter();
  const [read, setRead] = useState<Read>({ kind: "loading" });
  const [sharing, setSharing] = useState(false);
  const [note, setNote] = useState<string | null>(null);
  useEffect(() => {
    const controller = new AbortController();
    fetchSketchTiles(tilesPath(origin), controller.signal)
      .then((tiles) => {
        if (controller.signal.aborted) return;
        const tile = tiles.find((held) => held.sessionId === sessionId && held.key === sketchKey);
        setRead(tile ? { kind: "read", tile } : { kind: "missing" });
      })
      .catch((error: unknown) => {
        if (!controller.signal.aborted) setRead({ kind: "failed", message: error instanceof Error ? error.message : String(error) });
      });
    return () => controller.abort();
  }, [origin, sessionId, sketchKey]);

  const back = <Link href="/sketches" className="sk-page-back" data-testid="sketch-page-back">{t("sketches.title")}</Link>;
  if (read.kind !== "read") {
    return (
      <div className="sk-page mock-dialog">
        <header className="sk-page-head">{back}<span className="mono">{sketchKey}</span></header>
        <p className="msub note" role={read.kind === "loading" ? "status" : "alert"} data-testid={`sketch-page-${read.kind}`}>
          {read.kind === "loading" ? t("sketches.loading")
            : read.kind === "missing" ? t("sketches.page.missing")
            : t("sketches.failed", { message: read.message })}
        </p>
      </div>
    );
  }

  const tile = read.tile;
  const door = doorOf(origin, sessionId);
  const shown = version !== null && version <= tile.version ? version : tile.version;
  const versions = Array.from({ length: tile.version }, (_, index) => index + 1);
  const html = door.path(sketchKey, shown, "html");
  const download = () => {
    setNote(null);
    downloadSketch(html, `${sketchKey}-mock-v${shown}`).catch((error: unknown) =>
      setNote(error instanceof Error ? error.message : String(error)));
  };
  return (
    <div className="sk-page mock-dialog">
      <header className="sk-page-head">
        {back}
        <span className="sk-page-sep" aria-hidden="true">/</span>
        <h1 className="sk-page-key mono">{sketchKey}</h1>
        <span className="sk-page-from">
          {origin === "poc" ? t("sketches.chip.poc") : t("sketches.chip.workItOut")}{tile.subject ? ` · ${tile.subject}` : ""}
        </span>
        <div className="sk-page-spacer" />
        <Link href={sketchConversationHref(tile)} className="btn" data-testid="sketch-page-conversation">
          {t("sketches.page.conversation")}
        </Link>
        {door.share && (
          <button type="button" className="btn" aria-expanded={sharing} onClick={() => setSharing((open) => !open)}
            data-testid="sketch-page-share">
            {t("dialog.sketch.share.word")}
          </button>
        )}
        <button type="button" className="btn" onClick={download} data-testid="sketch-page-download">
          {t("sketches.page.download")}
        </button>
      </header>
      <div className="sk-page-versions" role="group" aria-label={t("dialog.sketch.versions")}>
        {versions.map((held) => (
          <button key={held} type="button" aria-pressed={held === shown} data-testid={`sketch-page-version-${held}`}
            onClick={() => router.replace(sketchPagePath(origin, sessionId, sketchKey, held))}>
            <span className="sk-page-version-shot"><AuthedImage path={door.path(sketchKey, held, "shot")} alt="" /></span>
            {`v${held}`}
          </button>
        ))}
        <span className="sk-page-when">{[ago(t, tile.at), tile.author].filter(Boolean).join(" · ")}</span>
      </div>
      {sharing && door.share && <SketchShareLinks routes={door.share} sketchKey={sketchKey} version={shown} />}
      {note && <p className="msub note" role="alert" data-testid="sketch-page-note">{note}</p>}
      <SketchFrame htmlPath={html} specId={sketchKey} version={shown} />
    </div>
  );
}
