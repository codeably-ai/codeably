"use client";

import { useT } from "@/hooks/useT";
import type { SeriesRunView } from "@/types/series";
import { seriesDot } from "./seriesDot";

// 2026-12-14-666cg: Details collapsed — a 48px strip at the right: the word, how many tickets the conversation filed,
// and a dot for its series. Below 1180px it is a one-line row under the exchange with the same three marks.

export function DialogDetailsStrip({
  filedCount,
  series,
  onOpen,
  autoFocus = false,
}: {
  filedCount: number;
  series: SeriesRunView | null;
  onOpen: () => void;
  /** The person folded Details, so the strip keeps their place. */
  autoFocus?: boolean;
}) {
  const t = useT();
  const dot = seriesDot(series);
  // The name says what the marks show, since the dot has no text of its own.
  const name = [
    t("dialog.details.open"),
    ...(filedCount > 0 ? [t("dialog.details.filed", { count: filedCount })] : []),
    ...(dot && series ? [series.headState] : []),
  ].join(", ");
  return (
    <button
      type="button"
      className="dl-strip"
      data-testid="dialog-details-strip"
      aria-expanded={false}
      aria-label={name}
      title={t("dialog.details.shortcut")}
      onClick={onOpen}
      autoFocus={autoFocus}
    >
      <span className="dl-strip-arrow" aria-hidden="true">«</span>
      <span className="dl-strip-word">{t("dialog.details.word")}</span>
      {filedCount > 0 && (
        <span className="dl-strip-n" data-testid="dialog-details-count" title={t("dialog.details.filed", { count: filedCount })}>
          {filedCount}
        </span>
      )}
      {dot && series && (
        <span className={`dl-dot ${dot}`} data-testid="dialog-details-dot" data-dot={dot} title={series.headState} />
      )}
    </button>
  );
}
