"use client";

import { useState } from "react";
import { useT } from "@/hooks/useT";

/** 2026-12-21-09b1b: an admin's PowerShell steps, as written, with a copy button. */
export function CopyableSteps({ steps, testId }: { steps: string; testId: string }) {
  const t = useT();
  const [copied, setCopied] = useState(false);
  const copy = async () => {
    await navigator.clipboard.writeText(steps);
    setCopied(true);
  };
  return (
    <div className="flex flex-col gap-1" data-testid={testId}>
      <pre className="mono" style={{ whiteSpace: "pre-wrap" }} data-testid={`${testId}-text`}>{steps}</pre>
      <button type="button" className="btn sm" onClick={() => void copy()} data-testid={`${testId}-copy`}>
        {copied ? t("config.connection.steps.copied") : t("config.connection.steps.copy")}
      </button>
    </div>
  );
}
