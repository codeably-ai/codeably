"use client";

import { useEffect, useMemo, useRef, useState } from "react";
import Link from "next/link";
import { useT } from "@/hooks/useT";
import { OverviewCardBody } from "./OverviewCard";
import { useElementWidth } from "./useElementWidth";
import {
  NEIGHBOUR_H, NEIGHBOUR_W, STACK_OVER, focusImpact, focusLayout, focusNeighbours, kindCount, kindTitle, stackColumn,
  type FocusGraph, type FocusObject, type PlacedEntry,
} from "./overviewFocusView";

// 2026-12-06-322b: one object in the middle with all its rows; who uses it on the left, wired into its head; what it
// uses on the right, wired from the row that names it. More than three of one kind stack into one card that opens. A
// neighbour's click puts it in the middle; the trail of the last six walks back; the impact line counts what a change
// to it reaches. After a neighbour or trail click the keyboard focus moves to the card in the middle; an opened stack
// stacks again from its column's head.

const NONE: ReadonlySet<string> = new Set();

export function OverviewFocusPanel({ graph, focused, trail, onFocus }: {
  graph: FocusGraph;
  focused: FocusObject;
  trail: readonly string[];
  onFocus: (id: string) => void;
}) {
  const t = useT();
  const [setBox, width] = useElementWidth<HTMLDivElement>();
  // Opened stacks, per focused object: a stack opened for one object stays a stack for the next.
  const [opened, setOpened] = useState<{ focus: string; keys: ReadonlySet<string> }>({ focus: "", keys: new Set() });
  const open = useMemo(() => (opened.focus === focused.id ? opened.keys : NONE), [opened, focused.id]);
  const openStack = (key: string) => setOpened({ focus: focused.id, keys: new Set([...open, key]) });
  const stackAgain = (side: "in" | "out") =>
    setOpened({ focus: focused.id, keys: new Set([...open].filter((key) => !key.startsWith(`${side}:`))) });

  // A click on a neighbour or a trail step moves the keyboard focus to the new centre card once it is drawn.
  const centre = useRef<HTMLDivElement>(null);
  const follow = useRef(false);
  const walk = (id: string) => {
    follow.current = true;
    onFocus(id);
  };
  useEffect(() => {
    if (!follow.current) return;
    follow.current = false;
    centre.current?.focus({ preventScroll: true });
  }, [focused.id]);

  const { usedBy, uses } = useMemo(() => focusNeighbours(graph, focused.id), [graph, focused.id]);
  const layout = useMemo(
    () => focusLayout(focused, stackColumn(usedBy, "in", open), stackColumn(uses, "out", open), width),
    [focused, usedBy, uses, open, width],
  );
  const impact = useMemo(() => focusImpact(graph, focused.id), [graph, focused.id]);
  const impactText = impact.length > 0
    ? t("config.overview.focus.impact", { name: focused.name, list: impact.map((i) => kindCount(t, i.kind, i.count)).join(", ") })
    : t("config.overview.focus.impactNone", { name: focused.name });

  const neighbour = (p: PlacedEntry) => {
    const style = { left: p.x, top: p.y, width: NEIGHBOUR_W, height: NEIGHBOUR_H };
    if (p.entry.type === "stack") {
      const { kind, key, members } = p.entry;
      const problems = members.filter((m) => m.object.tone === "bad" || m.object.tone === "warn").length;
      const status = problems > 0 ? t("config.overview.glance.toLook", { count: problems }) : t("config.overview.glance.allOk");
      const what = kindCount(t, kind, members.length);
      return (
        <button
          key={key}
          type="button"
          className={`co-nb stack kind-${kind} tone-${p.tone}`}
          style={style}
          aria-label={t("config.overview.focus.stackShow", { what })}
          onClick={() => openStack(key)}
          data-testid={`co-nb-stack-${key}`}
        >
          <span className="co-nb-k"><span className="co-kind-dot" aria-hidden="true" /><span className="co-nb-kind">{kindTitle(t, kind)}</span><span className="co-nb-status">{status}</span></span>
          <span className="co-nb-name">{what}</span>
          <span className="co-nb-sub">
            {members.length > STACK_OVER
              ? t("config.overview.focus.stackMore", {
                names: members.slice(0, STACK_OVER).map((m) => m.object.name).join(", "), count: members.length - STACK_OVER,
              })
              : members.map((m) => m.object.name).join(", ")}
          </span>
        </button>
      );
    }
    const o = p.entry.neighbour.object;
    return (
      <button
        key={o.id}
        type="button"
        className={`co-nb kind-${o.kind} tone-${o.tone}`}
        style={style}
        aria-label={t("config.overview.focus.neighbourLabel", { kind: o.kindLabel, name: o.name, status: o.pill.text })}
        onClick={() => walk(o.id)}
        data-testid={`co-nb-${o.id}`}
      >
        <span className="co-nb-k"><span className="co-kind-dot" aria-hidden="true" /><span className="co-nb-kind">{o.kindLabel}</span><span className="co-nb-status">{o.pill.text}</span></span>
        <span className="co-nb-name">{o.name}</span>
        <span className="co-nb-sub">{o.sub}</span>
      </button>
    );
  };

  return (
    <section className="co-focus" aria-label={t("config.overview.focus.label")} data-testid="co-focus">
      <nav className="co-trail" aria-label={t("config.overview.focus.trail")} data-testid="co-trail">
        {trail.map((id, i) => {
          const o = graph.byId.get(id);
          if (!o) return null;
          const last = i === trail.length - 1;
          return (
            <span key={id} className="co-trail-step">
              <button
                type="button"
                className={last ? "current" : undefined}
                aria-current={last ? "true" : undefined}
                onClick={() => walk(id)}
                data-testid={`co-trail-${id}`}
              >
                {o.name}
              </button>
              {!last && <span className="co-trail-sep" aria-hidden="true">›</span>}
            </span>
          );
        })}
      </nav>
      <p className="co-impact" data-testid="co-impact">{impactText}</p>

      <div className="co-focus-scroll" ref={setBox}>
        <div className="co-focus-canvas" style={{ width: layout.width, height: layout.height }}>
          {(["in", "out"] as const).map((side) => (
            <div key={side} className="co-col-h" style={{ left: side === "in" ? 0 : layout.rightX, width: NEIGHBOUR_W }}>
              <span>
                {side === "in"
                  ? t("config.overview.focus.usedBy", { count: usedBy.length })
                  : t("config.overview.focus.uses", { count: uses.length })}
              </span>
              {[...open].some((key) => key.startsWith(`${side}:`)) && (
                <button
                  type="button"
                  className="co-col-fold"
                  aria-label={t("config.overview.focus.stackAgainLabel")}
                  onClick={() => stackAgain(side)}
                  data-testid={`co-stack-again-${side}`}
                >
                  {t("config.overview.focus.stackAgain")}
                </button>
              )}
            </div>
          ))}
          <svg className="co-focus-wires" width={layout.width} height={layout.height} aria-hidden="true">
            {layout.wires.map((w) => (
              <g key={w.key} className={`co-fw tone-${w.tone}`} data-testid={`co-fw-${w.key}`}>
                <path d={w.d} />
                <circle cx={w.x2} cy={w.y2} r={3.5} />
              </g>
            ))}
          </svg>
          {layout.wires.map((w) => w.label && (
            <span key={w.key} className="co-fw-label" style={{ left: w.label.x, top: w.label.y }} aria-hidden="true">{w.label.text}</span>
          ))}
          {layout.left.map(neighbour)}
          {layout.right.map(neighbour)}
          <div
            ref={centre}
            tabIndex={-1}
            aria-label={t("config.overview.focus.neighbourLabel", { kind: focused.kindLabel, name: focused.name, status: focused.pill.text })}
            className={`co-card co-centre kind-${focused.kind} tone-${focused.tone}`}
            style={{ left: layout.centre.x, top: layout.centre.y, width: layout.centre.w, height: layout.centre.h }}
            data-testid={`co-centre-${focused.id}`}
          >
            <div className="co-head">
              <div className="co-kindline">
                <span className="co-kind-dot" aria-hidden="true" />
                <span className="co-kind">{focused.kindLabel}</span>
                <span className={`co-pill tone-${focused.pill.tone}`}>{focused.pill.text}</span>
              </div>
              <div className="co-nameline">
                <h2 className="co-name" title={focused.name}>{focused.name}</h2>
                <Link className="co-open" href={focused.href} data-testid="co-centre-edit">{t("config.overview.focus.edit")}</Link>
              </div>
            </div>
            <OverviewCardBody id={focused.id} rows={focused.rows} stats={focused.stats} />
          </div>
        </div>
      </div>
      <p className="co-focus-hint">{t("config.overview.focus.hint")}</p>
    </section>
  );
}
