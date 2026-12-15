import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { ConfigOverview, resetOverviewFacts } from "../ConfigOverview";
import { OVERVIEW_COLLAPSE_KEY } from "../useOverviewCollapse";
import { catalog, poc, pocs, project, view } from "./overviewFixtures";
import type { ConfigCatalog } from "../../useConfigCatalog";
import type { ConfigOverviewView } from "@/lib/configOverviewApi";

// 2026-12-06-6e96b: the settings overview page — a card per object, hover lights one hop and dims the rest, cards and
// groups fold, and a section the server returned null leaves no trace. 2026-12-06-322b: it opens on the glance and the
// focus view; ?view=map shows the map (folded, scaled to the width), ?focus= names the object in the middle.
// 2026-12-06-de1f: no trail, a list of fixed width, a canvas that fits the panel.

const fetchSetting = vi.hoisted(() => vi.fn());
const fetchConfigOverview = vi.hoisted(() => vi.fn());
vi.mock("@/lib/configApi", async (original) => ({ ...(await original<typeof import("@/lib/configApi")>()), fetchSetting }));
vi.mock("@/lib/configOverviewApi", () => ({ fetchConfigOverview }));
const source = vi.hoisted(() => ({ catalog: null as ConfigCatalog | null, loading: false }));
vi.mock("../../ConfigCatalogProvider", () => ({
  useConfigCatalogContext: () => ({ catalog: source.catalog ?? catalog(), loading: source.loading, error: null }),
}));

// The address: replace() writes the query and re-renders whoever reads it, as the router does.
const nav = vi.hoisted(() => ({ search: "", listeners: new Set<() => void>(), replace: vi.fn(), push: vi.fn() }));
vi.mock("next/navigation", async () => {
  const React = await import("react");
  const subscribe = (listener: () => void) => {
    nav.listeners.add(listener);
    return () => void nav.listeners.delete(listener);
  };
  return {
    useSearchParams: () => new URLSearchParams(React.useSyncExternalStore(subscribe, () => nav.search)),
    useRouter: () => ({ replace: nav.replace, push: nav.push }),
    usePathname: () => "/config",
  };
});

const showMap = async (v: ConfigOverviewView = view()) => {
  nav.search = "view=map";
  fetchConfigOverview.mockResolvedValue(v);
  render(<ConfigOverview />);
  return screen.findByTestId("co-card-project:alpha");
};

const showFocus = async (v: ConfigOverviewView = view(), search = "") => {
  nav.search = search;
  fetchConfigOverview.mockResolvedValue(v);
  render(<ConfigOverview />);
  return screen.findByTestId("co-focus");
};

const centre = () => screen.getByTestId("co-focus").querySelector("[data-testid^='co-centre-']")?.getAttribute("data-testid");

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
  resetOverviewFacts();
  fetchSetting.mockReset();
  fetchSetting.mockResolvedValue(pocs());
  fetchConfigOverview.mockReset();
  nav.search = "";
  source.catalog = null;
  source.loading = false;
  const go = (url: string) => {
    nav.search = url.includes("?") ? url.slice(url.indexOf("?") + 1) : "";
    for (const listener of nav.listeners) listener();
  };
  nav.replace.mockReset();
  nav.replace.mockImplementation(go);
  nav.push.mockReset();
  nav.push.mockImplementation(go);
});

afterEach(() => {
  nav.listeners.clear();
});

describe("ConfigOverview — map", () => {
  it("ConfigOverview_ACardPerObject_AndThePocsHangingFromTheirTarget", async () => {
    await showMap();
    for (const id of ["project:alpha", "project:beta", "agent:alpha-agent", "tracker:alpha-tracker", "connection:gh", "repo:web-app",
      "poc-settings:pocs", "poc-target:dev-cluster"]) {
      expect(screen.getByTestId(`co-card-${id}`)).toBeInTheDocument();
    }
    expect(screen.getByTestId("co-node-poc:1")).toBeInTheDocument();
    expect(screen.getByTestId("co-card-open-agent:alpha-agent")).toHaveAttribute("href", "/config/agents");
    expect(screen.getByTestId("co-wire-project:alpha#0")).toHaveAttribute("data-solid", "true");
    expect(screen.getByTestId("co-wire-project:alpha#1")).toHaveAttribute("data-solid", "false");
    expect(screen.queryByTestId("co-focus")).toBeNull();
    expect(fetchConfigOverview).toHaveBeenCalledTimes(1);
  });

  it("ConfigOverview_HoveringACard_DimsWhatItIsNotRelatedTo", async () => {
    await showMap();
    fireEvent.mouseEnter(screen.getByTestId("co-card-agent:alpha-agent"));
    expect(screen.getByTestId("co-card-project:alpha")).toHaveAttribute("data-dim", "false");
    expect(screen.getByTestId("co-card-repo:web-app")).toHaveAttribute("data-dim", "true");
    expect(screen.getByTestId("co-node-poc:1")).toHaveAttribute("data-dim", "true");
    fireEvent.mouseLeave(screen.getByTestId("co-card-agent:alpha-agent"));
    expect(screen.getByTestId("co-card-repo:web-app")).toHaveAttribute("data-dim", "false");
  });

  it("ConfigOverview_AClick_PinsTheCard", async () => {
    await showMap();
    fireEvent.click(screen.getByTestId("co-card-name-repo:web-app"));
    expect(screen.getByTestId("co-card-name-repo:web-app")).toHaveAttribute("aria-pressed", "true");
    expect(screen.getByTestId("co-card-agent:alpha-agent")).toHaveAttribute("data-dim", "true");
  });

  it("ConfigOverview_CardsAreFoldedByDefault_ACardOpens_CollapseAllAndExpandAll", async () => {
    await showMap();
    const alpha = screen.getByTestId("co-card-project:alpha");
    expect(screen.getAllByTestId(/^co-card-[a-z-]+:[^/]+$/).filter((e) => e.getAttribute("data-collapsed") === "false")).toEqual([]);
    fireEvent.click(screen.getByTestId("co-card-fold-project:alpha"));
    expect(alpha).toHaveAttribute("data-collapsed", "false");
    expect(within(alpha).getByText("Review")).toBeInTheDocument();
    expect(JSON.parse(window.localStorage.getItem(OVERVIEW_COLLAPSE_KEY)!).opened).toEqual(["project:alpha"]);

    fireEvent.click(screen.getByTestId("co-expand-all"));
    expect(screen.getByTestId("co-card-repo:web-app")).toHaveAttribute("data-collapsed", "false");

    fireEvent.click(screen.getByTestId("co-collapse-all"));
    expect(screen.getByTestId("co-card-project:alpha")).toHaveAttribute("data-collapsed", "true");
  });

  it("ConfigOverview_RemembersWhatWasOpenedAndFolded", async () => {
    window.localStorage.setItem(OVERVIEW_COLLAPSE_KEY, JSON.stringify({ opened: ["project:beta"], groups: ["trackers"] }));
    await showMap();
    expect(screen.getByTestId("co-card-project:beta")).toHaveAttribute("data-collapsed", "false");
    expect(screen.getByTestId("co-card-project:alpha")).toHaveAttribute("data-collapsed", "true");
    expect(screen.queryByTestId("co-card-tracker:alpha-tracker")).toBeNull();
  });

  it("ConfigOverview_AGroupFolds_ToItsHeader", async () => {
    await showMap();
    fireEvent.click(screen.getByTestId("co-group-fold-agents"));
    expect(screen.queryByTestId("co-card-agent:alpha-agent")).toBeNull();
    expect(screen.getByTestId("co-group-fold-agents")).toHaveAttribute("aria-expanded", "false");
    expect(screen.getByTestId("co-wire-project:alpha#0")).toBeInTheDocument();
  });

  it("ConfigOverview_NullSections_AreNotShownAtAll", async () => {
    await showMap(view({ activity: null, runsInUse: null, webhooks: null, pocs: null, secrets: null }));
    fireEvent.click(screen.getByTestId("co-expand-all"));
    const alpha = screen.getByTestId("co-card-project:alpha");
    expect(within(alpha).queryByText("need you")).toBeNull();
    expect(screen.queryByText("set")).toBeNull();
    expect(screen.queryByTestId("co-node-poc:1")).toBeNull();
    expect(within(screen.getByTestId("co-card-tracker:alpha-tracker")).queryByText("Tickets")).toBeNull();
  });

  it("ConfigOverview_WithActivity_ShowsTheProjectStats_AndTheAttentionStrip", async () => {
    await showMap(view({ discovery: [{ connection: "gh", reposFound: null, discoveredAt: null, lastAttemptAt: null, lastError: "401" }] }));
    fireEvent.click(screen.getByTestId("co-card-fold-project:alpha"));
    expect(within(screen.getByTestId("co-card-project:alpha")).getByText("need you")).toBeInTheDocument();
    fireEvent.click(screen.getByTestId("co-alert-discovery:gh"));
    expect(screen.getByTestId("co-card-name-connection:gh")).toHaveAttribute("aria-pressed", "true");
  });

  it("ConfigOverview_TheMap_ScalesDownToTheWidth", async () => {
    const width = vi.spyOn(HTMLElement.prototype, "clientWidth", "get").mockReturnValue(590);
    try {
      await showMap();
      const fit = screen.getByTestId("co-map").querySelector(".co-map-fit")!;
      // The scale is measured after the map lays out, so it is read once it has settled, not on the first frame.
      await waitFor(() => expect(fit).toHaveAttribute("data-scale", "0.500"));
      expect((fit.firstElementChild as HTMLElement).style.width).toBe("590px");
      expect((fit.querySelector(".co-canvas") as HTMLElement).style.transform).toBe("scale(0.5)");
    } finally {
      width.mockRestore();
    }
  });
});

describe("ConfigOverview — focus", () => {
  it("ConfigOverview_OpensOnTheGlanceAndTheFocusView_OnTheFirstProject", async () => {
    await showFocus();
    expect(screen.queryByTestId("co-map")).toBeNull();
    expect(screen.getByTestId("co-view-focus")).toHaveAttribute("aria-pressed", "true");
    expect(within(screen.getByTestId("co-tile-project")).getByText("2")).toBeInTheDocument();
    expect(centre()).toBe("co-centre-project:alpha");
    expect(screen.getByTestId("co-list-row-project:alpha")).toHaveAttribute("aria-current", "true");
    expect(screen.getByTestId("co-nb-agent:alpha-agent")).toBeInTheDocument();
    expect(screen.getByTestId("co-centre-edit")).toHaveAttribute("href", "/config/projects");
  });

  it("ConfigOverview_ViewMap_ShowsTheMap_AndFocusGoesBack", async () => {
    await showMap();
    expect(screen.getByTestId("co-view-map")).toHaveAttribute("aria-pressed", "true");
    fireEvent.click(screen.getByTestId("co-view-focus"));
    expect(nav.replace).toHaveBeenLastCalledWith("/config", { scroll: false });
    expect(await screen.findByTestId("co-focus")).toBeInTheDocument();
  });

  it("ConfigOverview_FocusParam_PutsThatObjectInTheMiddle", async () => {
    await showFocus(view(), "focus=agent:alpha-agent");
    expect(centre()).toBe("co-centre-agent:alpha-agent");
    expect(screen.getByTestId("co-nb-project:alpha")).toBeInTheDocument();
    expect(screen.getByTestId("co-nb-secret:agent-key")).toBeInTheDocument();
    expect(screen.getByTestId("co-impact")).toHaveTextContent("A change to alpha-agent reaches 2 projects, 1 PoC setup object.");
  });

  it("ConfigOverview_ATile_FiltersTheListToItsKind_AgainShowsEveryKind", async () => {
    await showFocus();
    fireEvent.click(screen.getByTestId("co-tile-agent"));
    expect(screen.getByTestId("co-tile-agent")).toHaveAttribute("aria-pressed", "true");
    expect(screen.getAllByTestId(/^co-list-group-/).map((g) => g.getAttribute("data-testid"))).toEqual(["co-list-group-agent"]);
    fireEvent.click(screen.getByTestId("co-tile-agent"));
    expect(screen.getAllByTestId(/^co-list-group-/).length).toBeGreaterThan(1);
  });

  it("ConfigOverview_AnAlert_PutsItsObjectInTheMiddle", async () => {
    await showFocus(view({
      discovery: [{ connection: "gh", reposFound: null, discoveredAt: null, lastAttemptAt: null, lastError: "401" }],
      pocs: [poc({ id: 1, name: "shop-demo", daysLeft: 1 })],
    }));
    expect(centre()).toBe("co-centre-connection:gh");
    expect(screen.getByTestId("co-alert-poc-expires:1")).not.toHaveAttribute("aria-pressed");
    fireEvent.click(screen.getByTestId("co-alert-poc-expires:1"));
    expect(nav.push).toHaveBeenLastCalledWith("/config?focus=poc%3A1", { scroll: false });
    expect(centre()).toBe("co-centre-poc:1");
    expect(screen.getByTestId("co-nb-poc-target:dev-cluster")).toBeInTheDocument();
  });

  it("ConfigOverview_ANeighbourClick_Focuses_AndBackWalksTheFocusHistory_WithNoTrail", async () => {
    await showFocus();
    expect(screen.queryByTestId("co-trail")).toBeNull();
    fireEvent.click(screen.getByTestId("co-nb-agent:alpha-agent"));
    expect(centre()).toBe("co-centre-agent:alpha-agent");
    expect(nav.push).toHaveBeenLastCalledWith("/config?focus=agent%3Aalpha-agent", { scroll: false });
    fireEvent.click(screen.getByTestId("co-nb-secret:agent-key"));
    expect(centre()).toBe("co-centre-secret:agent-key");
    expect(nav.push).toHaveBeenCalledTimes(2);
    expect(screen.queryByTestId("co-trail")).toBeNull();
  });

  it("ConfigOverview_TheListHasItsFixedWidth_AndTheCentreCardFitsANarrowPanel", async () => {
    const width = vi.spyOn(HTMLElement.prototype, "clientWidth", "get").mockReturnValue(520);
    try {
      await showFocus(view(), "focus=agent:alpha-agent");
      expect(screen.getByTestId("co-list").style.getPropertyValue("--co-list-w")).toBe("280px");
      // The panel measures its width in an effect after the first paint: wait for the measured layout, not the first one.
      await waitFor(() => expect(screen.getByTestId("co-focus-canvas")).toHaveClass("stacked"));
      const canvas = screen.getByTestId("co-focus-canvas");
      const card = screen.getByTestId("co-centre-agent:alpha-agent");
      expect(parseFloat(canvas.style.width)).toBeLessThanOrEqual(520);
      expect(parseFloat(card.style.left) + parseFloat(card.style.width)).toBeLessThanOrEqual(parseFloat(canvas.style.width));
    } finally {
      width.mockRestore();
    }
  });

  it("ConfigOverview_TheSubtitle_FollowsTheView", async () => {
    await showFocus();
    expect(screen.getByText(/Pick an object from the list/)).toBeInTheDocument();
    fireEvent.click(screen.getByTestId("co-view-map"));
    expect(await screen.findByText(/Projects on the left and PoCs on the right/)).toBeInTheDocument();
  });

  it("ConfigOverview_TheList_FindsByName_AndShowsWhatNeedsALook", async () => {
    await showFocus(view({ discovery: [{ connection: "gh", reposFound: null, discoveredAt: null, lastAttemptAt: null, lastError: "401" }] }));
    fireEvent.change(screen.getByTestId("co-find"), { target: { value: "bet" } });
    expect(screen.getAllByTestId(/^co-list-row-/).map((r) => r.getAttribute("data-testid"))).toEqual(["co-list-row-project:beta"]);
    fireEvent.change(screen.getByTestId("co-find"), { target: { value: "" } });
    expect(screen.getByTestId("co-show-problems")).toHaveTextContent("Needs a look · 3");
    fireEvent.click(screen.getByTestId("co-show-problems"));
    expect(screen.getByTestId("co-show-problems")).toHaveAttribute("aria-pressed", "true");
    expect(screen.getAllByTestId(/^co-list-row-/).map((r) => r.getAttribute("data-testid")))
      .toEqual(["co-list-row-project:alpha", "co-list-row-project:beta", "co-list-row-connection:gh"]);
  });

  it("ConfigOverview_ANeighbourClick_MovesTheKeyboardFocusToTheCentreCard", async () => {
    await showFocus();
    fireEvent.click(screen.getByTestId("co-nb-agent:alpha-agent"));
    expect(document.activeElement).toBe(screen.getByTestId("co-centre-agent:alpha-agent"));
    fireEvent.click(screen.getByTestId("co-nb-project:alpha"));
    expect(document.activeElement).toBe(screen.getByTestId("co-centre-project:alpha"));
  });

  it("ConfigOverview_AnOpenedStack_KeepsItsCard_WhichFoldsItAgain", async () => {
    source.catalog = catalog({ projects: ["a", "b", "c", "d"].map((id) => project({ id, repos: ["gh/api"] })) });
    await showFocus(view(), "focus=agent:alpha-agent");
    fireEvent.click(screen.getByTestId("co-nb-stack-in:project"));
    expect(screen.getByTestId("co-nb-project:a")).toBeInTheDocument();
    expect(screen.getByTestId("co-nb-stack-in:project")).toHaveAttribute("aria-expanded", "true");
    fireEvent.click(screen.getByTestId("co-nb-stack-in:project"));
    expect(screen.queryByTestId("co-nb-project:a")).toBeNull();
    expect(screen.getByTestId("co-nb-stack-in:project")).toBeInTheDocument();
  });

  it("ConfigOverview_AFocusNamingNothing_IsReplacedByTheDefault", async () => {
    await showFocus(view(), "focus=project:gone");
    expect(centre()).toBe("co-centre-project:alpha");
    expect(nav.replace).toHaveBeenLastCalledWith("/config?focus=project%3Aalpha", { scroll: false });
    expect(nav.push).not.toHaveBeenCalled();
  });

  it("ConfigOverview_ACatalogReload_KeepsTheLastDataOnScreen", async () => {
    fetchConfigOverview.mockResolvedValue(view());
    const { rerender } = render(<ConfigOverview />);
    await screen.findByTestId("co-focus");
    source.loading = true;
    rerender(<ConfigOverview />);
    expect(screen.queryByText("Loading…")).toBeNull();
    expect(screen.getByTestId("co-focus")).toBeInTheDocument();
    expect(screen.getByTestId("co-list")).toBeInTheDocument();
  });

  it("ConfigOverview_EverySecretAlert_FocusesItsSecret", async () => {
    source.catalog = catalog({ secrets: [...catalog().secrets, { id: "orphan-key" }] });
    await showFocus(view({ secrets: [{ name: "agent-key", set: false, setAt: null }] }));
    for (const id of ["secret-unused:orphan-key", "secret-unset:agent-key"]) expect(screen.getByTestId(`co-alert-${id}`)).toBeEnabled();
    fireEvent.click(screen.getByTestId("co-alert-secret-unused:orphan-key"));
    expect(centre()).toBe("co-centre-secret:orphan-key");
  });

  it("ConfigOverview_AListRowClick_Focuses", async () => {
    await showFocus();
    fireEvent.click(screen.getByTestId("co-list-row-tracker:alpha-tracker"));
    expect(centre()).toBe("co-centre-tracker:alpha-tracker");
    expect(screen.getByTestId("co-list-row-tracker:alpha-tracker")).toHaveAttribute("aria-current", "true");
  });
});

// 2026-12-14-666ci: a return visit shows the last answer at once and re-reads behind it.
describe("ConfigOverview — return visit", () => {
  it("ConfigOverview_ASecondMount_ShowsTheFirstAnswerAtOnce_AndSwapsInTheReRead", async () => {
    nav.search = "view=map";
    fetchConfigOverview.mockResolvedValue(view());
    const first = render(<ConfigOverview />);
    await screen.findByTestId("co-card-project:alpha");
    first.unmount();

    let answer: (v: ConfigOverviewView) => void = () => {};
    fetchConfigOverview.mockReturnValue(new Promise<ConfigOverviewView>((resolve) => { answer = resolve; }));
    render(<ConfigOverview />);

    expect(screen.queryByText("Loading…")).toBeNull();
    expect(screen.getByTestId("co-card-project:alpha")).toBeInTheDocument();
    expect(screen.queryByTestId("co-alert-discovery:gh")).toBeNull();
    answer(view({ discovery: [{ connection: "gh", reposFound: null, discoveredAt: null, lastAttemptAt: null, lastError: "401" }] }));
    expect(await screen.findByTestId("co-alert-discovery:gh")).toBeInTheDocument();
    expect(fetchConfigOverview).toHaveBeenCalledTimes(2);
  });

  it("ConfigOverview_AFailedReRead_KeepsTheShownAnswer_AndSaysSo", async () => {
    fetchConfigOverview.mockResolvedValue(view());
    const first = render(<ConfigOverview />);
    await screen.findByTestId("co-focus");
    first.unmount();

    fetchConfigOverview.mockRejectedValue(new Error("boom"));
    render(<ConfigOverview />);

    expect(await screen.findByTestId("co-facts-error")).toHaveTextContent("boom");
    expect(screen.getByTestId("co-focus")).toBeInTheDocument();
    expect(screen.getByTestId("co-list-row-project:alpha")).toBeInTheDocument();
  });
});
