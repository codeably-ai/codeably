"use client";

import { useCallback, useEffect, useState } from "react";

// 2026-12-06-6e96b: which overview cards are folded to their head and which groups to their header, remembered per
// browser like the series graph (useSeriesGraphCollapsed): read after mount, because the prerendered page has no
// storage; blocked storage leaves the defaults. 2026-12-06-322b: a card is folded by default — the map is the second
// view, read for its wiring — so what is remembered is the cards a person opened (under a new key: the old one held
// the folded cards).

export const OVERVIEW_COLLAPSE_KEY = "codeably.config-overview-opened";

export interface OverviewCollapse {
  /** The cards opened; every other card is folded. */
  opened: ReadonlySet<string>;
  groups: ReadonlySet<string>;
  toggleCard: (id: string) => void;
  toggleGroup: (id: string) => void;
  /** Fold every card; the groups stay as they are. */
  collapseAll: () => void;
  /** Open every card given and every group. */
  expandAll: (cardIds: string[]) => void;
}

interface Stored {
  opened: string[];
  groups: string[];
}

interface Folds {
  opened: ReadonlySet<string>;
  groups: ReadonlySet<string>;
}

function read(): Stored {
  try {
    const raw = window.localStorage.getItem(OVERVIEW_COLLAPSE_KEY);
    const parsed = raw ? (JSON.parse(raw) as Partial<Stored>) : {};
    return {
      opened: Array.isArray(parsed.opened) ? parsed.opened.filter((c) => typeof c === "string") : [],
      groups: Array.isArray(parsed.groups) ? parsed.groups.filter((g) => typeof g === "string") : [],
    };
  } catch {
    return { opened: [], groups: [] };
  }
}

function write(state: Folds) {
  try {
    window.localStorage.setItem(OVERVIEW_COLLAPSE_KEY, JSON.stringify({ opened: [...state.opened], groups: [...state.groups] }));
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

/** The folded cards among `cardIds`: every one not opened. */
export function foldedCards(cardIds: string[], opened: ReadonlySet<string>): Set<string> {
  return new Set(cardIds.filter((id) => !opened.has(id)));
}

export function useOverviewCollapse(): OverviewCollapse {
  const [state, setState] = useState<Folds>(() => ({ opened: new Set(), groups: new Set() }));
  useEffect(() => {
    const stored = read();
    setState({ opened: new Set(stored.opened), groups: new Set(stored.groups) });
  }, []);
  const update = useCallback((next: (was: Folds) => Folds) => {
    setState((was) => {
      const now = next(was);
      write(now);
      return now;
    });
  }, []);
  const toggleCard = useCallback((id: string) => update((was) => ({ ...was, opened: toggled(was.opened, id) })), [update]);
  const toggleGroup = useCallback((id: string) => update((was) => ({ ...was, groups: toggled(was.groups, id) })), [update]);
  const collapseAll = useCallback(() => update((was) => ({ ...was, opened: new Set() })), [update]);
  const expandAll = useCallback((cardIds: string[]) => update(() => ({ opened: new Set(cardIds), groups: new Set() })), [update]);
  return { opened: state.opened, groups: state.groups, toggleCard, toggleGroup, collapseAll, expandAll };
}
