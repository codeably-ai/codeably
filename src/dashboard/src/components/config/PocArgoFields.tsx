"use client";

import type { PocArgoSetting, PocTargetSetting, StudioEntity } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { NumberField, SelectField, TextField, keep } from "./formFields";
import { PocArea } from "./PocAreaLayout";
import { PocArgoRepoPicker, pocGitOpsConnection } from "./PocArgoRepoPicker";
import { PocCheckButton, PocCheckResult } from "./PocCheckResult";
import { PocPreviewReadBox } from "./PocPreviewReadBox";
import type { PocCheckAnswer } from "./usePocTargetChecks";

// 2026-11-23-c81ec: the Argo CD a target's PoC runs follow their rollouts on. The role token is a secret the dashboard
// never sees; Test connection reads its expiry on the server and shows it as a step. The server refuses what
// PocArgoConfig.Problems() names. 2026-11-30-c7d6: the block is optional — untouched it is sent as null.
// 2026-12-01-f674: read-only status — the operator's app-of-apps deploys each PoC's file, so the ApplicationSet fields
// are gone; http to any host is accepted, and the URL's (i) and Test connection say what it costs.
// 2026-12-02-d5ff: the section says it is optional; a url without a token is saved and counts as not connected.
// 2026-12-07-77d3c: namespace and repo URL — where Install's starter puts each PoC's Application, and the repo it reads.
// 2026-12-10-110b: one area of the target. The repo URL is picked from the GitOps repo's connection discovery
// (PocArgoRepoPicker), a hand-typed one stays under More options, and "What the preview app will read" sits beside it.

export const ARGO_URL_PLACEHOLDER = "https://argocd.example.internal";

/** The server's defaults (PocArgoConfig). A target without an argo block shows these; the URL, token and project have
 *  none. */
export function newPocArgo(): PocArgoSetting {
  return { url: "", tokenSecret: "", project: "", tokenWarnDays: 14, namespace: "argocd", repoUrl: "" };
}

/** Whether the block holds nothing but the defaults: such a block is no block, and is sent as null. */
export function isUnsetPocArgo(argo: PocArgoSetting): boolean {
  const defaults = newPocArgo();
  return (Object.keys(defaults) as (keyof PocArgoSetting)[]).every((key) => (argo[key] ?? null) === defaults[key]);
}

/** Only the keys the server reads: a block loaded before 2026-12-01-f674 may still carry the retired ones. */
export function pickPocArgo(argo: PocArgoSetting | null | undefined): PocArgoSetting {
  const value = { ...newPocArgo(), ...argo };
  return {
    url: value.url, tokenSecret: value.tokenSecret, project: value.project, tokenWarnDays: value.tokenWarnDays,
    namespace: value.namespace, repoUrl: value.repoUrl,
  };
}

export function PocArgoFields({ target, catalog, testId, check, template, onCheck, onCheckTemplate, onChange }: {
  target: PocTargetSetting; catalog: { repos: StudioEntity[]; connections: StudioEntity[]; secrets: StudioEntity[] };
  testId: string;
  /** The Argo CD check's and Check template's answers for this draft. */
  check: PocCheckAnswer | null; template: PocCheckAnswer | null;
  onCheck: () => void; onCheckTemplate: () => void;
  onChange: (argo: PocArgoSetting | null) => void;
}) {
  const t = useT();
  const id = `${testId}-argo`;
  const value = pickPocArgo(target.argo);
  const set = (patch: Partial<PocArgoSetting>) => {
    const next = { ...value, ...patch };
    onChange(isUnsetPocArgo(next) ? null : next);
  };
  const connection = pocGitOpsConnection(target, catalog.connections, catalog.repos);
  const badge = check?.status === "done"
    ? <span className={`pset-badge ${check.ok ? "ok" : "bad"}`} data-testid={`${id}-badge`}>
        {check.ok ? t("config.pocs.check.connected") : t("config.pocs.check.notConnected")}
      </span>
    : null;
  return (
    <PocArea title={t("config.pocs.argo.title")} help={t("config.pocs.argo.help")} badge={badge} testId={id}
      moreOpen={!connection && !!value.repoUrl}
      more={<>
        <TextField label={t("config.pocs.argo.project")} info={t("config.pocs.argo.project.info")} value={value.project} mono testId={`${id}-project`}
          help={t("config.pocs.argo.project.help")} onChange={(v) => set({ project: v.trim() })} />
        <TextField label={t("config.pocs.argo.namespace")} info={t("config.pocs.argo.namespace.info")} value={value.namespace} mono testId={`${id}-namespace`}
          help={t("config.pocs.argo.namespace.help")} onChange={(v) => set({ namespace: v.trim() })} />
        <NumberField label={t("config.pocs.argo.tokenWarnDays")} info={t("config.pocs.argo.tokenWarnDays.info")} value={value.tokenWarnDays} testId={`${id}-token-warn-days`}
          help={t("config.pocs.argo.tokenWarnDays.help")} onChange={(v) => set({ tokenWarnDays: keep(v, value.tokenWarnDays) })} />
        <TextField label={t("config.pocs.argo.repoUrl.typed")} info={t("config.pocs.argo.repoUrl.info")} value={value.repoUrl} mono testId={`${id}-repo-url`}
          help={t("config.pocs.argo.repoUrl.help")} onChange={(v) => set({ repoUrl: v.trim() })} />
      </>}
      actions={<PocCheckButton label={t("config.pocs.argo.test")} answer={check} testId={`${id}-check`} onRun={onCheck} />}>
      <TextField label={t("config.pocs.argo.url")} info={t("config.pocs.argo.url.info")} value={value.url} mono testId={`${id}-url`}
        placeholder={ARGO_URL_PLACEHOLDER} help={t("config.pocs.argo.url.help")} onChange={(v) => set({ url: v.trim() })} />
      <SelectField label={t("config.pocs.argo.tokenSecret")} info={t("config.pocs.argo.tokenSecret.info")} value={value.tokenSecret} options={catalog.secrets.map((s) => s.id)}
        placeholder={t("config.pocs.pick")} testId={`${id}-token-secret`} help={t("config.pocs.argo.tokenSecret.help")}
        onChange={(v) => set({ tokenSecret: v })} />
      <PocArgoRepoPicker connection={connection} value={value.repoUrl} testId={`${id}-repo`}
        onPick={(url) => set({ repoUrl: url })} />
      <PocPreviewReadBox target={target} answer={template} testId={`${id}-read`} onCheck={onCheckTemplate} />
      <PocCheckResult answer={check} testId={`${id}-check`} />
    </PocArea>
  );
}
