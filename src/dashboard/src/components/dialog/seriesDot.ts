import type { SeriesRunView } from "@/types/series";

// 2026-12-14-666cg: the series' state as one dot on Details' collapsed strip — green done, red stuck (stopped, or a
// question waiting), amber while it moves (running, verifying, delivering, paused). No series, no dot.

export type SeriesDot = "green" | "amber" | "red";

export function seriesDot(series: Pick<SeriesRunView, "state" | "question"> | null): SeriesDot | null {
  if (!series) return null;
  if (series.state === "done") return "green";
  if (series.state === "stopped" || series.question) return "red";
  return "amber";
}
