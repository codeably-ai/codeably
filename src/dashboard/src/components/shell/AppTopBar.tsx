"use client";

import { yourMoveCount } from "@/components/tickets/holds/holdWords";
import { useHoldsAdmin } from "@/hooks/useHoldsAdmin";
import { useEffect, useRef, useState } from "react";
import Link from "next/link";
import { Bell, Search } from "lucide-react";
import { useT } from "@/hooks/useT";
import { ticketBucketHref } from "@/lib/TicketBucketFilter";
import { useTicketList } from "@/lib/tickets/TicketListProvider";
import { useShellScope } from "@/hooks/useShellScope";
import { CommandPalette } from "./palette/CommandPalette";

// 2026-11-16-0440c: the bar above every page — one search field and the bell. The bell has no feed behind it yet; it
// opens what waits on you and carries a dot while anything does.
// 2026-12-01-7cfbb: both are for a caller the whole shell is for; anyone else gets the bar empty.
// 2026-12-14-666ch: the field is a trigger — click, Enter/Space or ⌘K (Ctrl K) opens the search over conversations,
// tickets, PoCs, series, pages and settings (CommandPalette). Focus alone does not open it, so Tab passes it.

export function AppTopBar() {
  if (useShellScope() !== "full") return <header className="app-topbar" data-testid="app-topbar" />;
  return <SearchAndBell />;
}

function SearchAndBell() {
  const t = useT();
  const trigger = useRef<HTMLButtonElement>(null);
  const [open, setOpen] = useState(false);
  const needsYou = yourMoveCount(useTicketList().list?.counts, useHoldsAdmin()) ?? 0; // 2026-11-23-31dcg

  useEffect(() => {
    const openOnK = (event: KeyboardEvent) => {
      if ((event.metaKey || event.ctrlKey) && event.key.toLowerCase() === "k") {
        event.preventDefault();
        setOpen(true);
      }
    };
    window.addEventListener("keydown", openOnK);
    return () => window.removeEventListener("keydown", openOnK);
  }, []);

  const close = () => {
    setOpen(false);
    trigger.current?.focus();
  };

  return (
    <header className="app-topbar" data-testid="app-topbar">
      <button
        ref={trigger}
        type="button"
        className="tb-search"
        aria-haspopup="dialog"
        aria-expanded={open}
        onClick={() => setOpen(true)}
        data-testid="topbar-search"
      >
        <Search size={15} strokeWidth={2} aria-hidden="true" />
        <span className="tb-search-text">{t("shell.search.placeholder")}</span>
        <kbd aria-hidden="true">⌘K</kbd>
      </button>
      <CommandPalette open={open} onClose={close} />
      <Link
        href={ticketBucketHref("needs-you")}
        className="tb-bell"
        aria-label={needsYou > 0 ? t("shell.bell.waiting", { count: needsYou }) : t("shell.bell.nothing")}
        title={needsYou > 0 ? t("shell.bell.waiting", { count: needsYou }) : t("shell.bell.nothing")}
        data-testid="topbar-bell"
      >
        <Bell size={17} strokeWidth={1.9} aria-hidden="true" />
        {needsYou > 0 && <span className="tb-bell-dot" data-testid="topbar-bell-dot" />}
      </Link>
    </header>
  );
}
