"use client";

import { useEffect, useState } from "react";
import { fetchPocs } from "@/lib/pocsApi";
import { fetchSeriesRuns } from "@/lib/seriesRunsApi";
import { fetchSpecDialogConversations } from "@/lib/specDialogApi";
import { fetchTickets } from "@/lib/ticketsApi";
import { NO_SOURCES, type PaletteSources } from "./paletteResults";

// 2026-12-14-666ch: every open reads the four list routes the pages already use, in parallel, and close aborts them.
// No server search and no reuse window: the lists are served with their own permissions, and a cache age would be a
// new limit. A read that is refused, off or fails leaves its group out; the others still show.

/** The routes' own ceiling for the conversation and ticket lists. */
export const PALETTE_LIST_LIMIT = 200;

export function usePaletteSources(open: boolean): PaletteSources {
  const [sources, setSources] = useState<PaletteSources>(NO_SOURCES);

  useEffect(() => {
    if (!open) return;
    const abort = new AbortController();
    const settle = <K extends keyof PaletteSources>(key: K, read: Promise<PaletteSources[K]>) => {
      const keep = (rows: PaletteSources[K]) => {
        if (!abort.signal.aborted) setSources((now) => ({ ...now, [key]: rows }));
      };
      read.then(keep, () => keep(null as PaletteSources[K]));
    };
    settle("conversations", fetchSpecDialogConversations(PALETTE_LIST_LIMIT, abort.signal).then((page) => page.conversations));
    settle("tickets", fetchTickets({ limit: PALETTE_LIST_LIMIT }, abort.signal).then((view) => view.tickets));
    settle("pocs", fetchPocs(abort.signal).then((read) => (read.status === "on" ? read.list.pocs : null)));
    settle("series", fetchSeriesRuns(null, abort.signal));
    return () => {
      abort.abort();
      setSources(NO_SOURCES);
    };
  }, [open]);

  return sources;
}
