import { describe, expect, it } from "vitest";
import { translator } from "@/lib/i18n/translate";
import { overviewModel } from "../overviewModel";
import { COLUMNS, GROUP_ANCHOR, HEAD, overviewLayout, type OverviewLayout } from "../overviewLayout";
import { catalog, pocs, view } from "./overviewFixtures";

// 2026-12-06-6e96b: the overview's map — square wires only, one lane per target in a gutter, and a folded card or group
// is where its wires end.

const t = translator("en");
const model = overviewModel(t, { catalog: catalog(), pocs: pocs(), view: view() });
const wire = (layout: OverviewLayout, from: string, to: string) =>
  layout.wires.find((w) => w.relation.fromCard === from && w.relation.toCard === to)!;

describe("overviewLayout", () => {
  it("OverviewLayout_EveryPath_IsOnlyMoveHorizontalVerticalAndQuadratic", () => {
    const layout = overviewLayout(model);
    const paths = [...layout.wires.map((w) => w.d), ...layout.spines.map((s) => s.d)];
    expect(paths.length).toBeGreaterThan(8);
    for (const d of paths) expect(d.replace(/[\d.,\s-]/g, ""), d).toMatch(/^M[HVQ]*$/);
  });

  it("OverviewLayout_ProjectsLeft_SharedMiddle_PocsRight_WiresInTheirGutter", () => {
    const layout = overviewLayout(model);
    const card = (id: string) => layout.cards.find((c) => c.card.id === id)!;
    expect(card("project:alpha").x).toBe(COLUMNS.left.x);
    expect(card("agent:alpha-agent").x).toBe(COLUMNS.middle.x);
    expect(card("poc-target:dev-cluster").x).toBe(COLUMNS.right.x);
    const toAgent = wire(layout, "project:alpha", "agent:alpha-agent");
    expect(toAgent.lane).toBeGreaterThan(COLUMNS.left.x + COLUMNS.left.w);
    expect(toAgent.lane).toBeLessThan(COLUMNS.middle.x);
    const pocToAgent = wire(layout, "poc-settings:pocs", "agent:alpha-agent");
    expect(pocToAgent.leftward).toBe(true);
    expect(pocToAgent.lane).toBeGreaterThan(COLUMNS.middle.x + COLUMNS.middle.w);
    expect(pocToAgent.lane).toBeLessThan(COLUMNS.right.x);
  });

  it("OverviewLayout_TwoWiresToOneTarget_ShareALane", () => {
    const layout = overviewLayout(model);
    expect(wire(layout, "project:alpha", "agent:alpha-agent").lane).toBe(wire(layout, "project:beta", "agent:alpha-agent").lane);
    expect(wire(layout, "project:alpha", "agent:alpha-agent").lane).not.toBe(wire(layout, "project:alpha", "tracker:alpha-tracker").lane);
  });

  it("OverviewLayout_ACollapsedCard_AnchorsItsWiresAtItsHead", () => {
    const layout = overviewLayout(model, { cards: new Set(["project:alpha", "connection:gh"]), groups: new Set() });
    const alpha = layout.cards.find((c) => c.card.id === "project:alpha")!;
    const gh = layout.cards.find((c) => c.card.id === "connection:gh")!;
    expect(alpha.h).toBe(HEAD);
    const toGh = wire(layout, "project:alpha", "connection:gh");
    expect(toGh.y1).toBe(alpha.y + HEAD / 2);
    expect(toGh.y2).toBe(gh.y + HEAD / 2);
  });

  it("OverviewLayout_ACollapsedGroup_AnchorsItsWiresAtItsHeader_AndHidesItsCards", () => {
    const layout = overviewLayout(model, { cards: new Set(), groups: new Set(["agents"]) });
    const group = layout.groups.find((g) => g.group.id === "agents")!;
    const agent = layout.cards.find((c) => c.card.id === "agent:alpha-agent")!;
    expect(group.collapsed).toBe(true);
    expect(agent.hidden).toBe(true);
    expect(wire(layout, "project:alpha", "agent:alpha-agent").y2).toBe(group.y + GROUP_ANCHOR);
    const trackers = layout.groups.find((g) => g.group.id === "trackers")!;
    expect(trackers.y, "the next group moves up under the header").toBeLessThan(overviewLayout(model).groups.find((g) => g.group.id === "trackers")!.y);
  });

  it("OverviewLayout_PocInstances_HangBelowTheirTarget", () => {
    const layout = overviewLayout(model);
    const target = layout.cards.find((c) => c.card.id === "poc-target:dev-cluster")!;
    const [first, second] = layout.instances;
    expect(first.y).toBeGreaterThan(target.y + target.h);
    expect(second.y).toBeGreaterThan(first.y + first.h);
    expect(first.x).toBeGreaterThan(target.x);
    expect(layout.spines.map((s) => s.instanceId)).toEqual(["poc:1", "poc:2"]);
  });

  it("OverviewLayout_ManyTargets_EachKeepsItsOwnLane_InsideTheGutter", () => {
    const base = catalog();
    const agents = Array.from({ length: 14 }, (_, i) => ({ ...base.agents[0], id: `agent-${i}` }));
    const projects = agents.map((a, i) => ({ ...base.projects[0], id: `project-${i}`, agent: a.id }));
    const many = overviewModel(t, { catalog: catalog({ agents, projects }), pocs: pocs(), view: view() });
    const lanes = overviewLayout(many).wires.filter((w) => !w.leftward).map((w) => [w.relation.toCard, w.lane] as const);
    const byTarget = new Map(lanes);
    expect(new Set(byTarget.values()).size).toBe(byTarget.size);
    for (const lane of byTarget.values()) {
      expect(lane).toBeGreaterThan(COLUMNS.left.x + COLUMNS.left.w);
      expect(lane).toBeLessThan(COLUMNS.middle.x);
    }
  });
});
