"use client";

import { createContext, useContext, type ReactNode } from "react";
import type { StartupFindings } from "@/lib/findingsApi";
import { useFindings } from "@/lib/useFindings";
import { useShellScope } from "@/hooks/useShellScope";

// 2026-12-14-666cj: the shell reads the server's findings once for both banners. Two reads of the same address were two
// requests on a first load, the second queued in the browser behind the first; one read is one answer. Only a full-scope
// caller follows the hub, as the degraded banner did on its own.

const FindingsContext = createContext<StartupFindings | null>(null);

export function FindingsProvider({ children }: { children: ReactNode }) {
  const scope = useShellScope();
  const findings = useFindings(scope === "full");
  return <FindingsContext.Provider value={findings}>{children}</FindingsContext.Provider>;
}

/** The shell's findings; null while unread, when unreachable, or outside a FindingsProvider. */
export function useShellFindings(): StartupFindings | null {
  return useContext(FindingsContext);
}
