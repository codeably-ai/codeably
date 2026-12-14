"use client";

import { useState } from "react";
import type { DeliveryAnswerPeriod, DeliveryFigures } from "@/lib/deliveryApi";
import { useLanguage, useT } from "@/hooks/useT";
import { KPIS, comparedWith, formatDelta, formatValue, wording, type Kpi } from "@/lib/delivery/deliveryFormat";

// 2026-10-25-0099c: the eight figures of the period, each with its change against the period before (hidden on a
// truncated answer, whose previous period is incomplete) and a sparkline of the period's slots.
// 2026-12-14-666cf: each tile's "?" says how its figure is counted, in a note under the tiles.

export function DeliveryKpis({
  current, previous, slots, period, truncated,
}: { current: DeliveryFigures; previous: DeliveryFigures; slots: DeliveryFigures[]; period: DeliveryAnswerPeriod; truncated: boolean }) {
  const t = useT();
  const [open, setOpen] = useState<Kpi | null>(null);
  return (
    <>
      <section className="kpis" aria-label={t("delivery.kpis.label")} data-testid="delivery-kpis">
        {KPIS.map((kpi) => (
          <Tile key={kpi.id} kpi={kpi} current={current} previous={truncated ? null : previous} slots={slots} period={period}
            open={open?.id === kpi.id} onHelp={() => setOpen(open?.id === kpi.id ? null : kpi)} />
        ))}
      </section>
      {open && (
        <div className="kpi-note" role="note" data-testid="delivery-kpi-note">
          <b>{t(open.label)}:</b> {t(open.help)}
        </div>
      )}
    </>
  );
}

function Tile({ kpi, current, previous, slots, period, open, onHelp }: {
  kpi: Kpi; current: DeliveryFigures; previous: DeliveryFigures | null; slots: DeliveryFigures[]; period: DeliveryAnswerPeriod;
  open: boolean; onHelp: () => void;
}) {
  const w = wording(useLanguage());
  const value = kpi.value(current);
  const delta = previous === null ? null : formatDelta(w, kpi, value, kpi.value(previous));
  return (
    <div className="kpi" data-testid={`delivery-kpi-${kpi.id}`}>
      <div className="kh">
        <span className="k">{w.t(kpi.label)}</span>
        <button type="button" className="kq" aria-expanded={open} aria-label={w.t("delivery.kpi.help", { figure: w.t(kpi.label) })}
          data-testid={`delivery-kpi-help-${kpi.id}`} onClick={onHelp}>?</button>
      </div>
      <div className="v">{formatValue(w, kpi.kind, value)}</div>
      <div className="d">
        {delta && (
          <>
            <span className={delta.better === null ? undefined : delta.better ? "up" : "down"}>{delta.text}</span>{" "}
          </>
        )}
        {comparedWith(w.t, period)}
      </div>
      <Sparkline values={slots.map(kpi.value)} />
    </div>
  );
}

/** The slots' values as a line; a slot without a value leaves a gap in the points, not a zero. */
export function Sparkline({ values }: { values: Array<number | null> }) {
  const points = values
    .map((v, i) => (v === null ? null : { x: values.length > 1 ? (i / (values.length - 1)) * 100 : 50, v }))
    .filter((p): p is { x: number; v: number } => p !== null);
  if (points.length === 0) return <svg viewBox="0 0 100 26" aria-hidden="true" />;
  const max = Math.max(...points.map((p) => p.v));
  const min = Math.min(...points.map((p) => p.v));
  const line = points.map((p) => `${p.x.toFixed(1)},${(24 - ((p.v - min) / (max - min || 1)) * 20).toFixed(1)}`).join(" ");
  return (
    <svg viewBox="0 0 100 26" preserveAspectRatio="none" aria-hidden="true" data-testid="delivery-spark">
      <polyline points={line} fill="none" stroke="var(--accent)" strokeWidth="1.4" vectorEffect="non-scaling-stroke" />
    </svg>
  );
}
