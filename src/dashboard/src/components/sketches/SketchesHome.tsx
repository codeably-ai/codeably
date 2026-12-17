"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { Search, Shapes } from "lucide-react";
import { useT } from "@/hooks/useT";
import { pocChatPagePath } from "@/lib/pocRevisionPath";
import { fetchSketchTiles, POC_SKETCHES_PATH, SKETCHES_PATH, type SketchTile } from "@/lib/sketchesApi";
import { filterSketches, groupByConversation, SKETCH_CHIPS, type SketchChip } from "./sketchFilter";
import { SketchTileCard } from "./SketchTileCard";
import "@/styles/sketches.css";

// 2026-12-14-666cb: /sketches — the tiles of both doors (Work it out's on dialog.write, Chat a PoC's on pocs.write), a door
// the caller is refused adding nothing, then narrowed by a chip and a search over key and subject.
// 2026-12-16-4915: each chip counts what it would show under the search; no sketch at all points at both doors, a
// filter that leaves none offers to clear it.
// 2026-12-17-c4a2: By conversation groups the tiles under the conversation they came from.

const WORK_IT_OUT_PATH = "/spec-dialog";

type Read = { kind: "loading" } | { kind: "failed"; message: string } | { kind: "read"; tiles: SketchTile[] };

const CHIP_LABEL = {
  all: "sketches.chip.all", "work-it-out": "sketches.chip.workItOut", poc: "sketches.chip.poc", template: "sketches.chip.template",
} as const;

export function SketchesHome() {
  const t = useT();
  const [read, setRead] = useState<Read>({ kind: "loading" });
  const [chip, setChip] = useState<SketchChip>("all");
  const [query, setQuery] = useState("");
  const [grouped, setGrouped] = useState(false);
  useEffect(() => {
    const controller = new AbortController();
    Promise.all([SKETCHES_PATH, POC_SKETCHES_PATH].map((path) => fetchSketchTiles(path, controller.signal)))
      .then(([own, pocs]) => { if (!controller.signal.aborted) setRead({ kind: "read", tiles: [...own, ...pocs] }); })
      .catch((error: unknown) => {
        if (!controller.signal.aborted) setRead({ kind: "failed", message: error instanceof Error ? error.message : String(error) });
      });
    return () => controller.abort();
  }, []);
  const tiles = read.kind === "read" ? read.tiles : [];
  const shown = filterSketches(tiles, chip, query);
  const clear = () => { setChip("all"); setQuery(""); };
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
              {read.kind === "read" && <span className="sk-count" data-testid={`sketches-count-${id}`}>{filterSketches(tiles, id, query).length}</span>}
            </button>
          ))}
        </div>
        <button type="button" className="sk-chip" aria-pressed={grouped} onClick={() => setGrouped((on) => !on)}
          data-testid="sketches-by-conversation">
          {t("sketches.byConversation")}
        </button>
      </div>
      {read.kind === "loading" && <div className="msub note" data-testid="sketches-loading">{t("sketches.loading")}</div>}
      {read.kind === "failed" && <div className="msub note" role="alert" data-testid="sketches-failed">{t("sketches.failed", { message: read.message })}</div>}
      {read.kind === "read" && tiles.length === 0 && (
        <div className="sk-empty" data-testid="sketches-empty">
          <span className="sk-empty-icon" aria-hidden="true"><Shapes size={22} /></span>
          <h2>{t("sketches.empty.title")}</h2>
          <p>{t("sketches.empty.body")}</p>
          <div className="sk-empty-doors">
            <Link className="btn primary" href={WORK_IT_OUT_PATH} data-testid="sketches-empty-work-it-out">{t("sketches.empty.workItOut")}</Link>
            <Link className="btn" href={pocChatPagePath()} data-testid="sketches-empty-poc">{t("sketches.empty.poc")}</Link>
          </div>
        </div>
      )}
      {read.kind === "read" && tiles.length > 0 && shown.length === 0 && (
        <div className="sk-empty" data-testid="sketches-empty">
          <p>{t("sketches.none")}</p>
          <div className="sk-empty-doors">
            <button type="button" className="btn" onClick={clear} data-testid="sketches-clear">{t("sketches.clear")}</button>
          </div>
        </div>
      )}
      {shown.length > 0 && !grouped && (
        <div className="sk-grid" data-testid="sketches-grid">
          {shown.map((tile) => <SketchTileCard key={`${tile.sessionId}/${tile.key}`} tile={tile} />)}
        </div>
      )}
      {shown.length > 0 && grouped && groupByConversation(shown).map((group) => (
        <section key={group.id} className="sk-group" data-testid={`sketches-group-${group.id}`}>
          <h2 className="sk-group-head">
            {group.origin === "poc" ? t("sketches.chip.poc") : t("sketches.chip.workItOut")}{group.subject ? ` · ${group.subject}` : ""}
          </h2>
          <div className="sk-grid">
            {group.tiles.map((tile) => <SketchTileCard key={`${tile.sessionId}/${tile.key}`} tile={tile} />)}
          </div>
        </section>
      ))}
    </>
  );
}
