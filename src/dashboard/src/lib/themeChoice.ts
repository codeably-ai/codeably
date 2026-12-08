// 2026-12-08-456f: whether this browser shows the installation's theme or codeably's own look, kept the way the
// appearance choice is (lib/appearance.ts). Only an installation with a theme of its own offers the choice; without one
// codeably is all there is and the stored value is never read. Blocked storage keeps the choice for this page only.

export type ThemeChoice = "installation" | "codeably";

export const THEME_CHOICE_KEY = "codeably.theme-choice";

let choice: ThemeChoice | null = null;
const listeners = new Set<() => void>();

function stored(): ThemeChoice {
  try {
    return window.localStorage.getItem(THEME_CHOICE_KEY) === "codeably" ? "codeably" : "installation";
  } catch {
    return "installation";
  }
}

/** The person's choice: the stored one, else the installation's theme. */
export function currentThemeChoice(): ThemeChoice {
  if (typeof window === "undefined") return "installation";
  choice ??= stored();
  return choice;
}

/** The person chose `next`: remembered for this browser, and every reader re-renders. */
export function chooseTheme(next: ThemeChoice): void {
  choice = next;
  try {
    window.localStorage.setItem(THEME_CHOICE_KEY, next);
  } catch {
    /* kept for this page only */
  }
  listeners.forEach((listener) => listener());
}

export function subscribeThemeChoice(listener: () => void): () => void {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

/** Tests: re-read storage on the next read, or start from `next`. */
export function resetThemeChoice(next?: ThemeChoice): void {
  choice = next ?? null;
  listeners.forEach((listener) => listener());
}
