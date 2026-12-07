import { describe, expect, it } from "vitest";
import { translator } from "@/lib/i18n/translate";
import type { ConfigOverviewView } from "@/lib/configOverviewApi";
import { overviewModel, secretIdOf } from "../overviewModel";
import { overviewAttention } from "../overviewAttention";
import {
  defaultFocus, focusGraph, focusImpact, focusLayout, focusNeighbours, glanceTiles, objectList, projectSignature, stackColumn,
  COLUMNS_MIN_W, type FocusGraph,
} from "../overviewFocusView";
import { settledWidth } from "../useElementWidth";
import { catalog, poc, pocs, project, view } from "./overviewFixtures";
import type { ConfigCatalog } from "../../useConfigCatalog";

// 2026-12-06-322b: the focus view's model — one hop each way, more than three of a kind stacked, everything upstream
// counted by kind, alike projects stacked in the list, secrets as objects from the cards' Key rows.

const t = translator("en");

function graphOf(over: { catalog?: ConfigCatalog; view?: ConfigOverviewView | null } = {}): FocusGraph {
  const c = over.catalog ?? catalog();
  const v = over.view === undefined ? view() : over.view;
  const input = { catalog: c, pocs: pocs(), view: v };
  return focusGraph(t, overviewModel(t, input), input);
}

const ids = (list: { object: { id: string } }[]) => list.map((n) => n.object.id);

/** Five more projects wired like beta: one agent, one tracker, one connection. */
const crowded = () => catalog({
  projects: [
    ...catalog().projects,
    ...["one", "two", "three", "four", "five"].map((id) => project({ id, repos: ["gh/api"] })),
  ],
});

describe("overviewFocusView", () => {
  it("FocusNeighbours_OneHopEachWay_EachNeighbourOnce", () => {
    const graph = graphOf();
    const agent = focusNeighbours(graph, "agent:alpha-agent");
    expect(ids(agent.usedBy)).toEqual(["project:alpha", "project:beta", "poc-settings:pocs"]);
    expect(ids(agent.uses)).toEqual(["secret:agent-key"]);

    const alpha = focusNeighbours(graph, "project:alpha");
    expect(ids(alpha.usedBy)).toEqual([]);
    expect(alpha.uses.map((n) => [n.object.id, n.fields, n.fromRow])).toEqual([
      ["agent:alpha-agent", ["Agent"], 0],
      ["tracker:alpha-tracker", ["Tracker"], 1],
      ["connection:gh", ["Repo"], 2],
      ["repo:web-app", ["Repo"], 3],
    ]);
  });

  it("FocusNeighbours_APocInstance_UsesItsTarget", () => {
    const graph = graphOf();
    expect(focusNeighbours(graph, "poc:1").uses.map((n) => [n.object.id, n.fields])).toEqual([["poc-target:dev-cluster", ["Target"]]]);
    expect(ids(focusNeighbours(graph, "poc-target:dev-cluster").usedBy)).toEqual(["poc:1", "poc:2"]);
  });

  it("StackColumn_MoreThanThreeOfAKind_StackUnlessOpened", () => {
    const graph = graphOf({ catalog: crowded() });
    const { usedBy } = focusNeighbours(graph, "agent:alpha-agent");
    const stacked = stackColumn(usedBy, "in", new Set());
    expect(stacked.map((e) => (e.type === "stack" ? `stack:${e.kind}:${e.members.length}` : e.neighbour.object.id)))
      .toEqual(["stack:project:7", "poc-settings:pocs"]);
    // Opened, the stack keeps its card (which folds it again) above its members, and only the members are wired.
    const opened = stackColumn(usedBy, "in", new Set(["in:project"]));
    expect(opened[0]).toMatchObject({ type: "stack", kind: "project", open: true });
    expect(opened.slice(1).filter((e) => e.type === "one")).toHaveLength(8);
    // Three of a kind stay single.
    expect(stackColumn(focusNeighbours(graphOf(), "connection:gh").usedBy, "in", new Set()).every((e) => e.type === "one")).toBe(true);
  });

  it("FocusImpact_EverythingUpstream_CountedByKind", () => {
    const graph = graphOf();
    expect(focusImpact(graph, "connection:gh")).toEqual([{ kind: "project", count: 2 }, { kind: "poc-setup", count: 1 }, { kind: "poc", count: 2 }]);
    expect(focusImpact(graph, "secret:conn-key")).toEqual([
      { kind: "project", count: 2 }, { kind: "connection", count: 1 }, { kind: "poc-setup", count: 1 }, { kind: "poc", count: 2 },
    ]);
    expect(focusImpact(graph, "project:alpha")).toEqual([]);
  });

  it("ProjectSignature_AgentTrackerConnectionsAndRepos_AsSeparateParts", () => {
    const graph = graphOf();
    expect(projectSignature(graph, "project:alpha").names).toEqual(["alpha-agent", "alpha-tracker", "gh", "web-app"]);
    expect(JSON.parse(projectSignature(graph, "project:alpha").key)).toEqual([["alpha-agent"], ["alpha-tracker"], ["gh"], ["web-app"]]);
    expect(projectSignature(graph, "project:beta").key).not.toBe(projectSignature(graph, "project:alpha").key);
    // A connection and a repository of one name are two different wirings.
    const named = graphOf({ catalog: catalog({
      connections: [...catalog().connections, { id: "web-app", type: "github", authSecret: "conn-key" }],
      projects: [project({ id: "x", repos: ["web-app/api"] }), project({ id: "y", repos: ["web-app"] })],
    }) });
    expect(projectSignature(named, "project:x").key).not.toBe(projectSignature(named, "project:y").key);
  });

  it("ObjectList_AnAlikeStack_ShowsTheWorstToneOfItsMembers", () => {
    const graph = graphOf({
      catalog: crowded(),
      view: view({ discovery: [{ connection: "gh", reposFound: null, discoveredAt: null, lastAttemptAt: null, lastError: "401" }] }),
    });
    const alike = objectList(graph, { query: "", needsALook: false, kind: null }, new Set())[0].rows.find((r) => r.type === "alike");
    expect(alike).toMatchObject({ tone: "warn", problems: 6 });
    const calm = objectList(graphOf({ catalog: crowded() }), { query: "", needsALook: false, kind: null }, new Set())[0].rows.find((r) => r.type === "alike");
    expect(calm).toMatchObject({ tone: "ok", problems: 0 });
  });

  it("ObjectList_ThreeOrMoreAlikeProjects_StackIntoOneRowThatOpens", () => {
    const graph = graphOf({ catalog: crowded() });
    const projects = (open = new Set<string>()) => objectList(graph, { query: "", needsALook: false, kind: null }, open)[0];
    const closed = projects();
    expect(closed.count).toBe(7);
    expect(closed.rows.map((r) => (r.type === "alike" ? `alike:${r.members.length}` : r.object.id))).toEqual(["project:alpha", "alike:6"]);
    const key = closed.rows[1].type === "alike" ? closed.rows[1].key : "";
    const opened = projects(new Set([key]));
    expect(opened.rows.filter((r) => r.type === "object" && r.nested)).toHaveLength(6);
  });

  it("ObjectList_FiltersByName_NeedAndKind", () => {
    const graph = graphOf({
      catalog: crowded(),
      view: view({ discovery: [{ connection: "gh", reposFound: null, discoveredAt: null, lastAttemptAt: null, lastError: "401" }] }),
    });
    const list = (query: string, needsALook: boolean, kind: Parameters<typeof objectList>[1]["kind"]) =>
      objectList(graph, { query, needsALook, kind }, new Set()).map((g) => [g.kind, g.rows.map((r) => (r.type === "object" ? r.object.name : "alike"))]);
    expect(list("tw", false, null)).toEqual([["project", ["two"]]]);
    expect(list("", true, null)).toEqual([["project", ["alpha", "beta", "one", "two", "three", "four", "five"]], ["connection", ["gh"]]]);
    expect(list("", false, "agent")).toEqual([["agent", ["alpha-agent"]]]);
  });

  it("FocusGraph_SecretsFromEveryUser_UnusedAndUnsetToned", () => {
    const names = ["agent-key", "tracker-key", "conn-key", "db-key", "orphan-key"];
    const graph = graphOf({
      catalog: catalog({ secrets: [...catalog().secrets, { id: "orphan-key" }] }),
      view: view({ secrets: names.map((name) => ({ name, set: name !== "agent-key", setAt: null })) }),
    });
    const secret = (id: string) => graph.byId.get(id)!;
    expect(graph.objects.filter((o) => o.kind === "secret").map((o) => o.id))
      .toEqual(["secret:agent-key", "secret:tracker-key", "secret:conn-key", "secret:db-key", "secret:orphan-key"]);
    expect(secret("secret:agent-key").tone).toBe("bad");
    expect(secret("secret:tracker-key").tone).toBe("ok");
    expect(secret("secret:orphan-key").tone).toBe("warn");
    // An MCP server has no card: it is named in the Used by row, and the secret is not unused.
    expect(secret("secret:db-key")).toMatchObject({ tone: "ok", rows: [{ value: "set" }, { label: "Used by", value: "db-tools" }] });
    expect(ids(focusNeighbours(graph, "secret:tracker-key").usedBy)).toEqual(["tracker:alpha-tracker"]);
    expect(focusNeighbours(graph, "tracker:alpha-tracker").uses.map((n) => [n.object.id, n.fields])).toEqual([["secret:tracker-key", ["Key"]]]);
  });

  it("FocusGraph_AMachineIdentitySecret_IsUsedByItsProject", () => {
    const graph = graphOf({
      catalog: catalog({ projects: [project({ id: "alpha", repos: [], machine: { github: { auth: "BOT_KEY" } } } as unknown as Parameters<typeof project>[0])] }),
      view: view({ secrets: [{ name: "bot_key", set: true, setAt: null }] }),
    });
    expect(graph.byId.get("secret:bot_key")).toMatchObject({ name: "BOT_KEY", tone: "ok" });
    expect(focusNeighbours(graph, "secret:bot_key").usedBy.map((n) => [n.object.id, n.fields])).toEqual([["project:alpha", ["Machine identity"]]]);
  });

  it("FocusGraph_ASecretTheServerDoesNotList_HasNoValue_AsItsKeyRowSays", () => {
    const v = view({ secrets: [{ name: "tracker-key", set: true, setAt: null }] });
    const input = { catalog: catalog(), pocs: pocs(), view: v };
    const model = overviewModel(t, input);
    const graph = focusGraph(t, model, input);
    const keyRow = model.cards.find((c) => c.id === "agent:alpha-agent")!.rows.find((r) => r.secret === "agent-key")!;
    expect(keyRow.mark).toEqual({ text: "no value", tone: "bad" });
    expect(graph.byId.get("secret:agent-key")).toMatchObject({ tone: "bad", pill: { text: "no value" } });
    expect(objectList(graph, { query: "", needsALook: true, kind: "secret" }, new Set())[0].rows.map((r) => r.type === "object" && r.object.id))
      .toEqual(["secret:agent-key", "secret:conn-key", "secret:db-key"]);
    expect(glanceTiles(graph).find((tile) => tile.kind === "secret")).toMatchObject({ count: 4, failing: 3, tone: "bad" });
  });

  it("FocusGraph_EverySecretAlert_NamesAnObject_WhateverItsCase", () => {
    const c = catalog({ secrets: [...catalog().secrets, { id: "Orphan-Key" }] });
    const v = view({ secrets: [{ name: "AGENT-KEY", set: false, setAt: null }, ...["tracker-key", "conn-key", "db-key", "orphan-key"].map((name) => ({ name, set: true, setAt: null }))] });
    const graph = graphOf({ catalog: c, view: v });
    const alerts = overviewAttention(t, { catalog: c, pocs: pocs(), view: v }).filter((a) => a.id.startsWith("secret-"));
    expect(alerts.map((a) => a.id)).toEqual(["secret-unused:Orphan-Key", "secret-unset:AGENT-KEY"]);
    expect(alerts.every((a) => graph.byId.has(a.focus))).toBe(true);
    expect(graph.byId.get(secretIdOf("Orphan-Key"))!.name).toBe("Orphan-Key");
  });

  it("FocusGraph_NoSecretsSection_NoSecretObjects_NoSecretTile", () => {
    const graph = graphOf({ view: view({ secrets: null }) });
    expect(graph.objects.some((o) => o.kind === "secret")).toBe(false);
    expect(glanceTiles(graph).map((tile) => tile.kind)).toEqual(["project", "agent", "tracker", "connection", "repo", "poc"]);
  });

  it("GlanceTiles_CountAndWorstTone", () => {
    const graph = graphOf({
      view: view({ discovery: [{ connection: "gh", reposFound: null, discoveredAt: null, lastAttemptAt: null, lastError: "401" }] }),
    });
    const tiles = Object.fromEntries(glanceTiles(graph).map((tile) => [tile.kind, tile]));
    expect(tiles.project).toMatchObject({ count: 2, failing: 0, toLook: 2, tone: "warn" });
    expect(tiles.connection).toMatchObject({ count: 1, failing: 1, tone: "bad" });
    expect(tiles.agent).toMatchObject({ count: 1, tone: "ok" });
    expect(tiles.poc.count).toBe(2);
    expect(tiles.secret.count).toBe(4);
    expect(tiles["poc-setup"]).toBeUndefined();
  });

  it("GlanceTiles_PoCs_AreTheInstances_OrTheTargetsWithoutThePocsSection", () => {
    const pocTile = (v: ConfigOverviewView) => glanceTiles(graphOf({ view: v })).find((tile) => tile.kind === "poc");
    expect(pocTile(view({ pocs: [poc({ id: 1, name: "shop-demo", state: "failed" })] }))).toMatchObject({ count: 1, failing: 1, tone: "bad" });
    expect(pocTile(view({ pocs: null }))).toMatchObject({ count: 1, failing: 0 });
    // The PoCs tile shows the PoC setup in the list too.
    expect(objectList(graphOf(), { query: "", needsALook: false, kind: "poc" }, new Set()).map((g) => [g.kind, g.count]))
      .toEqual([["poc-setup", 2], ["poc", 2]]);
  });

  it("DefaultFocus_TheFirstAlertsObject_ElseTheFirstProject", () => {
    const failing = view({ discovery: [{ connection: "gh", reposFound: null, discoveredAt: null, lastAttemptAt: null, lastError: "401" }] });
    const alerts = overviewAttention(t, { catalog: catalog(), pocs: pocs(), view: failing });
    expect(defaultFocus(graphOf({ view: failing }), alerts)).toBe("connection:gh");
    expect(defaultFocus(graphOf(), [])).toBe("project:alpha");
  });

  it("FocusLayout_UsesWireFromTheRowThatNamesThem_UsedByIntoTheHead", () => {
    const graph = graphOf();
    const focused = graph.byId.get("project:alpha")!;
    const { uses } = focusNeighbours(graph, focused.id);
    const layout = focusLayout(focused, [], stackColumn(uses, "out", new Set()), 1000);
    expect(layout.wires.map((w) => w.label?.text)).toEqual(["Agent", "Tracker", "Repo", "Repo"]);
    const startY = (d: string) => Number(d.split(" ")[0].split(",")[1]);
    expect(startY(layout.wires[1].d) - startY(layout.wires[0].d)).toBe(26);
    expect(layout.centre.x).toBe(340);
    expect(layout.stacked).toBe(false);
  });

  it("FocusLayout_ANarrowPanel_NarrowsTheColumns_ThenStacks_NeverCutsTheCentreCard", () => {
    const graph = graphOf({ catalog: crowded() });
    const focused = graph.byId.get("agent:alpha-agent")!;
    const { usedBy, uses } = focusNeighbours(graph, focused.id);
    const at = (width: number) => focusLayout(focused, stackColumn(usedBy, "in", new Set()), stackColumn(uses, "out", new Set()), width);
    for (const width of [1400, 1000, 760, COLUMNS_MIN_W, COLUMNS_MIN_W - 1, 480, 320]) {
      const layout = at(width);
      expect(layout.width).toBeLessThanOrEqual(width);
      expect(layout.centre.x).toBeGreaterThanOrEqual(0);
      expect(layout.centre.x + layout.centre.w).toBeLessThanOrEqual(layout.width);
      for (const p of [...layout.left, ...layout.right]) {
        expect(p.x + p.w).toBeLessThanOrEqual(layout.width);
        if (!layout.stacked) expect(p.x + p.w <= layout.centre.x || p.x >= layout.centre.x + layout.centre.w).toBe(true);
      }
    }
    expect(at(760).stacked).toBe(false);
    expect(at(760).left[0].w).toBeLessThan(250);
    const stacked = at(480);
    expect(stacked.stacked).toBe(true);
    expect(stacked.wires).toEqual([]);
    expect(stacked.left[stacked.left.length - 1].y).toBeLessThan(stacked.centre.y);
    expect(stacked.right[0].y).toBeGreaterThan(stacked.centre.y + stacked.centre.h);
  });

  it("SettledWidth_IgnoresChangesUnderTheSlack", () => {
    expect(settledWidth(0, 900)).toBe(900);
    expect(settledWidth(900, 885)).toBe(900);
    expect(settledWidth(900, 860)).toBe(860);
  });
});
