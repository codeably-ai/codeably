"use client";

import { useState } from "react";
import { ConfirmDialog, useConfirmDialog } from "@/components/dialog/ConfirmDialog";
import type { PocTargetSetting } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { installPocTarget, type PocTargetInstalled } from "@/lib/pocsApi";
import { pocTargetProgress, type PocTargetArea } from "./pocTargetAreas";
import { checksToRun, type PocTargetChecks } from "./usePocTargetChecks";

// 2026-12-10-110b: the head of a target — how many of its areas are ready and which one is next, with the two actions
// that exist for a target: Install (the saved target's pipeline, template and preview chart, the existing
// poc-target-install) and Check everything (the existing template, build, Argo CD and database checks at once). Install
// and the build check read the SAVED target, so they wait for a save while the draft differs. 2026-12-21-0b32: and Adopt
// chart — the same run with adopt, after a dialog naming the two places it overwrites.

type Install = { status: "idle" } | { status: "running" } | { status: "done"; answer: PocTargetInstalled } | { status: "failed"; message: string };

export function PocTargetStatusBar({ target, index, areas, enabled, saved, checks, testId }: {
  target: PocTargetSetting; index: number; areas: PocTargetArea[]; enabled: boolean; saved: boolean; checks: PocTargetChecks;
  testId: string;
}) {
  const t = useT();
  const [install, setInstall] = useState<Install>({ status: "idle" });
  const progress = pocTargetProgress(t, areas);
  const kinds = checksToRun(target, saved);
  const checking = kinds.some((kind) => checks.answer(kind, index, target)?.status === "running");
  const refusal = checks.refusal(index, target);
  const confirmation = useConfirmDialog();
  const runAdopt = async () => {
    const folder = (target.templatePath || "poc-template").replace(/\/+$/, "");
    const asked = t("config.pocs.bar.adoptQuestion", { chart: `${folder}/chart`, app: `${folder}/app/poc.yaml` });
    if (await confirmation.ask(asked, { confirmLabel: t("config.pocs.bar.adoptConfirm") })) runInstall(true);
  };
  const runInstall = (adopt = false) => {
    setInstall({ status: "running" });
    installPocTarget(target.name, undefined, adopt)
      .then((answer) => setInstall({ status: "done", answer }))
      .catch((err: unknown) => setInstall({ status: "failed", message: err instanceof Error ? err.message : String(err) }));
  };
  const said = !enabled ? t("config.pocs.build.installOff")
    : !saved ? t("config.pocs.bar.saveFirst")
    : install.status === "done" ? install.answer.message
    : install.status === "failed" ? t("config.pocs.build.installFailed", { message: install.message })
    : t("config.pocs.bar.installHelp");
  return (
    <div className="pset-bar" data-testid={testId}>
      <div className="pset-bar-text">
        <span className={`pset-dot ${progress.next ? progress.next.status : "ready"}`} aria-hidden="true" />
        <span data-testid={`${testId}-text`}>{progress.text}</span>
      </div>
      <button type="button" className="pset-btn bright" data-testid={`${testId}-install`}
        disabled={!enabled || !saved || !target.name.trim() || install.status === "running"} onClick={() => runInstall()}>
        {install.status === "running" ? t("config.pocs.build.installing") : t("config.pocs.bar.install")}
      </button>
      <button type="button" className="pset-btn" data-testid={`${testId}-adopt`}
        disabled={!enabled || !saved || !target.name.trim() || install.status === "running"} onClick={() => void runAdopt()}>
        {t("config.pocs.bar.adopt")}
      </button>
      <ConfirmDialog {...confirmation.dialog} />
      <button type="button" className="pset-btn" data-testid={`${testId}-check-all`} disabled={checking}
        onClick={() => kinds.forEach((kind) => checks.run(kind, index, target))}>
        {checking ? t("config.pocs.bar.checking") : t("config.pocs.bar.checkAll")}
      </button>
      <span className="pset-bar-said help" data-testid={`${testId}-said`}>{said}</span>
      {refusal && (
        <span className="pset-bar-said pset-bad" role="alert" data-testid={`${testId}-refused`}>
          {t("config.pocs.bar.refused", { message: refusal })}
        </span>
      )}
    </div>
  );
}
