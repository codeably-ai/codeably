"use client";

import { useState } from "react";
import { useT } from "@/hooks/useT";
import { downloadTemplateApp } from "@/lib/pocsApi";

// 2026-12-07-77d3a: Download template app — the app codeably builds PoCs from, so a person building one locally does
// not start from nothing. Every reader of the list may download it; a failed download says why beside the button.

export function PocTemplateDownload({ version }: { version?: string | null }) {
  const t = useT();
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState<string | null>(null);
  const onDownload = async () => {
    setBusy(true);
    setFailed(null);
    try {
      await downloadTemplateApp(version);
    } catch (cause) {
      setFailed(cause instanceof Error ? cause.message : String(cause));
    } finally {
      setBusy(false);
    }
  };
  return (
    <>
      <button
        type="button"
        className="btn poc-template"
        onClick={() => void onDownload()}
        disabled={busy}
        title={version ? t("pocs.template.version", { version }) : undefined}
        data-testid="pocs-template-download"
      >
        {busy ? t("pocs.template.downloading") : t("pocs.template.download")}
      </button>
      {failed && <span className="poc-template-failed" role="alert" data-testid="pocs-template-failed">{t("pocs.template.failed", { reason: failed })}</span>}
    </>
  );
}
