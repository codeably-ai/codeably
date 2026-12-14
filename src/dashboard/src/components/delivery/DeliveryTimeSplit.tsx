"use client";

import { useState } from "react";
import type { DeliveryTimeSplit as Split } from "@/lib/deliveryApi";
import { useLanguage } from "@/hooks/useT";
import { formatDuration, wording } from "@/lib/delivery/deliveryFormat";
import { TIME_PARTS, partLabel, partSeconds } from "@/lib/delivery/deliveryRuns";

// 2026-12-14-666cf: where the view's time went — LLM, sandbox & tests, waiting for people, CI & deploy and an honest
// Other — as one bar with its parts' shares, the largest one named. The "?" says what each part is, and that CI &
// deploy covers PoC runs only.

export function DeliveryTimeSplit({ split }: { split: Split }) {
  const w = wording(useLanguage());
  const { t } = w;
  const [help, setHelp] = useState(false);
  const total = split.totalSeconds;
  const share = (seconds: number) => (total > 0 ? (seconds / total) * 100 : 0);
  return (
    <section className="panel" aria-labelledby="delivery-time" data-testid="delivery-time">
      <div className="panel-head">
        <h2 id="delivery-time">
          {t("delivery.time.title")}{" "}
          <span className="range">· {t("delivery.time.total", { value: formatDuration(w, total) })}</span>{" "}
          <button type="button" className="kq" aria-expanded={help} aria-label={t("delivery.time.title")}
            data-testid="delivery-time-help" onClick={() => setHelp(!help)}>?</button>
        </h2>
        {split.largest && (
          <span className="sub" data-testid="delivery-time-largest">{t("delivery.time.largest", { part: partLabel(t, split.largest) })}</span>
        )}
      </div>
      {help && <p className="sub" role="note">{t("delivery.time.help")}</p>}
      {total <= 0 ? (
        <p className="sub">{t("delivery.time.empty")}</p>
      ) : (
        <>
          <div className="tsplit" role="img" aria-label={t("delivery.time.title")}>
            {TIME_PARTS.map((p) => <span key={p} className={`part ${p}`} style={{ width: `${share(partSeconds(split, p))}%` }} />)}
          </div>
          <div className="tkeys">
            {TIME_PARTS.map((p) => (
              <span key={p} data-testid={`delivery-time-${p}`}>
                <i className={`part ${p}`} aria-hidden="true" />{partLabel(t, p)}{" "}
                <b>{formatDuration(w, partSeconds(split, p))} · {Math.round(share(partSeconds(split, p)))}%</b>
              </span>
            ))}
          </div>
        </>
      )}
    </section>
  );
}
