"use client";

import { useState } from "react";
import "@/styles/poc-settings.css";
import type {
  PocArchiveSetting, PocDisplaySetting, PocGitOpsSetting, PocLifetimeSetting, PocRolloutSetting, PocScanSetting, PocsSetting, PocTargetSetting, PocVariablesSetting, SettingValue, StudioEntity,
} from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import type { TextKey } from "@/lib/i18n/translate";
import { CheckField, NumberField, RefSelect, TextField, keep } from "./formFields";
import { newPocRegistry } from "./PocRegistryFields";
import { newPocSecrets } from "./PocSecretsFields";
import { PocsFieldNotes } from "./PocsFieldNotes";
import { placePocsProblems } from "./pocsProblems";
import { MachineIdentityFields } from "./MachineIdentityFields";
import { POC_PREVIEW_DEFAULTS, PocPreviewFields } from "./PocPreviewFields";
import { POC_GIT_SANDBOX_DEFAULTS, PocGitSandboxFields } from "./PocGitSandboxFields";
import { POC_CHAT_DEFAULTS, PocChatFields } from "./PocChatFields";
import { POC_AUDIENCE_DEFAULTS, POC_SIGN_IN_DEFAULTS, PocSignInFields } from "./PocSignInFields";
import { POC_TEMPLATE_DEFAULTS, PocAppTemplateFields } from "./PocAppTemplateFields";
import { PocArea, PocAreaLayout, type PocAreaItem } from "./PocAreaLayout";
import { PocTargetFields } from "./PocTargetFields";
import { PocTargetStatusBar } from "./PocTargetStatusBar";
import { firstOpenArea, pocTargetAreas, type PocTargetAreaId } from "./pocTargetAreas";
import { usePocTargetChecks } from "./usePocTargetChecks";

// 2026-11-23-933da: the PoCs settings (codeably.yml pocs:) — the switch first, then the agent and tracker every
// person's poc- project names, then the targets. Every field stays editable while the switch is off, so a target can
// be set up before anyone sees the page. The server refuses what PocsConfig.Problems() names; this form only edits.
// 2026-11-23-c81ee: the lifetime block (pass interval, extension days and allowance) is always sent.
// 2026-11-24-f965: while the switch is on, an empty agent, tracker, target list, target name or source repository says
// "required" at its field; a refused save's sentences are placed at the fields their keys name (pocsProblems).
// 2026-11-25-0873: the machine identity every PoC act runs under (pocs.machine), the same fields as a project's.
// 2026-12-10-110b: three tabs under the switch, agent and tracker — Targets (each target a checklist of areas, one open,
// with its status bar), Chat a PoC (preview, chat, app template) and Limits and defaults (the machine identity and every
// bound). The values sent are the same as before; only the layout changed.

export interface PocsCatalog {
  agents: StudioEntity[];
  trackers: StudioEntity[];
  repos: StudioEntity[];
  connections: StudioEntity[];
  /** 2026-11-23-933de: the registry pull token is picked from the secrets catalog. */
  secrets: StudioEntity[];
}

export { DOMAIN_PLACEHOLDER } from "./PocTargetFields";

/** 2026-11-23-933db: the server's archive defaults (PocArchiveLimits). A value read without archive is given these, and
 *  every change sends archive back, because a save without it would reset the limits. */
export const POC_ARCHIVE_DEFAULTS: PocArchiveSetting = {
  maxZipMb: 25, maxUnpackedMb: 100, maxEntries: 2000, maxRatio: 100, maxPathChars: 240, maxFileMb: 10, maxBinaryMb: 20,
  maxDockerfileKb: 64, mismatchRatioPercent: 50, mismatchFileLimit: 100,
};

/** 2026-11-23-933dc: the server's scan defaults (PocScanConfig). Like archive, scan and blockedRetentionDays are always
 *  sent back. 2026-11-23-933dg: an empty image means the server's pinned default; an operator sets one only for a mirror. */
export const POC_SCAN_DEFAULTS: PocScanSetting = {
  osvImage: "", timeoutSeconds: 300, unfixedCriticalBlock: true, secretMinConfidence: 8, trivyImage: "", explainMaxChars: 40000, notesPerRule: 20,
};

export const POC_BLOCKED_RETENTION_DAYS_DEFAULT = 7;

/** 2026-11-23-933dg: the server's default images, shown as placeholders. */
export const OSV_IMAGE_PLACEHOLDER =
  "ghcr.io/google/osv-scanner:v2.2.4@sha256:f7ba4be68bac8086b1f88fd598fdca1ca67239c79ad2c2b5c78e03a82e5187c4";

export const TRIVY_IMAGE_PLACEHOLDER =
  "aquasec/trivy:0.76.2@sha256:8f6bb947dbc528902e11f2f5be52f7b519f6a39d5d148f41166f2040499768fb";

/** 2026-11-23-933dg: the server's variables bounds (PocVariablesConfig); like archive, always sent back. */
export const POC_VARIABLES_DEFAULTS: PocVariablesSetting = { maxNames: 64, maxValueKb: 4 };

/** 2026-11-23-c81eb: the server's GitOps commit defaults (PocGitOpsConfig); like archive, always sent back. */
export const POC_GITOPS_DEFAULTS: PocGitOpsSetting = { commitAttempts: 3, maxFolderFiles: 500 };

/** 2026-11-23-c81ec: the server's rollout defaults (PocRolloutConfig) and the PoC run wall-time budget; like archive,
 *  always sent back. */
export const POC_ROLLOUT_DEFAULTS: PocRolloutSetting = {
  pollSeconds: 10, deadlineSeconds: 600, endMarginSeconds: 60, commitAllowanceSeconds: 120, addressWaitSeconds: 180,
};

export const POC_RUN_WALL_TIME_SECONDS_DEFAULT = 2700;
/** 2026-11-23-c81ed: the server's default of pocs.readiness_path_max_chars (PocsConfig); always sent like the rest. */
export const POC_READINESS_PATH_MAX_CHARS_DEFAULT = 256;

/** 2026-12-01-b518c: the server's display defaults (PocDisplayConfig); always sent back like the rest. */
export const POC_DISPLAY_DEFAULTS: PocDisplaySetting = { imageMaxKb: 512, titleMaxChars: 80 };

/** 2026-11-23-c81ee: the server's lifetime defaults (PocLifetimeConfig); like archive, always sent back. */
export const POC_LIFETIME_DEFAULTS: PocLifetimeSetting = {
  intervalSeconds: 3600, extendDays: 90, maxOwnerExtensions: 2,
};

/** A new target carries the server's defaults; the address has none, only a placeholder. 2026-12-01-f674: the deploy
 *  location is proposed empty (the GitOps repo root, one file per PoC); an absent key still reads 'deploy' on the server. */
export function newPocTarget(): PocTargetSetting {
  return {
    name: "", sourceRepo: "", gitopsRepo: null, root: "pocs", deployRoot: "", templatePath: "poc-template",
    domainPattern: null, lifetimeDays: 90, reminderDays: [14, 7, 1], perPersonLimit: 3, registry: newPocRegistry(),
    secrets: newPocSecrets(), gateway: { name: null, namespace: null, peer: null }, argo: null,
  };
}

type PocsTab = "targets" | "chat" | "limits";

const TABS: { id: PocsTab; label: TextKey }[] = [
  { id: "targets", label: "config.pocs.tab.targets" },
  { id: "chat", label: "config.pocs.tab.chat" },
  { id: "limits", label: "config.pocs.tab.limits" },
];

export function PocsSettingsForm({ value, onChange, catalog, saveError = null, persisted = null }: {
  value: PocsSetting; onChange: (v: SettingValue) => void; catalog: PocsCatalog;
  /** 2026-11-24-f965: the last refused save's message; its sentences are placed at their fields. */
  saveError?: string | null;
  /** 2026-12-10-110b: the saved value — Install and the build check read the saved target, so they wait while it differs. */
  persisted?: PocsSetting | null;
}) {
  const t = useT();
  const [tab, setTab] = useState<PocsTab>("targets");
  const [selected, setSelected] = useState(0);
  // Bumped when a target is removed, so the target shown next starts with none of the removed one's local state.
  const [generation, setGeneration] = useState(0);
  const [openArea, setOpenArea] = useState<Record<number, PocTargetAreaId>>({});
  const [chatArea, setChatArea] = useState("preview");
  const [limitsArea, setLimitsArea] = useState("machine");
  const checks = usePocTargetChecks();
  const archive = value.archive ?? POC_ARCHIVE_DEFAULTS;
  const scan = value.scan ?? POC_SCAN_DEFAULTS;
  const blockedRetentionDays = value.blockedRetentionDays ?? POC_BLOCKED_RETENTION_DAYS_DEFAULT;
  const variables = value.variables ?? POC_VARIABLES_DEFAULTS;
  const gitops = value.gitops ?? POC_GITOPS_DEFAULTS;
  const rollout = value.rollout ?? POC_ROLLOUT_DEFAULTS;
  const runWallTimeSeconds = value.runWallTimeSeconds ?? POC_RUN_WALL_TIME_SECONDS_DEFAULT;
  const readinessPathMaxChars = value.readinessPathMaxChars ?? POC_READINESS_PATH_MAX_CHARS_DEFAULT;
  const lifetime = value.lifetime ?? POC_LIFETIME_DEFAULTS;
  const display = value.display ?? POC_DISPLAY_DEFAULTS;
  const preview = value.preview ?? POC_PREVIEW_DEFAULTS; // 2026-12-07-77d3e
  const chat = value.chat ?? POC_CHAT_DEFAULTS; // 2026-12-07-77d3f
  const template = value.template ?? POC_TEMPLATE_DEFAULTS; // 2026-12-09-06d8
  const gitSandbox = value.gitSandbox ?? POC_GIT_SANDBOX_DEFAULTS; // 2026-12-17-3524a
  const signIn = value.signIn ?? POC_SIGN_IN_DEFAULTS; // 2026-12-20-7534a
  const audience = value.audience ?? POC_AUDIENCE_DEFAULTS; // 2026-12-20-7534a
  // 2026-11-23-933dg: a target read without a secrets block is given the defaults and sends them back;
  // 2026-11-23-c81eb: so is one without an ingress, auth, network, quota or container block. 2026-11-30-c7d6: argo is
  // optional, so a target without it stays without it until its Argo section is edited.
  // 2026-12-01-ebf3c: the ingress, auth, network, quota and container blocks are retired; a loaded target's are not sent back.
  const targets = (value.targets ?? []).map(normalizeTarget);
  const set = (patch: Partial<PocsSetting>) =>
    onChange({
      ...value, archive, scan, blockedRetentionDays, variables, gitops, rollout, runWallTimeSeconds, readinessPathMaxChars,
      lifetime, display, preview, chat, template, gitSandbox, signIn, audience, targets, ...patch,
    });
  const setAt = (i: number, patch: Partial<PocTargetSetting>) =>
    set({ targets: targets.map((target, j) => (j === i ? { ...target, ...patch } : target)) });
  const problems = placePocsProblems(saveError, targets.map((target) => target.name));
  const on = value.enabled;
  const current = Math.min(selected, Math.max(targets.length - 1, 0));
  const savedTargets = (persisted?.targets ?? []).map(normalizeTarget);
  const isSaved = (i: number) => savedTargets[i] !== undefined && JSON.stringify(savedTargets[i]) === JSON.stringify(targets[i]);
  const areasOf = (i: number) => pocTargetAreas(t, targets[i], {
    enabled: on, problems: problems.target[i] ?? {},
    checks: Object.fromEntries((["template", "build", "argo", "database"] as const).map((kind) => [kind, checks.answer(kind, i, targets[i])])),
  });

  const chatItems: PocAreaItem[] = [
    { id: "preview", name: t("config.pocs.preview.title") },
    { id: "chat", name: t("config.pocs.chat.title") },
    { id: "signIn", name: t("config.pocs.signIn.title") },
    { id: "appTemplate", name: t("config.pocs.appTemplate.title") },
  ];
  const limitItems: PocAreaItem[] = [
    { id: "machine", name: t("config.pocs.machine.title") },
    { id: "archive", name: t("config.pocs.archive.title") },
    { id: "scan", name: t("config.pocs.scan.title") },
    { id: "variables", name: t("config.pocs.variables.title") },
    { id: "gitops", name: t("config.pocs.gitops.title") },
    { id: "rollout", name: t("config.pocs.rollout.title") },
    { id: "lifetime", name: t("config.pocs.lifetime.title") },
    { id: "gitSandbox", name: t("config.pocs.gitSandbox.title") },
  ];

  return (
    <div className="poc-settings" data-testid="setting-pocs">
      <div className="pset-general">
        <CheckField label={t("config.pocs.enabled.label")} value={value.enabled} onChange={(v) => set({ enabled: v })}
          testId="setting-pocs-enabled" help={t("config.pocs.enabled.help")} />
        <span className="help">{t("config.pocs.projects.help")}</span>
        <div className="pset-pair">
          <div>
            <RefSelect label={t("config.pocs.agent.label")} value={value.projectAgent ?? ""} options={catalog.agents}
              placeholder={t("config.pocs.pick")} testId="setting-pocs-agent" onChange={(v) => set({ projectAgent: v || null })} />
            <PocsFieldNotes testId="setting-pocs-agent" missing={on && !value.projectAgent} problems={problems.agent} />
          </div>
          <div>
            <RefSelect label={t("config.pocs.tracker.label")} value={value.projectTracker ?? ""} options={catalog.trackers}
              placeholder={t("config.pocs.pick")} testId="setting-pocs-tracker" onChange={(v) => set({ projectTracker: v || null })} />
            <PocsFieldNotes testId="setting-pocs-tracker" missing={on && !value.projectTracker} problems={problems.tracker} />
          </div>
        </div>
      </div>

      <div className="pset-tabs" role="tablist" aria-label={t("config.pocs.tabs.label")}>
        {TABS.map(({ id, label }) => (
          <button key={id} type="button" role="tab" className="pset-tab" aria-selected={tab === id} data-testid={`setting-pocs-tab-${id}`}
            onClick={() => setTab(id)}>
            {t(label)}
          </button>
        ))}
      </div>

      {tab === "targets" && (
        <div className="pset-tabpanel" role="tabpanel" data-testid="setting-pocs-targets">
          <div className="pset-targets" role="group" aria-label={t("config.pocs.targets.label")}>
            {targets.map((target, i) => (
              <button key={i} type="button" className="pset-tab small" aria-pressed={i === current}
                data-testid={`setting-pocs-target-${i}-pick`} onClick={() => setSelected(i)}>
                {target.name || t("config.pocs.target.untitled", { number: i + 1 })}
              </button>
            ))}
            <button type="button" className="pset-btn" data-testid="setting-pocs-target-add"
              onClick={() => { set({ targets: [...targets, newPocTarget()] }); setSelected(targets.length); }}>
              {t("config.pocs.target.add")}
            </button>
          </div>
          {targets.length === 0 && <span className="help" data-testid="setting-pocs-no-target">{t("config.pocs.targets.none")}</span>}
          <PocsFieldNotes testId="setting-pocs-targets" missing={on && targets.length === 0} problems={problems.targets} />
          {targets.length > 0 && (() => {
            const i = current;
            const areas = areasOf(i);
            return (
              <div className="pset-target" key={`${i}-${generation}`} data-testid={`setting-pocs-target-${i}`}>
                <PocTargetStatusBar target={targets[i]} index={i} areas={areas} enabled={on} saved={isSaved(i)} checks={checks}
                  testId={`setting-pocs-target-${i}-bar`} />
                <PocTargetFields target={targets[i]} index={i} catalog={catalog} enabled={on} saved={isSaved(i)}
                  problems={problems.target[i] ?? {}} areas={areas} open={openArea[i] ?? firstOpenArea(areas)}
                  onOpen={(area) => setOpenArea({ ...openArea, [i]: area })} checks={checks}
                  onChange={(patch) => setAt(i, patch)}
                  onRemove={() => { set({ targets: targets.filter((_, j) => j !== i) }); setSelected(Math.max(0, i - 1)); setOpenArea({}); setGeneration(generation + 1); }} />
              </div>
            );
          })()}
        </div>
      )}

      {tab === "chat" && (
        <div className="pset-tabpanel" role="tabpanel">
          <PocAreaLayout label={t("config.pocs.areas.label")} items={chatItems} open={chatArea} onOpen={setChatArea} testId="setting-pocs">
            {chatArea === "preview" && <PocPreviewFields preview={preview} onChange={(next) => set({ preview: next })} />}
            {chatArea === "chat" && <PocChatFields chat={chat} onChange={(next) => set({ chat: next })} />}
            {chatArea === "signIn" && <PocSignInFields signIn={signIn} audience={audience} onChange={(patch) => set(patch)} />}
            {chatArea === "appTemplate" && <PocAppTemplateFields template={template} onChange={(next) => set({ template: next })} />}
          </PocAreaLayout>
        </div>
      )}

      {tab === "limits" && (
        <div className="pset-tabpanel" role="tabpanel">
          <PocAreaLayout label={t("config.pocs.areas.label")} items={limitItems} open={limitsArea} onOpen={setLimitsArea} testId="setting-pocs">
            {limitsArea === "machine" && (
              <PocArea title={t("config.pocs.machine.title")} help={t("config.pocs.machine.help")} testId="setting-pocs-machine">
                <MachineIdentityFields value={value.machine} secrets={catalog.secrets} testPrefix="setting-pocs-machine"
                  onChange={(machine) => set({ machine: machine.name || machine.email || machine.github || machine.gitlab || machine.azureDevops ? machine : null })} />
              </PocArea>
            )}
            {limitsArea === "archive" && (
              <PocArea title={t("config.pocs.archive.title")} help={t("config.pocs.archive.help")} testId="setting-pocs-archive">
                <PocArchiveFields archive={archive} onChange={(patch) => set({ archive: { ...archive, ...patch } })} />
              </PocArea>
            )}
            {limitsArea === "scan" && (
              <PocArea title={t("config.pocs.scan.title")} testId="setting-pocs-scan">
                <span className="help" data-testid="setting-pocs-scan-secret-fixed">{t("config.pocs.scan.secretFixed")}</span>
                <PocScanFields scan={scan} blockedRetentionDays={blockedRetentionDays}
                  onScan={(patch) => set({ scan: { ...scan, ...patch } })}
                  onRetention={(days) => set({ blockedRetentionDays: days })} />
              </PocArea>
            )}
            {limitsArea === "variables" && (
              <PocArea title={t("config.pocs.variables.title")} help={t("config.pocs.variables.help")} testId="setting-pocs-variables">
                <NumberField label={t("config.pocs.variables.maxNames")} value={variables.maxNames} testId="setting-pocs-variables-maxNames"
                  help={t("config.pocs.variables.maxNames.help")}
                  onChange={(v) => set({ variables: { ...variables, maxNames: keep(v, variables.maxNames) } })} />
                <NumberField label={t("config.pocs.variables.maxValueKb")} value={variables.maxValueKb} testId="setting-pocs-variables-maxValueKb"
                  help={t("config.pocs.variables.maxValueKb.help")}
                  onChange={(v) => set({ variables: { ...variables, maxValueKb: keep(v, variables.maxValueKb) } })} />
              </PocArea>
            )}
            {limitsArea === "gitops" && (
              <PocArea title={t("config.pocs.gitops.title")} help={t("config.pocs.gitops.help")} testId="setting-pocs-gitops">
                <NumberField label={t("config.pocs.gitops.commitAttempts")} value={gitops.commitAttempts} testId="setting-pocs-gitops-commitAttempts"
                  help={t("config.pocs.gitops.commitAttempts.help")}
                  onChange={(v) => set({ gitops: { ...gitops, commitAttempts: keep(v, gitops.commitAttempts) } })} />
                <NumberField label={t("config.pocs.gitops.maxFolderFiles")} value={gitops.maxFolderFiles} testId="setting-pocs-gitops-maxFolderFiles"
                  help={t("config.pocs.gitops.maxFolderFiles.help")}
                  onChange={(v) => set({ gitops: { ...gitops, maxFolderFiles: keep(v, gitops.maxFolderFiles) } })} />
              </PocArea>
            )}
            {limitsArea === "rollout" && (
              <PocArea title={t("config.pocs.rollout.title")} help={t("config.pocs.rollout.help")} testId="setting-pocs-rollout">
                {ROLLOUT_FIELDS.map(({ key, label, help }) => (
                  <NumberField key={key} label={t(label)} value={rollout[key]} help={t(help)} testId={`setting-pocs-rollout-${key}`}
                    onChange={(v) => set({ rollout: { ...rollout, [key]: keep(v, rollout[key]) } })} />
                ))}
                <NumberField label={t("config.pocs.runWallTimeSeconds")} value={runWallTimeSeconds} testId="setting-pocs-runWallTimeSeconds"
                  help={t("config.pocs.runWallTimeSeconds.help")}
                  onChange={(v) => set({ runWallTimeSeconds: keep(v, runWallTimeSeconds) })} />
                <NumberField label={t("config.pocs.readinessPathMaxChars")} value={readinessPathMaxChars}
                  testId="setting-pocs-readinessPathMaxChars" help={t("config.pocs.readinessPathMaxChars.help")}
                  onChange={(v) => set({ readinessPathMaxChars: keep(v, readinessPathMaxChars) })} />
                <NumberField label={t("config.pocs.display.imageMaxKb")} value={display.imageMaxKb}
                  testId="setting-pocs-display-imageMaxKb" help={t("config.pocs.display.imageMaxKb.help")}
                  onChange={(v) => set({ display: { ...display, imageMaxKb: keep(v, display.imageMaxKb) } })} />
                <NumberField label={t("config.pocs.display.titleMaxChars")} value={display.titleMaxChars ?? POC_DISPLAY_DEFAULTS.titleMaxChars}
                  testId="setting-pocs-display-titleMaxChars" help={t("config.pocs.display.titleMaxChars.help")}
                  onChange={(v) => set({ display: { ...display, titleMaxChars: keep(v, display.titleMaxChars ?? POC_DISPLAY_DEFAULTS.titleMaxChars) } })} />
              </PocArea>
            )}
            {limitsArea === "lifetime" && (
              <PocArea title={t("config.pocs.lifetime.title")} help={t("config.pocs.lifetime.help")} testId="setting-pocs-lifetime">
                {LIFETIME_FIELDS.map(({ key, label, help }) => (
                  <NumberField key={key} label={t(label)} value={lifetime[key]} help={t(help)} testId={`setting-pocs-lifetime-${key}`}
                    onChange={(v) => set({ lifetime: { ...lifetime, [key]: keep(v, lifetime[key]) } })} />
                ))}
              </PocArea>
            )}
            {limitsArea === "gitSandbox" && <PocGitSandboxFields gitSandbox={gitSandbox} onChange={(next) => set({ gitSandbox: next })} />}
          </PocAreaLayout>
        </div>
      )}
    </div>
  );
}

/** A loaded target as the form sends it back: a secrets block, argo as null when absent, the retired blocks dropped. */
function normalizeTarget(loaded: PocTargetSetting): PocTargetSetting {
  const target: Record<string, unknown> = { ...loaded, secrets: loaded.secrets ?? newPocSecrets(), argo: loaded.argo ?? null };
  for (const retired of RETIRED_TARGET_BLOCKS) delete target[retired];
  return target as unknown as PocTargetSetting;
}

// Each field: its wire name, its label and the one-line reason the bound exists.
const ARCHIVE_FIELDS: { key: keyof PocArchiveSetting; label: TextKey; help: TextKey }[] = [
  { key: "maxZipMb", label: "config.pocs.archive.maxZipMb", help: "config.pocs.archive.maxZipMb.help" },
  { key: "maxUnpackedMb", label: "config.pocs.archive.maxUnpackedMb", help: "config.pocs.archive.maxUnpackedMb.help" },
  { key: "maxEntries", label: "config.pocs.archive.maxEntries", help: "config.pocs.archive.maxEntries.help" },
  { key: "maxRatio", label: "config.pocs.archive.maxRatio", help: "config.pocs.archive.maxRatio.help" },
  { key: "maxPathChars", label: "config.pocs.archive.maxPathChars", help: "config.pocs.archive.maxPathChars.help" },
  { key: "maxFileMb", label: "config.pocs.archive.maxFileMb", help: "config.pocs.archive.maxFileMb.help" },
  { key: "maxBinaryMb", label: "config.pocs.archive.maxBinaryMb", help: "config.pocs.archive.maxBinaryMb.help" },
  { key: "maxDockerfileKb", label: "config.pocs.archive.maxDockerfileKb", help: "config.pocs.archive.maxDockerfileKb.help" },
  { key: "mismatchRatioPercent", label: "config.pocs.archive.mismatchRatioPercent", help: "config.pocs.archive.mismatchRatioPercent.help" },
  { key: "mismatchFileLimit", label: "config.pocs.archive.mismatchFileLimit", help: "config.pocs.archive.mismatchFileLimit.help" },
];

const ROLLOUT_FIELDS: { key: keyof PocRolloutSetting; label: TextKey; help: TextKey }[] = [
  { key: "pollSeconds", label: "config.pocs.rollout.pollSeconds", help: "config.pocs.rollout.pollSeconds.help" },
  { key: "deadlineSeconds", label: "config.pocs.rollout.deadlineSeconds", help: "config.pocs.rollout.deadlineSeconds.help" },
  { key: "endMarginSeconds", label: "config.pocs.rollout.endMarginSeconds", help: "config.pocs.rollout.endMarginSeconds.help" },
  { key: "commitAllowanceSeconds", label: "config.pocs.rollout.commitAllowanceSeconds", help: "config.pocs.rollout.commitAllowanceSeconds.help" },
  { key: "addressWaitSeconds", label: "config.pocs.rollout.addressWaitSeconds", help: "config.pocs.rollout.addressWaitSeconds.help" }, // 2026-12-02-d5ff
];

const LIFETIME_FIELDS: { key: keyof PocLifetimeSetting; label: TextKey; help: TextKey }[] = [
  { key: "intervalSeconds", label: "config.pocs.lifetime.intervalSeconds", help: "config.pocs.lifetime.intervalSeconds.help" },
  { key: "extendDays", label: "config.pocs.lifetime.extendDays", help: "config.pocs.lifetime.extendDays.help" },
  { key: "maxOwnerExtensions", label: "config.pocs.lifetime.maxOwnerExtensions", help: "config.pocs.lifetime.maxOwnerExtensions.help" },
];

function PocArchiveFields({ archive, onChange }: { archive: PocArchiveSetting; onChange: (patch: Partial<PocArchiveSetting>) => void }) {
  const t = useT();
  return (
    <>
      {ARCHIVE_FIELDS.map(({ key, label, help }) => (
        <NumberField key={key} label={t(label)} value={archive[key]} help={t(help)} testId={`setting-pocs-archive-${key}`}
          onChange={(v) => onChange({ [key]: keep(v, archive[key]) })} />
      ))}
    </>
  );
}

function PocScanFields({ scan, blockedRetentionDays, onScan, onRetention }: {
  scan: PocScanSetting; blockedRetentionDays: number;
  onScan: (patch: Partial<PocScanSetting>) => void; onRetention: (days: number) => void;
}) {
  const t = useT();
  return (
    <>
      <TextField label={t("config.pocs.scan.osvImage")} value={scan.osvImage} mono testId="setting-pocs-scan-osvImage"
        placeholder={OSV_IMAGE_PLACEHOLDER} help={t("config.pocs.scan.osvImage.help")}
        onChange={(v) => onScan({ osvImage: v })} />
      <TextField label={t("config.pocs.scan.trivyImage")} value={scan.trivyImage ?? ""} mono testId="setting-pocs-scan-trivyImage"
        placeholder={TRIVY_IMAGE_PLACEHOLDER} help={t("config.pocs.scan.trivyImage.help")}
        onChange={(v) => onScan({ trivyImage: v })} />
      <NumberField label={t("config.pocs.scan.timeoutSeconds")} value={scan.timeoutSeconds} testId="setting-pocs-scan-timeoutSeconds"
        help={t("config.pocs.scan.timeoutSeconds.help")} onChange={(v) => onScan({ timeoutSeconds: keep(v, scan.timeoutSeconds) })} />
      <CheckField label={t("config.pocs.scan.unfixedCriticalBlock")} value={scan.unfixedCriticalBlock}
        testId="setting-pocs-scan-unfixedCriticalBlock" help={t("config.pocs.scan.unfixedCriticalBlock.help")}
        onChange={(v) => onScan({ unfixedCriticalBlock: v })} />
      <NumberField label={t("config.pocs.scan.secretMinConfidence")} value={scan.secretMinConfidence}
        testId="setting-pocs-scan-secretMinConfidence" help={t("config.pocs.scan.secretMinConfidence.help")}
        onChange={(v) => onScan({ secretMinConfidence: keep(v, scan.secretMinConfidence) })} />
      <NumberField label={t("config.pocs.scan.explainMaxChars")} value={scan.explainMaxChars ?? POC_SCAN_DEFAULTS.explainMaxChars!}
        testId="setting-pocs-scan-explainMaxChars" help={t("config.pocs.scan.explainMaxChars.help")}
        onChange={(v) => onScan({ explainMaxChars: keep(v, scan.explainMaxChars ?? POC_SCAN_DEFAULTS.explainMaxChars!) })} />
      <NumberField label={t("config.pocs.scan.notesPerRule")} value={scan.notesPerRule ?? POC_SCAN_DEFAULTS.notesPerRule!}
        testId="setting-pocs-scan-notesPerRule" help={t("config.pocs.scan.notesPerRule.help")}
        onChange={(v) => onScan({ notesPerRule: keep(v, scan.notesPerRule ?? POC_SCAN_DEFAULTS.notesPerRule!) })} />
      <NumberField label={t("config.pocs.blockedRetentionDays")} value={blockedRetentionDays}
        testId="setting-pocs-blockedRetentionDays" help={t("config.pocs.blockedRetentionDays.help")}
        onChange={(v) => onRetention(keep(v, blockedRetentionDays))} />
    </>
  );
}

// A loaded target is normalized before it is shown or sent (normalizeTarget).
// 2026-12-01-ebf3c: target blocks the server no longer reads; a loaded target drops them, so the next save removes them.
const RETIRED_TARGET_BLOCKS = ["ingress", "auth", "network", "quota", "container"];
