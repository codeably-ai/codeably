"use client";

import { createContext, useCallback, useContext, useEffect, useLayoutEffect, useMemo, useRef, useState, useSyncExternalStore, type ReactNode } from "react";
import { usePathname } from "next/navigation";
import { useSystemBacklog } from "@/hooks/useSubsystemEvents";
import { onSettingSaved } from "@/lib/settingSaved";
import { applyTheme, fetchTheme, readCachedTheme, themeLogoUrl, type ThemeAnswer } from "@/lib/installationTheme";
import { currentThemeChoice, subscribeThemeChoice, type ThemeChoice } from "@/lib/themeChoice";
import { SystemEventType } from "@/types/system-events";

// 2026-12-03-2ab4c: the installation's theme, read once above SignInGate (the shell renders before anyone signs in) and
// outside the routes' boundary. It re-reads on window focus, on a save from the Appearance page and on ConfigChanged,
// which only diagnostics readers receive; the ETag keeps every repeat a 304. The shell reads the answer from here: the
// brand row, the brand sidebar, the powered-by line, the title and the icon.

/** Exported for tests, which hand the shell an answer without a read. */
export const InstallationThemeContext = createContext<ThemeAnswer | null>(null);
/** 2026-12-08-456f: the installation's theme whatever this browser chose; exported for tests like the one above. */
export const InstalledThemeContext = createContext<ThemeAnswer | null>(null);

/** The installation's theme as this browser shows it: null when none is set, not read yet, or codeably was chosen. */
export function useInstallationTheme(): ThemeAnswer | null {
  return useContext(InstallationThemeContext);
}

/** 2026-12-08-456f: the installation's active theme even while this browser shows codeably, for the menu's choice. */
export function useInstalledTheme(): ThemeAnswer | null {
  return useContext(InstalledThemeContext);
}

/** 2026-12-08-456f: this browser's theme choice; the server snapshot is the installation's theme. */
export function useThemeChoice(): ThemeChoice {
  return useSyncExternalStore(subscribeThemeChoice, currentThemeChoice, () => "installation" as const);
}

function useConfigEpoch(): number | null {
  const backlog = useSystemBacklog();
  return useMemo(() => {
    for (let i = backlog.length - 1; i >= 0; i--) {
      const event = backlog[i];
      if (event.type === SystemEventType.ConfigChanged) return event.epoch;
    }
    return null;
  }, [backlog]);
}

export function InstallationThemeProvider({ children }: { children: ReactNode }) {
  const [answer, setAnswer] = useState<ThemeAnswer | null>(null);
  const pathname = usePathname();
  const epoch = useConfigEpoch();
  const choice = useThemeChoice();
  const latest = useRef<AbortController | null>(null);

  const read = useCallback(async () => {
    latest.current?.abort();
    const controller = new AbortController();
    latest.current = controller;
    try {
      const next = await fetchTheme(controller.signal);
      if (controller.signal.aborted) return;
      applyTheme(next);
      setAnswer(next.active ? next : null);
    } catch {
      /* unreachable or refused: the last answer stays, as the cache did before the first paint */
    }
  }, []);

  // The cached answer first, so the shell agrees with what the boot script painted; then the read reconciles.
  // Review of 2ab4c: in a layout effect, so the brand row replaces the wordmark before the hydrated shell paints. Not a
  // lazy useState: the sidebar is server-rendered with no theme, and a first client render from the cache would not
  // hydrate. Until then the boot script's <html> marks paint the brand sidebar and hide the wordmark.
  useLayoutEffect(() => {
    setAnswer(readCachedTheme()?.answer ?? null);
  }, []);

  useEffect(() => {
    void read();
    const onFocus = () => void read();
    window.addEventListener("focus", onFocus);
    const offSaved = onSettingSaved("theme", () => void read());
    return () => {
      window.removeEventListener("focus", onFocus);
      offSaved();
      latest.current?.abort();
    };
  }, [read]);

  // A new config epoch may be a theme save. The backlog's replay can show an old epoch once: one more 304.
  useEffect(() => {
    if (epoch !== null) void read();
  }, [epoch, read]);

  // 2026-12-08-456f: a switch between codeably and the installation's theme applies the answer held again (the cached
  // one until the first read has answered).
  const held = useRef<ThemeAnswer | null>(null);
  useEffect(() => {
    held.current = answer;
  }, [answer]);
  // The store's choice, not the hydration snapshot `choice` still holds on the first run; `choice` is the trigger.
  useEffect(() => {
    applyTheme(held.current ?? readCachedTheme()?.answer ?? null, currentThemeChoice());
  }, [choice]);

  const shown = choice === "codeably" ? null : answer;

  // Next sets the title and the icon from metadata; a route change may set them again, so they are re-applied on it.
  // 2026-12-08-456f: what they were before the theme set them is kept, and put back when this browser chooses codeably.
  const original = useRef<{ title: string; icons: { link: HTMLLinkElement; href: string | null; type: string | null; sizes: string | null }[]; added: HTMLLinkElement[] } | null>(null);
  useEffect(() => {
    if (!shown) {
      if (original.current) {
        document.title = original.current.title;
        for (const icon of original.current.icons) {
          if (icon.href !== null) icon.link.setAttribute("href", icon.href);
          if (icon.type !== null) icon.link.setAttribute("type", icon.type);
          if (icon.sizes !== null) icon.link.setAttribute("sizes", icon.sizes);
        }
        original.current.added.forEach((link) => link.remove());
        original.current.added = [];
      }
      return;
    }
    const links = Array.from(document.querySelectorAll<HTMLLinkElement>('link[rel~="icon"]'));
    original.current ??= {
      title: document.title,
      icons: links.map((link) => ({ link, href: link.getAttribute("href"), type: link.getAttribute("type"), sizes: link.getAttribute("sizes") })),
      added: [],
    };
    if (shown.productName) document.title = shown.productName;
    const logo = themeLogoUrl(shown);
    if (!logo) return;
    if (links.length === 0) {
      const link = Object.assign(document.createElement("link"), { rel: "icon" });
      document.head.appendChild(link);
      links.push(link);
      original.current.added.push(link);
    }
    for (const link of links) {
      link.removeAttribute("type");
      link.removeAttribute("sizes");
      link.href = logo;
    }
  }, [shown, pathname]);

  return (
    <InstalledThemeContext.Provider value={answer}>
      <InstallationThemeContext.Provider value={shown}>{children}</InstallationThemeContext.Provider>
    </InstalledThemeContext.Provider>
  );
}
