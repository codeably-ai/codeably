import { describe, expect, it } from "vitest";
import type { CallerIdentity } from "@/lib/identityApi";
import { sidebarItems } from "../sidebarItems";

// 2026-11-23-933da: which sidebar items a caller sees, from the known identity and the PoCs read.

function identity(permissions: string[], projectPermissions?: Record<string, string[]>): CallerIdentity {
  return {
    authenticated: true, subject: "s", issuer: "i", roleClaim: "roles", groupClaim: "groups",
    roleClaimValues: [], groupClaimValues: [], roles: [], permissions, findings: [], projectPermissions,
  };
}

const EVERYTHING = [
  "new-work", "work-it-out", "sketches", "series", "your-move", "tickets", "runs", "pull-requests", "deployments",
  "insight", "overview", "delivery", "recent",
];

describe("sidebarItems", () => {
  it("sidebarItems_UnknownIdentity_ShowsEveryItem", () => {
    expect(sidebarItems(null, "unknown")).toEqual(EVERYTHING);
  });

  // 2026-11-23-8df6a + 933da: Pull requests, Deployments, then PoCs.
  it("sidebarItems_PocsOn_OrdersPullRequestsDeploymentsPocs", () => {
    const items = sidebarItems(null, "on");
    const at = items.indexOf("pull-requests");
    expect(items.slice(at, at + 3)).toEqual(["pull-requests", "deployments", "pocs"]);
  });

  it("sidebarItems_DeploymentsGatedLikePullRequests", () => {
    expect(sidebarItems(identity(["runs.read"]), "unknown")).toContain("deployments");
    expect(sidebarItems(identity(["config.read"]), "unknown")).not.toContain("deployments");
  });

  it("sidebarItems_PocsOffOrForbidden_ShowsNoPocsItem", () => {
    expect(sidebarItems(null, "off")).not.toContain("pocs");
    expect(sidebarItems(identity(["runs.read", "dialog.write"]), "forbidden")).not.toContain("pocs");
  });

  it("sidebarItems_PocOnlyIdentity_ShowsOnlyPocs_NoNewWorkNoRecent", () => {
    const pocOnly = identity(["pocs.read", "pocs.write", "identity.read", "connections.assign"], { "poc-ann": ["runs.read", "runs.watch"] });
    expect(sidebarItems(pocOnly, "on")).toEqual(["pocs", "sketches"]); // 2026-12-14-666cb: Sketches after PoCs
    expect(sidebarItems(pocOnly, "off")).toEqual([]);
  });

  it("sidebarItems_WithoutDialogWriteAnywhere_HidesWorkItOut", () => {
    const reader = identity(["runs.read"]);
    expect(sidebarItems(reader, "unknown")).toEqual(EVERYTHING.filter((item) => item !== "work-it-out" && item !== "sketches"));
  });

  it("sidebarItems_DialogWriteInOneProject_KeepsWorkItOut", () => {
    expect(sidebarItems(identity(["runs.read"], { alpha: ["dialog.write"] }), "unknown")).toContain("work-it-out");
  });

  it("sidebarItems_WithoutRunsReadAnywhere_HidesTheWorkAndInsight", () => {
    expect(sidebarItems(identity(["config.read", "config.write"]), "unknown")).toEqual(["new-work", "recent"]);
  });
});

// 2026-12-01-7cfba: nothing in the rail while the scope is unknown or the caller holds nothing yet.
describe("sidebarItems and the shell scope", () => {
  it("sidebarItems_NoneOrPendingScope_ShowsNothing", () => {
    expect(sidebarItems(identity(["identity.read"]), "on", "none")).toEqual([]);
    expect(sidebarItems(null, "on", "pending")).toEqual([]);
  });

  // 2026-12-14-666cb: Sketches follows Work it out under dialog.write, shows with pocs.write alone while PoCs are on.
  it("sidebarItems_Sketches_FollowsWorkItOut_OrPocsWriteAlone_AbsentWithNeither", () => {
    const designer = sidebarItems(identity(["runs.read"], { alpha: ["dialog.write"] }), "off");
    expect(designer.slice(designer.indexOf("work-it-out"), designer.indexOf("work-it-out") + 2)).toEqual(["work-it-out", "sketches"]);
    const maker = identity(["runs.read", "pocs.read", "pocs.write"]);
    expect(sidebarItems(maker, "on")).toContain("sketches");
    expect(sidebarItems(maker, "on")).not.toContain("work-it-out");
    expect(sidebarItems(maker, "off")).not.toContain("sketches");
    expect(sidebarItems(identity(["runs.read"]), "on")).not.toContain("sketches");
  });

  it("sidebarItems_PocsScope_SketchesAfterPocs", () => {
    expect(sidebarItems(null, "on", "pocs")).toEqual(["pocs", "sketches"]);
  });
});
