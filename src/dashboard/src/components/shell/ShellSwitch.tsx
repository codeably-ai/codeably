"use client";

import type { ReactNode } from "react";
import { usePathname } from "next/navigation";

// 2026-12-20-7534a: the routes a PoC viewer passes through render bare — no sidebar, no providers, no reads. A viewer
// signing in to a PoC is not a dashboard user, and the shell's own calls would note them as one. The authority's callback
// is bare too: an interactive sign-in for a PoC returns through it, and a dashboard user reaches the shell a moment later.

/** Routes that render without the shell. */
export const BARE_ROUTES = ["/poc-sign-in", "/signin-callback"];

export function ShellSwitch({ bare, children }: { bare: ReactNode; children: ReactNode }) {
  const path = usePathname();
  return <>{BARE_ROUTES.includes(path ?? "") ? bare : children}</>;
}
