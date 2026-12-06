import { beforeEach, describe, expect, it, vi } from "vitest";
import { fireEvent, render, screen, within } from "@testing-library/react";
import { ConfigOverview } from "../ConfigOverview";
import { OVERVIEW_COLLAPSE_KEY } from "../useOverviewCollapse";
import { catalog, pocs, view } from "./overviewFixtures";
import type { ConfigOverviewView } from "@/lib/configOverviewApi";

// 2026-12-06-6e96b: the settings overview page — a card per object, hover lights one hop and dims the rest, cards and
// groups fold, and a section the server returned null leaves no trace.

const fetchSetting = vi.hoisted(() => vi.fn());
const fetchConfigOverview = vi.hoisted(() => vi.fn());
vi.mock("@/lib/configApi", async (original) => ({ ...(await original<typeof import("@/lib/configApi")>()), fetchSetting }));
vi.mock("@/lib/configOverviewApi", () => ({ fetchConfigOverview }));
vi.mock("../../ConfigCatalogProvider", () => ({
  useConfigCatalogContext: () => ({ catalog: catalog(), loading: false, error: null }),
}));

const show = async (v: ConfigOverviewView = view()) => {
  fetchConfigOverview.mockResolvedValue(v);
  render(<ConfigOverview />);
  return screen.findByTestId("co-card-project:alpha");
};

// This jsdom build ships no localStorage; a Map stands in for it, fresh per test.
function stubStorage(): void {
  const backing = new Map<string, string>();
  Object.defineProperty(window, "localStorage", {
    configurable: true,
    value: {
      getItem: (k: string) => backing.get(k) ?? null,
      setItem: (k: string, v: string) => void backing.set(k, v),
      removeItem: (k: string) => void backing.delete(k),
      clear: () => backing.clear(),
    },
  });
}

beforeEach(() => {
  stubStorage();
  fetchSetting.mockReset();
  fetchSetting.mockResolvedValue(pocs());
  fetchConfigOverview.mockReset();
});

describe("ConfigOverview", () => {
  it("ConfigOverview_ACardPerObject_AndThePocsHangingFromTheirTarget", async () => {
    await show();
    for (const id of ["project:alpha", "project:beta", "agent:alpha-agent", "tracker:alpha-tracker", "connection:gh", "repo:web-app",
      "poc-settings:pocs", "poc-target:dev-cluster"]) {
      expect(screen.getByTestId(`co-card-${id}`)).toBeInTheDocument();
    }
    expect(screen.getByTestId("co-node-poc:1")).toBeInTheDocument();
    expect(screen.getByTestId("co-card-open-agent:alpha-agent")).toHaveAttribute("href", "/config/agents");
    expect(screen.getByTestId("co-wire-project:alpha#0")).toHaveAttribute("data-solid", "true");
    expect(screen.getByTestId("co-wire-project:alpha#1")).toHaveAttribute("data-solid", "false");
    expect(fetchConfigOverview).toHaveBeenCalledTimes(1);
  });

  it("ConfigOverview_HoveringACard_DimsWhatItIsNotRelatedTo", async () => {
    await show();
    fireEvent.mouseEnter(screen.getByTestId("co-card-agent:alpha-agent"));
    expect(screen.getByTestId("co-card-project:alpha")).toHaveAttribute("data-dim", "false");
    expect(screen.getByTestId("co-card-repo:web-app")).toHaveAttribute("data-dim", "true");
    expect(screen.getByTestId("co-node-poc:1")).toHaveAttribute("data-dim", "true");
    fireEvent.mouseLeave(screen.getByTestId("co-card-agent:alpha-agent"));
    expect(screen.getByTestId("co-card-repo:web-app")).toHaveAttribute("data-dim", "false");
  });

  it("ConfigOverview_AClick_PinsTheCard", async () => {
    await show();
    fireEvent.click(screen.getByTestId("co-card-name-repo:web-app"));
    expect(screen.getByTestId("co-card-name-repo:web-app")).toHaveAttribute("aria-pressed", "true");
    expect(screen.getByTestId("co-card-agent:alpha-agent")).toHaveAttribute("data-dim", "true");
  });

  it("ConfigOverview_ACardFolds_AndCollapseAllFoldsEveryCard_ExpandAllOpensThem", async () => {
    await show();
    const alpha = screen.getByTestId("co-card-project:alpha");
    fireEvent.click(screen.getByTestId("co-card-fold-project:alpha"));
    expect(alpha).toHaveAttribute("data-collapsed", "true");
    expect(within(alpha).queryByText("Review")).toBeNull();
    expect(JSON.parse(window.localStorage.getItem(OVERVIEW_COLLAPSE_KEY)!).cards).toEqual(["project:alpha"]);

    fireEvent.click(screen.getByTestId("co-collapse-all"));
    expect(screen.getAllByTestId(/^co-card-[a-z-]+:/).filter((e) => e.getAttribute("data-collapsed") === "false")).toEqual([]);

    fireEvent.click(screen.getByTestId("co-expand-all"));
    expect(screen.getByTestId("co-card-project:alpha")).toHaveAttribute("data-collapsed", "false");
  });

  it("ConfigOverview_RemembersWhatWasFolded", async () => {
    window.localStorage.setItem(OVERVIEW_COLLAPSE_KEY, JSON.stringify({ cards: ["project:beta"], groups: ["trackers"] }));
    await show();
    expect(screen.getByTestId("co-card-project:beta")).toHaveAttribute("data-collapsed", "true");
    expect(screen.queryByTestId("co-card-tracker:alpha-tracker")).toBeNull();
  });

  it("ConfigOverview_AGroupFolds_ToItsHeader", async () => {
    await show();
    fireEvent.click(screen.getByTestId("co-group-fold-agents"));
    expect(screen.queryByTestId("co-card-agent:alpha-agent")).toBeNull();
    expect(screen.getByTestId("co-group-fold-agents")).toHaveAttribute("aria-expanded", "false");
    expect(screen.getByTestId("co-wire-project:alpha#0")).toBeInTheDocument();
  });

  it("ConfigOverview_NullSections_AreNotShownAtAll", async () => {
    await show(view({ activity: null, runsInUse: null, webhooks: null, pocs: null, secrets: null }));
    const alpha = screen.getByTestId("co-card-project:alpha");
    expect(within(alpha).queryByText("need you")).toBeNull();
    expect(screen.queryByText("set")).toBeNull();
    expect(screen.queryByTestId("co-node-poc:1")).toBeNull();
    expect(within(screen.getByTestId("co-card-tracker:alpha-tracker")).queryByText("Tickets")).toBeNull();
  });

  it("ConfigOverview_WithActivity_ShowsTheProjectStats_AndTheAttentionStrip", async () => {
    await show(view({ discovery: [{ connection: "gh", reposFound: null, discoveredAt: null, lastAttemptAt: null, lastError: "401" }] }));
    expect(within(screen.getByTestId("co-card-project:alpha")).getByText("need you")).toBeInTheDocument();
    fireEvent.click(screen.getByTestId("co-alert-discovery:gh"));
    expect(screen.getByTestId("co-card-name-connection:gh")).toHaveAttribute("aria-pressed", "true");
  });
});
