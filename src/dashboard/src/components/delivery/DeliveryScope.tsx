"use client";

import type { DeliveryAnswerPeriod, DeliveryPeriod } from "@/lib/deliveryApi";
import { useT } from "@/hooks/useT";
import { formatSpan } from "@/lib/delivery/deliveryFormat";

// 2026-10-25-0099c: the period switch. 2026-12-14-666cf: the project chips moved into the filter bar; while a date
// range is chosen no period is pressed, and choosing one returns to it.

const PERIODS: readonly DeliveryPeriod[] = ["day", "week", "month"];

export function DeliveryPeriodSwitch({ period, onPeriod }: { period: DeliveryAnswerPeriod; onPeriod: (p: DeliveryPeriod) => void }) {
  const t = useT();
  return (
    <div className="seg" role="group" aria-label={t("delivery.period.label")}>
      {PERIODS.map((p) => (
        <button key={p} type="button" aria-pressed={p === period} data-testid={`delivery-period-${p}`} onClick={() => onPeriod(p)}>
          {t(`delivery.period.${p}`)}
        </button>
      ))}
    </div>
  );
}

/** 2026-11-12-aeddb: step back and forth by whole periods; next stops at the current one. A range has no steps. */
export function DeliveryPeriodNav({
  period, offset, from, to, onOffset,
}: { period: DeliveryAnswerPeriod; offset: number; from: string; to: string; onOffset: (offset: number) => void }) {
  const t = useT();
  if (period === "range") {
    return (
      <div className="seg nav" role="group" aria-label={t("delivery.period.range")}>
        <span className="span mono" data-testid="delivery-span">{formatSpan(period, from, to)}</span>
      </div>
    );
  }
  return (
    <div className="seg nav" role="group" aria-label={t("delivery.period.move")}>
      <button type="button" aria-label={t(`delivery.period.previous.${period}`)} data-testid="delivery-previous" onClick={() => onOffset(offset + 1)}>
        ‹
      </button>
      <span className="span mono" data-testid="delivery-span">{formatSpan(period, from, to)}</span>
      <button type="button" aria-label={t(`delivery.period.next.${period}`)} data-testid="delivery-next" disabled={offset === 0} onClick={() => onOffset(offset - 1)}>
        ›
      </button>
    </div>
  );
}
