"use client";

import type { PocTargetSetting } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { TextField } from "./formFields";
import { PocCheckButton, PocCheckResult } from "./PocCheckResult";
import { PocsFieldNotes } from "./PocsFieldNotes";
import type { PocSourceHost } from "./pocSourceHost";
import type { PocCheckAnswer } from "./usePocTargetChecks";

// 2026-11-23-933dd: how a PoC target's image is built — by a pipeline of its source repo's host, which Install writes
// into that repo. 2026-12-01-ebf3b: the build has no settings of its own any more (its names and timings are fixed): the
// section shows the source host's one-time steps and a read-only status check of the saved target.
// 2026-12-01-86a1: one setting again, the agent pool every job runs on (empty: Microsoft-hosted ubuntu-latest).
// 2026-12-10-110b: Install moved to the target's status bar (Install pipeline and charts); the build check runs through
// the target's checks and only on the saved target.

export function PocBuildFields({ target, host, testId, problems, check, saved, onCheck, onChange }: {
  target: PocTargetSetting; host: PocSourceHost | null; testId: string; problems?: string[];
  check: PocCheckAnswer | null; saved: boolean; onCheck: () => void;
  onChange: (patch: Partial<PocTargetSetting>) => void;
}) {
  const t = useT();
  return (
    <div className="pset-group" data-testid={testId}>
      <h4>{t("config.pocs.build.title")}</h4>
      <span className="help">{t("config.pocs.build.help")}</span>
      {host
        ? <span className="help" data-testid={`${testId}-intro`}>{t(`config.pocs.build.intro.${host}`)}</span>
        : <span className="help" data-testid={`${testId}-unknown-host`}>{t("config.pocs.build.unknownHost")}</span>}
      {host === "azuredevops" && (
        <>
          <span className="help" data-testid={`${testId}-nothing`}>{t("config.pocs.build.azureNothing")}</span>
          <span className="help">{t("config.pocs.build.azureIdentity")}</span>
        </>
      )}
      <TextField label={t("config.pocs.build.agentPool")} info={t("config.pocs.build.agentPool.info")} value={target.agentPool ?? ""} mono
        placeholder="ubuntu-latest" testId={`${testId}-agent-pool`} help={t("config.pocs.build.agentPool.help")}
        onChange={(v) => onChange({ agentPool: v || null })} />
      <PocsFieldNotes testId={`${testId}-agent-pool`} problems={problems} />
      <div className="field" data-testid={`${testId}-check`}>
        <label>
          {t("config.pocs.build.check")} <span className="help">{t("config.pocs.build.check.help")}</span>
        </label>
        <div>
          <PocCheckButton label={t("config.pocs.build.check")} answer={check} disabled={!saved || !target.name.trim()}
            testId={`${testId}-check`} onRun={onCheck} />
        </div>
        {!saved && <span className="help" data-testid={`${testId}-check-save-first`}>{t("config.pocs.bar.saveFirst")}</span>}
        <PocCheckResult answer={check} testId={`${testId}-check`} />
      </div>
      <span className="help">{t("config.pocs.build.wallTime")}</span>
    </div>
  );
}
