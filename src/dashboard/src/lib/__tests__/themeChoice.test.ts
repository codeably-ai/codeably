import { beforeEach, describe, expect, it, vi } from "vitest";
import { chooseTheme, currentThemeChoice, resetThemeChoice, subscribeThemeChoice, THEME_CHOICE_KEY } from "../themeChoice";

// 2026-12-08-456f: the installation's theme or codeably's own look, per browser.

let backing: Map<string, string>;

beforeEach(() => {
  backing = new Map();
  Object.defineProperty(window, "localStorage", {
    configurable: true,
    value: {
      getItem: (k: string) => backing.get(k) ?? null,
      setItem: (k: string, v: string) => void backing.set(k, v),
      removeItem: (k: string) => void backing.delete(k),
    },
  });
  resetThemeChoice();
});

describe("themeChoice", () => {
  it("ThemeChoice_NothingStored_IsTheInstallations", () => {
    expect(currentThemeChoice()).toBe("installation");
  });

  it("ThemeChoice_ChooseCodeably_IsStoredAndNotifies", () => {
    const listener = vi.fn();
    const unsubscribe = subscribeThemeChoice(listener);
    chooseTheme("codeably");
    expect(backing.get(THEME_CHOICE_KEY)).toBe("codeably");
    expect(currentThemeChoice()).toBe("codeably");
    expect(listener).toHaveBeenCalledTimes(1);
    unsubscribe();
    resetThemeChoice();
    expect(currentThemeChoice()).toBe("codeably");
    resetThemeChoice("installation");
  });
});
