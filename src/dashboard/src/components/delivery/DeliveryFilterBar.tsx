"use client";

import { useEffect, useState } from "react";
import type { DeliveryChip, DeliveryFacets, DeliveryRequest, DeliveryView } from "@/lib/deliveryApi";
import { useT } from "@/hooks/useT";
import type { T } from "@/lib/i18n/translate";
import { isFiltered, resetFilter, toggled } from "@/lib/delivery/deliveryFilter";
import { outcomeLabel } from "@/lib/delivery/deliveryFormat";
import { starterLabel } from "@/lib/delivery/deliveryRuns";
import type { DeliveryKind, DeliveryOutcome } from "@/lib/deliveryApi";

// 2026-12-14-666cf: the Delivery filter bar (the approved mock) — a search, the kind, outcome, project and started-by
// chips with the server's counts, a date range, how many rows are shown, Reset and Copy link. Every change goes into
// the page URL; the search after a short pause in typing.

export const SEARCH_PAUSE_MS = 300;
const COPIED_MS = 1600;

type ListKey = "kinds" | "outcomes" | "projects" | "startedBy";

interface Group {
  key: ListKey;
  label: string;
  chips: DeliveryChip[];
  word: (value: string) => string;
  dot: boolean;
}

export function DeliveryFilterBar({ filter, view, onFilter }: {
  filter: DeliveryRequest; view: DeliveryView; onFilter: (next: DeliveryRequest) => void;
}) {
  const t = useT();
  const groups = groupsOf(t, view.facets);
  const attempts = view.tickets.reduce((n, row) => n + row.attempts.length, 0);
  return (
    <section className="filterbar" aria-label={t("delivery.filter.label")} data-testid="delivery-filters">
      <div className="fb-row">
        <SearchField value={filter.q} onSearch={(q) => onFilter({ ...filter, q })} />
        <DateRange filter={filter} onFilter={onFilter} />
      </div>
      {groups.map((g) => (
        <div className="fb-row" role="group" aria-label={g.label} key={g.key} data-testid={`delivery-group-${g.key}`}>
          <span className="fb-label">{g.label}</span>
          <span className="chips">
          {g.chips.map((c) => (
            <button key={c.value} type="button" className="chip" aria-pressed={filter[g.key].includes(c.value)}
              data-testid={`delivery-chip-${g.key}-${c.value}`}
              onClick={() => onFilter({ ...filter, [g.key]: toggled(filter[g.key], c.value) })}>
              {g.dot && <i className={`dot ${c.value}`} aria-hidden="true" />}
              {g.word(c.value)} <span className="n">{c.count}</span>
            </button>
          ))}
          </span>
        </div>
      ))}
      <div className="fb-foot">
        <span data-testid="delivery-shown">{t("delivery.filter.shown", { count: view.tickets.length, attempts })}</span>
        {view.truncated && <span className="warn">{t("delivery.filter.truncated")}</span>}
        <span className="grow" />
        {isFiltered(filter) && (
          <button type="button" className="link" data-testid="delivery-reset" onClick={() => onFilter(resetFilter(filter))}>
            {t("delivery.filter.reset")}
          </button>
        )}
        <CopyLink />
      </div>
    </section>
  );
}

function groupsOf(t: T, facets: DeliveryFacets): Group[] {
  return [
    { key: "kinds", label: t("delivery.filter.kind"), chips: facets.kinds, word: (v) => t(`delivery.kind.${v as DeliveryKind}`), dot: false },
    { key: "outcomes", label: t("delivery.filter.outcome"), chips: facets.outcomes, word: (v) => outcomeLabel(t, v as DeliveryOutcome), dot: true },
    { key: "projects", label: t("delivery.filter.project"), chips: facets.projects, word: (v) => v, dot: false },
    { key: "startedBy", label: t("delivery.filter.startedBy"), chips: facets.startedBy, word: (v) => starterLabel(t, v), dot: false },
  ];
}

function SearchField({ value, onSearch }: { value: string; onSearch: (q: string) => void }) {
  const t = useT();
  const [typed, setTyped] = useState(value);
  const [shown, setShown] = useState(value);
  const [sent, setSent] = useState(value);
  // The address changed: take its search unless it is the one this field sent, typed on since.
  if (value !== shown) {
    setShown(value);
    if (value !== sent) {
      setSent(value);
      setTyped(value);
    }
  }
  useEffect(() => {
    if (typed === value) return;
    const timer = setTimeout(() => {
      setSent(typed);
      onSearch(typed);
    }, SEARCH_PAUSE_MS);
    return () => clearTimeout(timer);
  }, [typed, value, onSearch]);
  return (
    <>
      <label htmlFor="delivery-q" className="fb-label">{t("delivery.filter.search")}</label>
      <input id="delivery-q" type="search" value={typed} placeholder={t("delivery.filter.searchHint")} data-testid="delivery-search"
        onChange={(e) => setTyped(e.target.value)} onKeyDown={(e) => { if (e.key === "Enter") onSearch(typed); }} />
    </>
  );
}

function DateRange({ filter, onFilter }: { filter: DeliveryRequest; onFilter: (next: DeliveryRequest) => void }) {
  const t = useT();
  const [from, setFrom] = useState(filter.from ?? "");
  const [to, setTo] = useState(filter.to ?? "");
  const [applied, setApplied] = useState(`${filter.from}|${filter.to}`);
  if (`${filter.from}|${filter.to}` !== applied) {
    setApplied(`${filter.from}|${filter.to}`);
    setFrom(filter.from ?? "");
    setTo(filter.to ?? "");
  }
  const pick = (nextFrom: string, nextTo: string) => {
    setFrom(nextFrom);
    setTo(nextTo);
    if (nextFrom && nextTo && nextFrom <= nextTo) onFilter({ ...filter, offset: 0, from: nextFrom, to: nextTo });
  };
  return (
    <span className="fb-dates" role="group" aria-label={t("delivery.filter.dates")}>
      <input type="date" aria-label={t("delivery.filter.from")} value={from} max={to || undefined} data-testid="delivery-from"
        onChange={(e) => pick(e.target.value, to)} />
      <input type="date" aria-label={t("delivery.filter.to")} value={to} min={from || undefined} data-testid="delivery-to"
        onChange={(e) => pick(from, e.target.value)} />
      {filter.from && (
        <button type="button" className="link" data-testid="delivery-clear-dates"
          onClick={() => { setFrom(""); setTo(""); onFilter({ ...filter, from: null, to: null }); }}>
          {t("delivery.filter.clearDates")}
        </button>
      )}
    </span>
  );
}

function CopyLink() {
  const t = useT();
  const [copied, setCopied] = useState(false);
  useEffect(() => {
    if (!copied) return;
    const timer = setTimeout(() => setCopied(false), COPIED_MS);
    return () => clearTimeout(timer);
  }, [copied]);
  const copy = () => navigator.clipboard.writeText(window.location.href).then(() => setCopied(true), () => setCopied(false));
  return (
    <button type="button" className="ghost" data-testid="delivery-copy" onClick={() => void copy()}>
      {copied ? t("delivery.filter.copied") : t("delivery.filter.copy")}
    </button>
  );
}
