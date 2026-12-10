"use client";

import { useT } from "@/hooks/useT";
import type { PocCheckAnswer } from "./usePocTargetChecks";

// 2026-12-10-110b: one check's answer inside its area, as the server said it — a DraftCheckReport's steps (stopping at the
// first failure) or Check template's checklist and filled files. A refusal is said once on the status bar, not here.

export function PocCheckButton({ label, answer, disabled, testId, onRun }: {
  label: string; answer: PocCheckAnswer | null; disabled?: boolean; testId: string; onRun: () => void;
}) {
  const t = useT();
  const running = answer?.status === "running";
  return (
    <button type="button" className="pset-btn" disabled={disabled || running} onClick={onRun} data-testid={`${testId}-run`}>
      {running ? t("config.draftCheck.running") : label}
    </button>
  );
}

export function PocCheckResult({ answer, testId }: { answer: PocCheckAnswer | null; testId: string }) {
  const t = useT();
  if (!answer || answer.status === "running" || answer.status === "refused") return null;
  if (answer.status === "failed") {
    return <p className="pset-bad" role="alert" data-testid={`${testId}-error`}>{t("config.pocs.check.failed", { message: answer.message })}</p>;
  }
  if (answer.steps) {
    return (
      <ol className="pset-check" data-testid={`${testId}-steps`}>
        {answer.steps.steps.map((step) => (
          <li key={step.key} data-testid={`${testId}-step-${step.key}`} data-ok={step.ok} className={step.ok ? undefined : "pset-bad"}>
            <span aria-label={step.ok ? t("config.draftCheck.passed") : t("config.draftCheck.failed")}>{step.ok ? "✓" : "✗"}</span>{" "}
            <strong>{step.label}</strong> — {step.detail}
          </li>
        ))}
      </ol>
    );
  }
  const report = answer.template;
  if (!report) return null;
  return (
    <>
      <ul className="pset-check" data-testid={`${testId}-items`}>
        {report.items.map((item) => (
          <li key={item.key} data-testid={`${testId}-item-${item.key}`} data-ok={item.ok} className={item.ok ? undefined : "pset-warn"}>
            <span aria-label={item.ok ? t("config.draftCheck.passed") : t("config.pocs.template.warning")}>{item.ok ? "✓" : "⚠"}</span>{" "}
            {item.sentence}
          </li>
        ))}
      </ul>
      {report.files.map((file) => (
        <details key={file.name} className="pset-file" data-testid={`${testId}-file-${file.name}`}>
          <summary className="mono">{file.name}</summary>
          <pre className="mono">{file.text}</pre>
        </details>
      ))}
    </>
  );
}
