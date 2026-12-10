import type { PocTargetSetting } from "@/lib/configApi";
import type { T, TextKey } from "@/lib/i18n/translate";
import type { PocCheckAnswer, PocCheckKind } from "./usePocTargetChecks";

// 2026-12-10-110b: a PoC target as a checklist of areas. Each area's state is read from the draft, the refused save's
// sentences placed at its fields, and the last check of the same draft — nothing else, so nothing is guessed:
// "unset" while the area's required value is empty, "attention" while a saved value was refused or a check found a
// problem, "ready" otherwise. A check that could not run (failed, refused) marks nothing.

export type PocAreaStatus = "ready" | "attention" | "unset";

export type PocTargetAreaId = "repos" | "address" | "build" | "template" | "argo" | "secrets" | "database" | "lifetime";

export interface PocTargetArea {
  id: PocTargetAreaId;
  name: string;
  status: PocAreaStatus;
  summary: string;
}

/** Which refused-save fields (the wire name after pocs.targets[].) belong to which area. A field not listed here is shown at
 *  the target's top. */
export const POC_AREA_FIELDS: Record<PocTargetAreaId, string[]> = {
  repos: ["name", "source_repo", "gitops_repo", "gitops_push_secret", "root", "deploy_root"],
  address: ["domain_pattern", "gateway", "sign_in_proxy"],
  build: ["registry", "agent_pool"],
  template: ["template_path"],
  argo: ["argo"],
  secrets: ["secrets"],
  database: ["database"],
  lifetime: ["lifetime_days", "reminder_days", "per_person_limit"],
};

const AREA_NAME: Record<PocTargetAreaId, TextKey> = {
  repos: "config.pocs.area.repos", address: "config.pocs.area.address", build: "config.pocs.area.build",
  template: "config.pocs.area.template", argo: "config.pocs.area.argo", secrets: "config.pocs.area.secrets",
  database: "config.pocs.area.database", lifetime: "config.pocs.area.lifetime",
};

export const POC_TARGET_AREA_IDS = Object.keys(POC_AREA_FIELDS) as PocTargetAreaId[];

export interface PocTargetAreaInput {
  /** pocs.enabled: while on, an empty name is a missing value. */
  enabled: boolean;
  /** The refused save's sentences of this target, by field. */
  problems: Record<string, string[]>;
  /** The current answer of each check for this draft. */
  checks: Partial<Record<PocCheckKind, PocCheckAnswer | null>>;
}

export function pocTargetAreas(t: T, target: PocTargetSetting, input: PocTargetAreaInput): PocTargetArea[] {
  const refused = (id: PocTargetAreaId) => POC_AREA_FIELDS[id].some((field) => (input.problems[field] ?? []).length > 0);
  const found = (kind: PocCheckKind) => {
    const answer = input.checks[kind];
    return answer?.status === "done" && !answer.ok;
  };
  const area = (id: PocTargetAreaId, unset: boolean, unsetText: TextKey, problem: boolean, summary: string, failedText?: TextKey): PocTargetArea => {
    const attention = refused(id) || problem;
    const status: PocAreaStatus = attention ? "attention" : unset ? "unset" : "ready";
    const text = refused(id) ? t("config.pocs.area.problem")
      : problem && failedText ? t(failedText)
      : unset ? t(unsetText) : summary;
    return { id, name: t(AREA_NAME[id]), status, summary: text };
  };
  const argo = target.argo;
  const secrets = target.secrets;
  return [
    area("repos", !target.sourceRepo.trim(), "config.pocs.area.repos.unset", input.enabled && !target.name.trim(),
      target.gitopsRepo?.trim() || target.sourceRepo.trim()),
    area("address", !(target.domainPattern ?? "").trim(), "config.pocs.area.address.unset", false,
      [target.domainPattern ?? "", target.gateway?.name ?? ""].filter((s) => s.trim()).join(" · ")),
    area("build", !(target.registry?.loginServer ?? "").trim(), "config.pocs.area.build.unset", found("build"),
      target.registry?.loginServer ?? "", "config.pocs.area.build.failed"),
    area("template", !target.templatePath.trim(), "config.pocs.area.template.unset", found("template"),
      target.templatePath, "config.pocs.area.template.failed"),
    area("argo", !(argo?.url?.trim() && argo.tokenSecret?.trim()), "config.pocs.area.argo.unset", found("argo"),
      argo?.url ?? "", "config.pocs.area.argo.failed"),
    area("secrets", !((secrets?.sealedSecretsCert ?? "").trim() || (secrets?.sealedSecretsCertUrl ?? "").trim()),
      "config.pocs.area.secrets.unset", false, t("config.pocs.area.secrets.ready", { scope: secrets?.scope || "strict" })),
    area("database", !target.database?.provider, "config.pocs.area.database.unset", found("database"),
      target.database?.provider ?? "", "config.pocs.area.database.failed"),
    area("lifetime", false, "config.pocs.area.lifetime.help", false,
      t("config.pocs.area.lifetime.summary", { days: target.lifetimeDays, limit: target.perPersonLimit })),
  ];
}

/** The area to open first: the first needing attention, else the first not set, else the first. */
export function firstOpenArea(areas: PocTargetArea[]): PocTargetAreaId {
  return (areas.find((a) => a.status === "attention") ?? areas.find((a) => a.status === "unset") ?? areas[0]).id;
}

/** The status bar's sentence: how many areas are ready, and the next one to look at. */
export function pocTargetProgress(t: T, areas: PocTargetArea[]): { ready: number; text: string; next: PocTargetArea | null } {
  const ready = areas.filter((a) => a.status === "ready").length;
  const head = t("config.pocs.bar.ready", { count: ready, total: areas.length });
  const next = areas.find((a) => a.status === "attention") ?? areas.find((a) => a.status === "unset") ?? null;
  return {
    ready,
    next,
    text: next ? `${head} ${t("config.pocs.bar.next", { area: next.name, summary: next.summary })}` : `${head} ${t("config.pocs.bar.allReady")}`,
  };
}
