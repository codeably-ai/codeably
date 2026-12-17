"use client";

import type { PocGitSandboxSetting } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { PocArea } from "./PocAreaLayout";
import { CheckField, NumberField, keep } from "./formFields";

// 2026-12-17-3524a: pocs.git_sandbox — the sandbox PoC git work runs in: how long each server keeps it after the last
// operation (0: a fresh one per operation), and whether it starts once the server has started.

/** The server's defaults (PocGitSandboxConfig); always sent back like the other pocs blocks. */
export const POC_GIT_SANDBOX_DEFAULTS: PocGitSandboxSetting = { keepSeconds: 7200, warmOnStart: false };

export function PocGitSandboxFields({ gitSandbox, onChange }: {
  gitSandbox: PocGitSandboxSetting; onChange: (gitSandbox: PocGitSandboxSetting) => void;
}) {
  const t = useT();
  return (
    <PocArea title={t("config.pocs.gitSandbox.title")} testId="setting-pocs-gitSandbox">
      <span className="help">{t("config.pocs.gitSandbox.help")}</span>
      <NumberField label={t("config.pocs.gitSandbox.keepSeconds")} value={gitSandbox.keepSeconds} testId="setting-pocs-gitSandbox-keepSeconds"
        help={t("config.pocs.gitSandbox.keepSeconds.help")}
        onChange={(v) => onChange({ ...gitSandbox, keepSeconds: keep(v, gitSandbox.keepSeconds) })} />
      <CheckField label={t("config.pocs.gitSandbox.warmOnStart")} value={gitSandbox.warmOnStart} testId="setting-pocs-gitSandbox-warmOnStart"
        help={t("config.pocs.gitSandbox.warmOnStart.help")} onChange={(v) => onChange({ ...gitSandbox, warmOnStart: v })} />
    </PocArea>
  );
}
