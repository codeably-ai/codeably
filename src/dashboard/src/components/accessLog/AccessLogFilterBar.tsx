"use client";

import { useState } from "react";
import { useT } from "@/hooks/useT";
import type { AccessLogFilters } from "@/lib/accessLogApi";

// 2026-12-20-7534f: the access log's filter bar — connection, person, PoC, project, run, outcome and a period. Nothing is
// asked until Apply; the server filters.

const TEXT_FILTERS = ["connection", "person", "poc", "project", "run"] as const;

export function AccessLogFilterBar({ value, onApply }: { value: AccessLogFilters; onApply: (filters: AccessLogFilters) => void }) {
  const t = useT();
  const [draft, setDraft] = useState<AccessLogFilters>(value);
  const set = (key: keyof AccessLogFilters, v: string) => setDraft((d) => ({ ...d, [key]: v }));
  return (
    <form
      className="flex flex-wrap items-end gap-2"
      data-testid="access-log-filters"
      onSubmit={(event) => { event.preventDefault(); onApply({ ...draft }); }}
    >
      {TEXT_FILTERS.map((key) => (
        <label key={key} className="poc-meta">
          {t(`accessLog.filter.${key}`)}
          <input className="input" value={draft[key] ?? ""} data-testid={`access-log-filter-${key}`}
            onChange={(event) => set(key, event.target.value)} />
        </label>
      ))}
      <label className="poc-meta">
        {t("accessLog.filter.outcome")}
        <select className="input" value={draft.outcome ?? ""} data-testid="access-log-filter-outcome"
          onChange={(event) => set("outcome", event.target.value)}>
          <option value="">{t("accessLog.filter.any")}</option>
          <option value="answered">{t("accessLog.answered")}</option>
          <option value="refused">{t("accessLog.refused")}</option>
        </select>
      </label>
      {(["from", "to"] as const).map((key) => (
        <label key={key} className="poc-meta">
          {t(`accessLog.filter.${key}`)}
          <input type="date" className="input" value={draft[key] ?? ""} data-testid={`access-log-filter-${key}`}
            onChange={(event) => set(key, event.target.value)} />
        </label>
      ))}
      <button type="submit" className="btn sm primary" data-testid="access-log-apply">{t("accessLog.apply")}</button>
    </form>
  );
}
