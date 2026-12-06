"use client";

import { useCallback, useEffect, useState } from "react";

// 2026-12-06-6e96b: which overview cards are folded to their head and which groups to their header, remembered per
// browser like the series graph (useSeriesGraphCollapsed): read after mount, because the prerendered page has no
// storage; blocked storage leaves everything open.

export const OVERVIEW_COLLAPSE_KEY = "codeably.config-overview-collapsed";

export interface OverviewCollapse {
  cards: ReadonlySet<string>;
  groups: ReadonlySet<string>;
  toggleCard: (id: string) => void;
  toggleGroup: (id: string) => void;
  /** Fold every card given to its head; the groups stay open. */
  collapseAll: (cardIds: string[]) => void;
  /** Open every card and group. */
  expandAll: () => void;
}

interface Stored {
  cards: string[];
  groups: string[];
}

function read(): Stored {
  try {
    const raw = window.localStorage.getItem(OVERVIEW_COLLAPSE_KEY);
    const parsed = raw ? (JSON.parse(raw) as Partial<Stored>) : {};
    return {
      cards: Array.isArray(parsed.cards) ? parsed.cards.filter((c) => typeof c === "string") : [],
      groups: Array.isArray(parsed.groups) ? parsed.groups.filter((g) => typeof g === "string") : [],
    };
  } catch {
    return { cards: [], groups: [] };
  }
}

function write(state: { cards: ReadonlySet<string>; groups: ReadonlySet<string> }) {
  try {
    window.localStorage.setItem(OVERVIEW_COLLAPSE_KEY, JSON.stringify({ cards: [...state.cards], groups: [...state.groups] }));
  } catch {
    /* remembered for this page only */
  }
}

const toggled = (set: ReadonlySet<string>, id: string): Set<string> => {
  const next = new Set(set);
  if (next.has(id)) next.delete(id);
  else next.add(id);
  return next;
};

export function useOverviewCollapse(): OverviewCollapse {
  const [state, setState] = useState<{ cards: ReadonlySet<string>; groups: ReadonlySet<string> }>(
    () => ({ cards: new Set(), groups: new Set() }),
  );
  useEffect(() => {
    const stored = read();
    setState({ cards: new Set(stored.cards), groups: new Set(stored.groups) });
  }, []);
  const update = useCallback((next: (was: { cards: ReadonlySet<string>; groups: ReadonlySet<string> }) => { cards: ReadonlySet<string>; groups: ReadonlySet<string> }) => {
    setState((was) => {
      const now = next(was);
      write(now);
      return now;
    });
  }, []);
  const toggleCard = useCallback((id: string) => update((was) => ({ ...was, cards: toggled(was.cards, id) })), [update]);
  const toggleGroup = useCallback((id: string) => update((was) => ({ ...was, groups: toggled(was.groups, id) })), [update]);
  const collapseAll = useCallback((cardIds: string[]) => update((was) => ({ ...was, cards: new Set(cardIds) })), [update]);
  const expandAll = useCallback(() => update(() => ({ cards: new Set(), groups: new Set() })), [update]);
  return { cards: state.cards, groups: state.groups, toggleCard, toggleGroup, collapseAll, expandAll };
}
