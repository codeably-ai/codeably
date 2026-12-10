"use client";

import type { PocTargetSetting } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { PocCheckButton } from "./PocCheckResult";
import type { PocCheckAnswer } from "./usePocTargetChecks";

// 2026-12-10-110b: what a chat-built PoC's preview Application will read — the repository, the chart path, the branch —
// and what codeably refreshes after a commit. Nothing here is typed. What the draft decides alone is shown from the draft:
// argo.repo_url (trimmed, as the server reads it) and the chart folder (<template_path>/preview-chart). The address the
// server falls back to and the branch are known only once the GitOps repo was opened, so they come from Check template's
// answer, which the server computes with the same code that renders the preview (PocPreviewTemplate.Source).

export const PREVIEW_CHART_FOLDER = "preview-chart";

/** <template_path>/preview-chart, the way PocPreviewTemplate.Chart writes it. */
export function previewChartPath(templatePath: string): string {
  return `${templatePath.replace(/\/+$/, "")}/${PREVIEW_CHART_FOLDER}`;
}

export function PocPreviewReadBox({ target, answer, testId, onCheck }: {
  target: PocTargetSetting; answer: PocCheckAnswer | null; testId: string; onCheck: () => void;
}) {
  const t = useT();
  const checked = answer?.status === "done" ? answer.template?.preview ?? null : null;
  const picked = (target.argo?.repoUrl ?? "").trim();
  const connected = !!(target.argo?.url?.trim() && target.argo.tokenSecret?.trim());
  const repo = checked?.repoUrl ?? (picked || null);
  return (
    <div className="pset-readbox" data-testid={testId}>
      <div className="pset-readbox-head">
        <strong>{t("config.pocs.read.title")}</strong>
        <PocCheckButton label={t("config.pocs.read.check")} answer={answer} testId={`${testId}-check`} onRun={onCheck} />
      </div>
      <dl>
        <dt>{t("config.pocs.read.repo")}</dt>
        <dd className={repo ? "mono" : undefined} data-testid={`${testId}-repo`}>{repo ?? t("config.pocs.read.repo.unchecked")}</dd>
        <dt>{t("config.pocs.read.chart")}</dt>
        <dd className="mono" data-testid={`${testId}-chart`}>{checked?.chartPath ?? previewChartPath(target.templatePath)}</dd>
        <dt>{t("config.pocs.read.branch")}</dt>
        <dd className={checked ? "mono" : undefined} data-testid={`${testId}-branch`}>{checked?.branch ?? t("config.pocs.read.branch.unchecked")}</dd>
        <dt>{t("config.pocs.read.refresh")}</dt>
        <dd data-testid={`${testId}-refresh`}>
          {connected ? t("config.pocs.read.refresh.on", { path: target.deployRoot.trim() || "/" }) : t("config.pocs.read.refresh.off")}
        </dd>
      </dl>
      <span className="help">{t("config.pocs.read.note")}</span>
    </div>
  );
}
