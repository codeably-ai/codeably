import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, render, screen, waitFor } from "@testing-library/react";
import { EventStoreProvider } from "@/lib/eventStore/EventStoreProvider";
import { EventStore } from "@/lib/eventStore/eventStore";
import { createFakeSource } from "@/lib/eventStore/__tests__/fakes";
import { SystemEventType, type SystemEvent } from "@/types/system-events";
import type { ThemeAnswer } from "@/lib/installationTheme";

// 2026-12-03-2ab4c: the provider reads the theme, re-reads it on a config change, and keeps the themed title and icon
// across route changes (Next sets them again from metadata).

const nav = vi.hoisted(() => ({ pathname: "/" }));
vi.mock("next/navigation", () => ({ usePathname: () => nav.pathname }));
vi.mock("@/hooks/useShellScope", () => ({ useShellScope: () => "unknown" }));

import { InstallationThemeProvider, useInstallationTheme, useInstalledTheme } from "../InstallationThemeProvider";
import { chooseTheme, resetThemeChoice } from "@/lib/themeChoice";
import { pinnedAppearance, resetAppearance } from "@/lib/appearance";

const ANSWER: ThemeAnswer = {
  active: true, productName: "Fleet Console", subtitle: null, sidebar: "neutral",
  variants: { dark: { colors: { "app-brand": "#5b6bff" }, brandSidebar: null } },
  fontFamily: null, radiusPx: null, hasLogo: true, version: "0123456789abcdef",
};

let reads: number;

function Probe() {
  return (
    <>
      <span data-testid="probe">{useInstallationTheme()?.productName ?? "none"}</span>
      <span data-testid="installed">{useInstalledTheme()?.productName ?? "none"}</span>
    </>
  );
}

function stubStorage() {
  const backing = new Map<string, string>();
  Object.defineProperty(window, "localStorage", {
    configurable: true,
    value: {
      getItem: (k: string) => backing.get(k) ?? null,
      setItem: (k: string, v: string) => void backing.set(k, v),
      removeItem: (k: string) => void backing.delete(k),
    },
  });
}

beforeEach(() => {
  stubStorage();
  resetThemeChoice();
  resetAppearance();
  reads = 0;
  nav.pathname = "/";
  document.title = "codeably.ai";
  document.head.querySelectorAll('link[rel~="icon"]').forEach((link) => link.remove());
  const icon = Object.assign(document.createElement("link"), { rel: "icon", href: "/icon.svg", type: "image/svg+xml" });
  document.head.appendChild(icon);
  vi.stubGlobal("fetch", vi.fn(async () => {
    reads++;
    return new Response(JSON.stringify(ANSWER), { status: 200, headers: { "content-type": "application/json" } });
  }));
});

afterEach(() => vi.unstubAllGlobals());

function renderAt(store: EventStore) {
  return render(
    <EventStoreProvider store={store}>
      <InstallationThemeProvider><Probe /></InstallationThemeProvider>
    </EventStoreProvider>,
  );
}

describe("InstallationThemeProvider", () => {
  it("TitleAndIcon_AfterAPathnameChange_StayThemed", async () => {
    const view = renderAt(new EventStore(createFakeSource().source));
    await waitFor(() => expect(screen.getByTestId("probe")).toHaveTextContent("Fleet Console"));
    expect(document.title).toBe("Fleet Console");
    const icon = document.head.querySelector<HTMLLinkElement>('link[rel~="icon"]')!;
    expect(icon.getAttribute("href")).toBe("/api/theme/logo?v=0123456789abcdef");
    expect(icon.hasAttribute("type")).toBe(false);

    // Next writes its metadata again on navigation; the theme is applied after it.
    document.title = "codeably.ai";
    icon.setAttribute("href", "/icon.svg");
    nav.pathname = "/tickets";
    view.rerender(
      <EventStoreProvider store={new EventStore(createFakeSource().source)}>
        <InstallationThemeProvider><Probe /></InstallationThemeProvider>
      </EventStoreProvider>,
    );
    await waitFor(() => expect(document.title).toBe("Fleet Console"));
    expect(icon.getAttribute("href")).toBe("/api/theme/logo?v=0123456789abcdef");
  });

  it("ConfigChanged_ReadsTheThemeAgain", async () => {
    const fake = createFakeSource();
    const store = new EventStore(fake.source);
    const release = store.systemScope().acquire();
    renderAt(store);
    await waitFor(() => expect(reads).toBe(1));
    const event = { source: "config", type: SystemEventType.ConfigChanged, timestamp: "2026-12-03T12:00:00Z", epoch: 7, actor: "ops" };
    await act(async () => fake.emitSystem(event as SystemEvent));
    await waitFor(() => expect(reads).toBe(2));
    release();
  });

  // 2026-12-08-456f: codeably chosen — the shell shows codeably (no theme, codeably's title and icon) while the menu
  // still knows the installation's theme; back to the installation's, it is applied again.
  it("ThemeChoice_Codeably_ShowsNoTheme_ButKeepsTheInstalledOne", async () => {
    renderAt(new EventStore(createFakeSource().source));
    await waitFor(() => expect(screen.getByTestId("probe")).toHaveTextContent("Fleet Console"));
    expect(pinnedAppearance()).toBe("dark"); // the answer ships dark only
    act(() => chooseTheme("codeably"));
    expect(pinnedAppearance()).toBeNull();
    expect(screen.getByTestId("probe")).toHaveTextContent("none");
    expect(screen.getByTestId("installed")).toHaveTextContent("Fleet Console");
    expect(document.title).toBe("codeably.ai");
    expect(document.head.querySelector<HTMLLinkElement>('link[rel~="icon"]')!.getAttribute("href")).toBe("/icon.svg");
    expect(document.getElementById("installation-theme")).toBeNull();
    act(() => chooseTheme("installation"));
    expect(screen.getByTestId("probe")).toHaveTextContent("Fleet Console");
    expect(document.getElementById("installation-theme")).not.toBeNull();
    expect(pinnedAppearance()).toBe("dark");
  });
});
