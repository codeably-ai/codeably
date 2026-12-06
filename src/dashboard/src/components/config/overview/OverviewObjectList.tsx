"use client";

import { useEffect, useMemo, useState, type CSSProperties } from "react";
import { useT } from "@/hooks/useT";
import { alikeKey, isProblem, kindTitle, objectList, type FocusGraph, type FocusKind } from "./overviewFocusView";

// 2026-12-06-322b: every object of the overview, grouped by kind — found by name, narrowed to what needs a look or to
// one kind (a glance tile), projects with one wiring stacked into a row that opens. A click puts the object in the middle.

/** 2026-12-06-de1f: the list's width — fixed, so the focus panel gets the rest and the list never squeezes it. */
export const LIST_W = 280;

export function OverviewObjectList({ graph, focused, kind, onKind, onFocus }: {
  graph: FocusGraph;
  focused: string | null;
  kind: FocusKind | null;
  onKind: (kind: FocusKind | null) => void;
  onFocus: (id: string) => void;
}) {
  const t = useT();
  const [query, setQuery] = useState("");
  const [needsALook, setNeedsALook] = useState(false);
  const [open, setOpen] = useState<ReadonlySet<string>>(() => new Set());
  const groups = useMemo(() => objectList(graph, { query, needsALook, kind }, open), [graph, query, needsALook, kind, open]);
  const problems = useMemo(() => graph.objects.filter(isProblem).length, [graph]);
  // The object in the middle is shown in the list: a stack holding it opens.
  useEffect(() => {
    if (!focused || graph.byId.get(focused)?.kind !== "project") return;
    const key = alikeKey(graph, focused);
    setOpen((was) => (was.has(key) ? was : new Set([...was, key])));
  }, [graph, focused]);
  const toggle = (key: string) => setOpen((was) => {
    const next = new Set(was);
    if (next.has(key)) next.delete(key);
    else next.add(key);
    return next;
  });

  return (
    <aside
      className="co-list"
      style={{ "--co-list-w": `${LIST_W}px` } as CSSProperties}
      aria-label={t("config.overview.list.label")}
      data-testid="co-list"
    >
      <input
        type="search"
        className="co-find"
        aria-label={t("config.overview.list.find")}
        placeholder={t("config.overview.list.find")}
        value={query}
        onChange={(e) => setQuery(e.target.value)}
        data-testid="co-find"
      />
      <div className="co-seg" role="group" aria-label={t("config.overview.list.show")}>
        <button type="button" aria-pressed={!needsALook} onClick={() => setNeedsALook(false)} data-testid="co-show-all">
          {t("config.overview.list.all")}
        </button>
        <button type="button" aria-pressed={needsALook} onClick={() => setNeedsALook(true)} data-testid="co-show-problems">
          {t("config.overview.list.needsALook", { count: problems })}
        </button>
      </div>
      {kind && (
        <button
          type="button"
          className="co-kind-chip"
          aria-label={t("config.overview.list.clearKind", { kind: kindTitle(t, kind) })}
          onClick={() => onKind(null)}
          data-testid="co-kind-clear"
        >
          {kindTitle(t, kind)} <span aria-hidden="true">✕</span>
        </button>
      )}
      <div className="co-list-body">
        {groups.length === 0 && <p className="co-list-empty">{t("config.overview.list.empty")}</p>}
        {groups.map((g) => (
          <div key={g.kind} className={`co-list-group kind-${g.kind}`} data-testid={`co-list-group-${g.kind}`}>
            <div className="co-list-h">
              <span className="co-kind-dot" aria-hidden="true" />
              <span className="co-list-title">{kindTitle(t, g.kind)}</span>
              <span className="co-list-n">{g.count}</span>
            </div>
            {g.rows.map((row) => row.type === "alike" ? (
              <button
                key={row.key}
                type="button"
                className={`co-list-row alike tone-${row.tone}`}
                aria-expanded={row.open}
                onClick={() => toggle(row.key)}
                data-testid={`co-list-alike-${row.members[0].id}`}
                data-tone={row.tone}
              >
                <span aria-hidden="true" className="co-list-fold">{row.open ? "▾" : "▸"}</span>
                <span className="co-list-dot" aria-hidden="true" />
                <span className="co-list-name">{t("config.overview.list.alike", { count: row.members.length, names: row.names.join(" · ") })}</span>
                {row.problems > 0 && <span className="co-list-meta">{t("config.overview.glance.toLook", { count: row.problems })}</span>}
              </button>
            ) : (
              <button
                key={row.object.id}
                type="button"
                className={`co-list-row tone-${row.object.tone}${row.nested ? " nested" : ""}${focused === row.object.id ? " current" : ""}`}
                aria-current={focused === row.object.id ? "true" : undefined}
                onClick={() => onFocus(row.object.id)}
                data-testid={`co-list-row-${row.object.id}`}
              >
                <span className="co-list-dot" aria-hidden="true" />
                <span className="co-list-name">{row.object.name}</span>
                {isProblem(row.object) && <span className="co-list-meta">{row.object.pill.text}</span>}
              </button>
            ))}
          </div>
        ))}
      </div>
    </aside>
  );
}
