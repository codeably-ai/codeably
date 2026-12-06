"use client";

import { useCallback, useEffect, useState } from "react";

// 2026-11-16-0440c: whether the sidebar shows icons only, remembered per browser. Read after
// mount, because the prerendered shell has no storage; blocked storage leaves it wide.

const KEY = "codeably.sidebar-collapsed";
/** 2026-12-06-de1f: a settings area's section list folds the same way, remembered on its own. */
export const SECTION_NAV_COLLAPSED_KEY = "codeably.section-nav-collapsed";

export function useSidebarCollapsed(key: string = KEY): [boolean, () => void] {
  const [collapsed, setCollapsed] = useState(false);
  useEffect(() => {
    try {
      setCollapsed(window.localStorage.getItem(key) === "1");
    } catch {
      /* stays wide */
    }
  }, [key]);
  const toggle = useCallback(() => {
    setCollapsed((was) => {
      try {
        window.localStorage.setItem(key, was ? "0" : "1");
      } catch {
        /* remembered for this page only */
      }
      return !was;
    });
  }, [key]);
  return [collapsed, toggle];
}
