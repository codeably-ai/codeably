import { describe, expect, it } from "vitest";
import { translator } from "@/lib/i18n/translate";
import { overviewFocus, overviewModel, reminderDay } from "../overviewModel";
import { catalog, pocs, poc, view } from "./overviewFixtures";

// 2026-12-06-6e96b: the overview's cards and relations — by name from the catalog, solid where a stored reference of
// the server matches, a connection-scoped repository pointing at that connection's repository row.

const t = translator("en");
const build = (over: { v?: ReturnType<typeof view> | null } = {}) =>
  overviewModel(t, { catalog: catalog(), pocs: pocs(), view: over.v === undefined ? view() : over.v });

describe("overviewModel", () => {
  it("OverviewModel_OneCardPerObject_InItsGroup", () => {
    const model = build();
    expect(model.cards.map((c) => c.id)).toEqual([
      "project:alpha", "project:beta", "agent:alpha-agent", "tracker:alpha-tracker", "connection:gh", "repo:web-app",
      "poc-settings:pocs", "poc-target:dev-cluster",
    ]);
    expect(model.groups.map((g) => [g.id, g.column])).toEqual([
      ["projects", "left"], ["agents", "middle"], ["trackers", "middle"], ["connections", "middle"], ["repos", "middle"], ["pocs", "right"],
    ]);
    expect(model.instances.map((i) => [i.id, i.targetCard])).toEqual([["poc:1", "poc-target:dev-cluster"], ["poc:2", "poc-target:dev-cluster"]]);
  });

  it("OverviewModel_ProjectRelations_FromTheCatalog_SolidWhereAStoredReferenceMatches", () => {
    const model = build();
    const from = (card: string) => model.relations.filter((r) => r.fromCard === card).map((r) => [r.toCard, r.toRow !== null, r.solid]);
    expect(from("project:alpha")).toEqual([
      ["agent:alpha-agent", false, true],
      ["tracker:alpha-tracker", false, false],
      ["connection:gh", true, true],
      ["repo:web-app", false, false],
    ]);
    expect(from("project:beta").every(([, , solid]) => solid === false)).toBe(true);
  });

  it("OverviewModel_AConnectionScopedRepo_TargetsThatConnectionsRepoRow", () => {
    const model = build();
    const connection = model.cards.find((c) => c.id === "connection:gh")!;
    expect(connection.rows.filter((r) => r.port).map((r) => r.port)).toEqual(["gh/api", "gh/poc-gitops", "gh/poc-templates"]);
    const toApi = model.relations.filter((r) => r.toCard === "connection:gh" && connection.rows[r.toRow!].port === "gh/api");
    expect(toApi.map((r) => r.fromCard)).toEqual(["project:alpha", "project:beta"]);
    const fromTarget = model.relations.filter((r) => r.fromCard === "poc-target:dev-cluster");
    expect(fromTarget.map((r) => connection.rows[r.toRow!].port)).toEqual(["gh/poc-templates", "gh/poc-gitops"]);
  });

  it("OverviewModel_PocSettings_PointAtTheirAgentAndTracker_ByName", () => {
    const model = build();
    expect(model.relations.filter((r) => r.fromCard === "poc-settings:pocs").map((r) => [r.toCard, r.solid])).toEqual([
      ["agent:alpha-agent", false], ["tracker:alpha-tracker", false],
    ]);
  });

  it("OverviewModel_AgentCard_CarriesModelCapacityBudgetPriceAndKey", () => {
    const agent = build().cards.find((c) => c.id === "agent:alpha-agent")!;
    expect(agent.rows.map((r) => [r.label, r.value])).toEqual([
      ["Model", "model-large"],
      ["Planning", "model-small"],
      ["Capacity", "2 of 4 parallel runs"],
      ["Budget", "400k input tokens/min"],
      ["Price", "$15 in · $75 out per M"],
      ["Key", "agent-key"],
    ]);
    expect(agent.rows[2].bar).toEqual({ fraction: 0.5, tone: "run" });
    expect(agent.rows[5].mark?.text).toBe("set");
  });

  it("OverviewModel_NullSections_LeaveTheirFactsOut", () => {
    const model = build({ v: view({ activity: null, runsInUse: null, secrets: null, pocs: null }) });
    expect(model.cards.find((c) => c.id === "project:alpha")!.stats).toBeNull();
    expect(model.cards.flatMap((c) => c.rows).some((r) => r.mark?.text === "set")).toBe(false);
    expect(model.cards.find((c) => c.id === "tracker:alpha-tracker")!.rows.some((r) => r.label === "Tickets")).toBe(false);
    expect(model.instances).toEqual([]);
  });

  it("OverviewModel_ABrokenReference_MarksTheRowMissing_AndDrawsNoRelation", () => {
    const model = overviewModel(t, {
      catalog: catalog({ projects: [{ ...catalog().projects[0], repos: ["nowhere/api"] }] }), pocs: null, view: view(),
    });
    const alpha = model.cards.find((c) => c.id === "project:alpha")!;
    expect(alpha.tone).toBe("bad");
    expect(alpha.rows.find((r) => r.value === "nowhere/api")?.mark?.text).toBe("missing");
    expect(model.relations.some((r) => r.fromCard === "project:alpha" && r.toCard.startsWith("connection"))).toBe(false);
  });

  it("OverviewFocus_ACard_LightsOneHop_AnInstance_LightsItsTarget", () => {
    const model = build({ v: view({ pocs: [poc({ id: 1, name: "shop-demo" })] }) });
    const agent = overviewFocus(model, "agent:alpha-agent")!;
    expect([...agent.cards].sort()).toEqual(["agent:alpha-agent", "poc-settings:pocs", "project:alpha", "project:beta"]);
    expect(agent.cards.has("connection:gh")).toBe(false);
    const instance = overviewFocus(model, "poc:1")!;
    expect([...instance.cards]).toEqual(["poc-target:dev-cluster"]);
    expect(overviewFocus(model, "poc-target:dev-cluster")!.instances.has("poc:1")).toBe(true);
    expect(overviewFocus(model, null)).toBeNull();
  });

  it("OverviewModel_AProjectOutsideTheCallersRunScope_ShowsNoStats_NotZeros", () => {
    const model = build();
    expect(model.cards.find((c) => c.id === "project:alpha")!.stats).not.toBeNull();
    expect(model.cards.find((c) => c.id === "project:beta")!.stats).toBeNull();
  });

  it("ReminderDay_IsTheLargestReminderDay_WhateverTheOrder", () => {
    expect(reminderDay({ ...pocs().targets[0], reminderDays: [1, 7, 14] })).toBe(14);
    expect(reminderDay({ ...pocs().targets[0], reminderDays: [] })).toBeNull();
  });
});
