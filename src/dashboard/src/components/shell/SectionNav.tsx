"use client";

import { createContext, useContext, type ReactNode } from "react";
import Link from "next/link";
import { ArrowLeft, PanelLeft } from "lucide-react";
import { useT } from "@/hooks/useT";
import { SECTION_NAV_COLLAPSED_KEY, useSidebarCollapsed } from "@/hooks/useSidebarCollapsed";
import { cn } from "@/lib/utils";

// 2026-11-16-0440c: the list a settings area keeps beside its pages. The sidebar carries only the
// work; configuration and the running system are reached through the profile, and each brings
// its own sections plus the way back to the work.

// 2026-12-02-29a3a: a page of the work (a PoC) carries one too — its way back leads to its list, and on a phone the list
// is one row that scrolls sideways (strip) instead of a column above the page.

// 2026-12-06-de1f: the list folds to a narrow rail of its items' icons, like the app sidebar, remembered per browser —
// a page that needs the room (the settings overview) gets it from both rails. Folded, an item's label is its name for
// a screen reader and its tooltip; the group headings give way to a rule, the counts to a dot when they call for you.

const Collapsed = createContext(false);

/** Whether the section list around this item is folded to its icons. */
export const useSectionNavCollapsed = () => useContext(Collapsed);

export function SectionNav({ label, testId, back, strip, children }: {
  label: string; testId: string;
  /** Where the way back leads and what it says; the work ("/") when unset. */
  back?: { href: string; label: string };
  /** On a phone, one sideways-scrolling row instead of a column. */
  strip?: boolean;
  children: ReactNode;
}) {
  const t = useT();
  const [collapsed, toggle] = useSidebarCollapsed(SECTION_NAV_COLLAPSED_KEY);
  const backLabel = back?.label ?? t("shell.nav.backToWork");
  const toggleLabel = collapsed ? t("shell.sectionNav.expand") : t("shell.sectionNav.collapse");
  return (
    <nav
      aria-label={label}
      data-testid={testId}
      data-collapsed={collapsed ? "true" : "false"}
      className={cn("mock-shell section-nav", strip && "strip", collapsed && "collapsed")}
    >
      <div className="sn-top">
        <Link
          href={back?.href ?? "/"}
          className="sn-back"
          data-testid={`${testId}-back`}
          aria-label={collapsed ? backLabel : undefined}
          title={collapsed ? backLabel : undefined}
        >
          <ArrowLeft size={14} strokeWidth={2} aria-hidden="true" />
          <span className="sn-label">{backLabel}</span>
        </Link>
        <button
          type="button"
          className="sb-toggle sn-toggle"
          onClick={toggle}
          aria-label={toggleLabel}
          aria-expanded={!collapsed}
          title={toggleLabel}
          data-testid={`${testId}-toggle`}
        >
          <PanelLeft size={16} strokeWidth={1.8} aria-hidden="true" />
        </button>
      </div>
      <Collapsed.Provider value={collapsed}>{children}</Collapsed.Provider>
    </nav>
  );
}

export function SectionNavGroup({ label }: { label: string }) {
  return (
    <div className="nav-h" data-testid={`section-nav-group-${label}`}>
      {label}
    </div>
  );
}

/** A section list beside the page it belongs to. */
export function WithSectionNav({ nav, children }: { nav: ReactNode; children: ReactNode }) {
  return (
    <div className="with-section-nav">
      {nav}
      <div className="section-body">{children}</div>
    </div>
  );
}
