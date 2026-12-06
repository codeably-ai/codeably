"use client";

import Link from "next/link";
import { useT } from "@/hooks/useT";
import type { PlacedCard } from "./overviewLayout";
import type { OverviewFocus, OverviewRow, OverviewStat } from "./overviewModel";

// 2026-12-06-6e96b: one configured object — kind line with its health pill, name, the facts that steer it, the tone of
// its health on the bottom edge, an Open link to its catalog page. Folded, it is its head.

export interface OverviewCardProps {
  placed: PlacedCard;
  focus: OverviewFocus | null;
  pinned: boolean;
  /** What it uses and what uses it, for the accessible name. */
  relationWords: string;
  onEnter: (id: string) => void;
  onLeave: () => void;
  onPick: (id: string) => void;
  onToggle: (id: string) => void;
}

export function OverviewCard({ placed, focus, pinned, relationWords, onEnter, onLeave, onPick, onToggle }: OverviewCardProps) {
  const t = useT();
  const { card, collapsed } = placed;
  const dim = focus !== null && !focus.cards.has(card.id);
  const classes = ["co-card", `kind-${card.kind}`, `tone-${card.tone}`, dim ? "dim" : "", pinned ? "pinned" : "", collapsed ? "collapsed" : ""]
    .filter(Boolean).join(" ");
  const label = `${card.kindLabel} ${card.name}: ${card.pill.text}${relationWords ? `. ${relationWords}` : ""}`;
  return (
    <div
      className={classes}
      style={{ left: placed.x, top: placed.y, width: placed.w, height: placed.h }}
      data-testid={`co-card-${card.id}`}
      data-dim={dim ? "true" : "false"}
      data-collapsed={collapsed ? "true" : "false"}
      onMouseEnter={() => onEnter(card.id)}
      onMouseLeave={onLeave}
      onFocus={() => onEnter(card.id)}
      onBlur={onLeave}
      onClick={(e) => {
        if ((e.target as Element).closest("a,button")) return;
        onPick(card.id);
      }}
    >
      <div className="co-head">
        <div className="co-kindline">
          <span className="co-kind-dot" aria-hidden="true" />
          <span className="co-kind">{card.kindLabel}</span>
          <span className={`co-pill tone-${card.pill.tone}`}>{card.pill.text}</span>
        </div>
        <div className="co-nameline">
          <button
            type="button"
            className="co-name"
            aria-pressed={pinned}
            aria-label={label}
            title={card.name}
            onClick={() => onPick(card.id)}
            data-testid={`co-card-name-${card.id}`}
          >
            {card.name}
          </button>
          <Link className="co-open" href={card.href} data-testid={`co-card-open-${card.id}`}>
            {t("config.overview.open")}
          </Link>
          <button
            type="button"
            className="co-fold"
            aria-expanded={!collapsed}
            aria-label={collapsed ? t("config.overview.expandCard", { name: card.name }) : t("config.overview.collapseCard", { name: card.name })}
            onClick={() => onToggle(card.id)}
            data-testid={`co-card-fold-${card.id}`}
          >
            <span aria-hidden="true">{collapsed ? "▸" : "▾"}</span>
          </button>
        </div>
      </div>
      {!collapsed && <OverviewCardBody id={card.id} rows={card.rows} stats={card.stats} lit={(i) => !!focus?.rows.has(`${card.id}#${i}`)} />}
    </div>
  );
}

/** A card's rows and stats — the map's card and the focus view's centre card draw them alike (2026-12-06-322b). */
export function OverviewCardBody({ id, rows, stats, lit }: {
  id: string;
  rows: OverviewRow[];
  stats: OverviewStat[] | null;
  lit?: (row: number) => boolean;
}) {
  return (
    <>
      <div className="co-rows">
        {rows.map((row, i) => (
          <div key={i} className={`co-row${lit?.(i) ? " lit" : ""}`} data-testid={`co-row-${id}-${i}`}>
            <span className="co-row-k">{row.label}</span>
            <span className={`co-row-v${row.strong ? " strong" : ""}${row.ink ? ` ink-${row.ink}` : ""}`} title={row.value}>{row.value}</span>
            {row.bar && (
              <span className="co-bar" aria-hidden="true">
                <span className={`tone-${row.bar.tone}`} style={{ width: `${Math.round(row.bar.fraction * 100)}%` }} />
              </span>
            )}
            {row.mark && <span className={`co-mark tone-${row.mark.tone}`}>{row.mark.text}</span>}
          </div>
        ))}
      </div>
      {stats && (
        <div className="co-stats">
          {stats.map((s) => (
            <div key={s.label} className="co-stat">
              <div className={`co-stat-n${s.tone ? ` tone-${s.tone}` : ""}`}>{s.value}</div>
              <div className="co-stat-l">{s.label}</div>
            </div>
          ))}
        </div>
      )}
    </>
  );
}
