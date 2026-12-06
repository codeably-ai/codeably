"use client";

import { useT } from "@/hooks/useT";
import type { OverviewAlert } from "./overviewAttention";
import { kindTitle, type FocusKind, type GlanceTile } from "./overviewFocusView";

// 2026-12-06-322b: the state of things at a glance — one tile per kind with its count and the worst of it; a click shows
// only that kind in the list, a second click every kind again. Under it, what needs a look: a click puts it in the middle.

export function OverviewGlance({ tiles, kind, onKind }: {
  tiles: GlanceTile[];
  kind: FocusKind | null;
  onKind: (kind: FocusKind | null) => void;
}) {
  const t = useT();
  return (
    <section className="co-glance" aria-label={t("config.overview.glance")} data-testid="co-glance">
      {tiles.map((tile) => {
        const title = kindTitle(t, tile.kind);
        const state = tile.failing > 0
          ? t("config.overview.glance.failing", { count: tile.failing })
          : tile.toLook > 0
            ? t("config.overview.glance.toLook", { count: tile.toLook })
            : t("config.overview.glance.allOk");
        const pressed = kind === tile.kind;
        return (
          <button
            key={tile.kind}
            type="button"
            className={`co-tile kind-${tile.kind}${pressed ? " pressed" : ""}`}
            aria-pressed={pressed}
            aria-label={t("config.overview.glance.tileLabel", { kind: title, count: tile.count, state })}
            onClick={() => onKind(pressed ? null : tile.kind)}
            data-testid={`co-tile-${tile.kind}`}
          >
            <span className="co-tile-k"><span className="co-kind-dot" aria-hidden="true" />{title}</span>
            <span className="co-tile-n">{tile.count}</span>
            <span className={`co-tile-s tone-${tile.tone}`}>{state}</span>
          </button>
        );
      })}
    </section>
  );
}

export function OverviewNeedsALook({ alerts, focused, known, onFocus }: {
  alerts: OverviewAlert[];
  focused: string | null;
  /** Whether the view has the object an alert is about. */
  known: (id: string) => boolean;
  onFocus: (id: string) => void;
}) {
  const t = useT();
  if (alerts.length === 0) return null;
  return (
    <section className="co-attention" aria-label={t("config.overview.needsALook")} data-testid="co-attention">
      <span className="co-attention-l">{t("config.overview.needsALook")}</span>
      {alerts.map((a) => (
        <button
          key={a.id}
          type="button"
          className={`co-chip tone-${a.tone}${focused === a.focus ? " pinned" : ""}`}
          disabled={!known(a.focus)}
          onClick={() => onFocus(a.focus)}
          data-testid={`co-alert-${a.id}`}
        >
          <span className="co-chip-dot" aria-hidden="true" />
          {a.text}
        </button>
      ))}
    </section>
  );
}
