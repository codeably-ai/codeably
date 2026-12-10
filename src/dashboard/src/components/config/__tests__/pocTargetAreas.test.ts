import { describe, expect, it } from "vitest";
import { translator } from "@/lib/i18n/translate";
import type { PocTargetSetting } from "@/lib/configApi";
import { newPocTarget } from "../PocsSettingsForm";
import { firstOpenArea, pocTargetAreas, pocTargetProgress, type PocTargetAreaInput } from "../pocTargetAreas";
import { checkKey, checksToRun, type PocCheckAnswer } from "../usePocTargetChecks";

// 2026-12-10-110b: a target's areas read their state from the draft, the placed save problems and the last check of the
// same draft — and nothing else.

const t = translator("en");
const NONE: PocTargetAreaInput = { enabled: true, problems: {}, checks: {} };

function ready(): PocTargetSetting {
  return {
    ...newPocTarget(), name: "main", sourceRepo: "lab/poc-src", domainPattern: "{app}.poc.example.com",
    registry: { loginServer: "registry.example.com", repository: "pocs" },
    secrets: { provider: "sealed_secrets", sealedSecretsCert: "-----BEGIN CERTIFICATE-----", sealedSecretsCertUrl: null, scope: "strict" },
    argo: { url: "https://argocd.example.com", tokenSecret: "argo_token", project: "", tokenWarnDays: 14, namespace: "argocd", repoUrl: "" },
    database: { provider: "postgres", adminSecret: "db_admin" },
  };
}

const statusOf = (target: PocTargetSetting, input = NONE) =>
  Object.fromEntries(pocTargetAreas(t, target, input).map((a) => [a.id, a.status]));

describe("pocTargetAreas", () => {
  it("PocTargetAreas_ANewTarget_IsNotSetWhereItsRequiredValueIsEmpty", () => {
    expect(statusOf({ ...newPocTarget(), name: "main" })).toEqual({
      repos: "unset", address: "unset", build: "unset", template: "ready", argo: "unset", secrets: "unset", database: "unset",
      lifetime: "ready",
    });
  });

  it("PocTargetAreas_AFilledTarget_IsReadyEverywhere_WithItsSummaries", () => {
    const areas = pocTargetAreas(t, ready(), NONE);

    expect(areas.every((a) => a.status === "ready")).toBe(true);
    expect(areas.find((a) => a.id === "repos")?.summary).toBe("lab/poc-src");
    expect(areas.find((a) => a.id === "lifetime")?.summary).toBe("90 days, 3 per person");
    expect(pocTargetProgress(t, areas).text).toBe("8 of 8 areas ready. Every area is set up.");
  });

  it("PocTargetAreas_ARefusedField_MarksItsAreaOnly", () => {
    const status = statusOf(ready(), { ...NONE, problems: { gateway: ["pocs.targets[].gateway.name is empty"] } });

    expect(status.address).toBe("attention");
    expect(status.repos).toBe("ready");
  });

  it("PocTargetAreas_AFailedCheckMarks_ButARefusedOrBrokenCheckDoesNot", () => {
    const failed: PocCheckAnswer = { status: "done", ok: false, steps: { ok: false, steps: [] }, template: null };

    expect(statusOf(ready(), { ...NONE, checks: { argo: failed } }).argo).toBe("attention");
    expect(statusOf(ready(), { ...NONE, checks: { argo: { status: "refused", message: "403" } } }).argo).toBe("ready");
    expect(statusOf(ready(), { ...NONE, checks: { database: { status: "failed", message: "HTTP 500" } } }).database).toBe("ready");
  });

  it("PocTargetAreas_AnEmptyNameWhileOn_NeedsAttention", () => {
    expect(statusOf({ ...ready(), name: "" }).repos).toBe("attention");
    expect(statusOf({ ...ready(), name: "" }, { ...NONE, enabled: false }).repos).toBe("ready");
  });

  it("FirstOpenArea_AndProgress_PointAtAttentionBeforeNotSet", () => {
    const areas = pocTargetAreas(t, { ...ready(), database: null }, { ...NONE, problems: { argo: ["pocs.targets[].argo.url is 'x'"] } });

    expect(firstOpenArea(areas)).toBe("argo");
    expect(pocTargetProgress(t, areas).text).toBe("6 of 8 areas ready. Next: Argo CD. A saved value was refused.");
  });
});

describe("usePocTargetChecks keys", () => {
  it("CheckKey_TheBuildCheckFollowsTheName_TheOthersTheirBlock", () => {
    const target = ready();

    expect(checkKey("build", { ...target, domainPattern: "{app}.other.example.com" })).toBe(checkKey("build", target));
    expect(checkKey("argo", { ...target, domainPattern: "{app}.other.example.com" })).toBe(checkKey("argo", target));
    expect(checkKey("template", { ...target, domainPattern: "{app}.other.example.com" })).not.toBe(checkKey("template", target));
  });

  it("ChecksToRun_TheBuildOnlyWhenSaved_ArgoAndDatabaseOnlyWhenSet", () => {
    expect(checksToRun(ready(), true)).toEqual(["template", "build", "argo", "database"]);
    expect(checksToRun({ ...ready(), argo: null, database: null }, false)).toEqual(["template"]);
  });
});
