"use client";

import { useEffect, useState } from "react";
import { Search } from "lucide-react";
import { useT } from "@/hooks/useT";
import { fetchSketchTiles, POC_SKETCHES_PATH, SKETCHES_PATH, type SketchTile } from "@/lib/sketchesApi";
import { filterSketches, SKETCH_CHIPS, type SketchChip } from "./sketchFilter";
import { SketchTileCard } from "./SketchTileCard";
import "@/styles/sketches.css";

// 2026-12-14-666cb: /sketches — the tiles of both doors (Work it out's on dialog.write, Chat a PoC's on pocs.write), a door
// the caller is refused adding nothing, then narrowed by a chip and a search over key and subject.

type Read = { kind: "loading" } | { kind: "failed"; message: string } | { kind: "read"; tiles: SketchTile[] };

const CHIP_LABEL = {
  all: "sketches.chip.all", "work-it-out": "sketches.chip.workItOut", poc: "sketches.chip.poc", template: "sketches.chip.template",
} as const;

export function SketchesHome() {
  const t = useT();
  const [read, setRead] = useState<Read>({ kind: "loading" });
  const [chip, setChip] = useState<SketchChip>("all");
  const [query, setQuery] = useState("");
  useEffect(() => {
    const controller = new AbortController();
    Promise.all([SKETCHES_PATH, POC_SKETCHES_PATH].map((path) => fetchSketchTiles(path, controller.signal)))
      .then(([own, pocs]) => { if (!controller.signal.aborted) setRead({ kind: "read", tiles: [...own, ...pocs] }); })
      .catch((error: unknown) => {
        if (!controller.signal.aborted) setRead({ kind: "failed", message: error instanceof Error ? error.message : String(error) });
      });
    return () => controller.abort();
  }, []);
  const shown = read.kind === "read" ? filterSketches(read.tiles, chip, query) : [];
  return (
    <>
      <div className="m-head">
        <div>
          <h1>{t("sketches.title")}</h1>
          <div className="msub">{t("sketches.sub")}</div>
        </div>
      </div>
      <div className="sk-bar">
        <label className="sk-search">
          <Search size={14} aria-hidden="true" />
          <input type="search" value={query} onChange={(event) => setQuery(event.target.value)} placeholder={t("sketches.search")}
            aria-label={t("sketches.search")} data-testid="sketches-search" />
        </label>
        <div className="sk-chips" role="group" aria-label={t("sketches.filter")}>
          {SKETCH_CHIPS.map((id) => (
            <button key={id} type="button" className="sk-chip" aria-pressed={chip === id} onClick={() => setChip(id)}
              data-testid={`sketches-chip-${id}`}>
              {t(CHIP_LABEL[id])}
            </button>
          ))}
        </div>
      </div>
      {read.kind === "loading" && <div className="msub note" data-testid="sketches-loading">{t("sketches.loading")}</div>}
      {read.kind === "failed" && <div className="msub note" role="alert" data-testid="sketches-failed">{t("sketches.failed", { message: read.message })}</div>}
      {read.kind === "read" && shown.length === 0 && <div className="sk-empty" data-testid="sketches-empty">{t("sketches.none")}</div>}
      {shown.length > 0 && (
        <div className="sk-grid" data-testid="sketches-grid">
          {shown.map((tile) => <SketchTileCard key={`${tile.sessionId}/${tile.key}`} tile={tile} />)}
        </div>
      )}
    </>
  );
}
