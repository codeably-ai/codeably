"use client";

import { useEffect, useRef, useState } from "react";
import { useT } from "@/hooks/useT";
import { downloadInstallationTemplate, downloadTemplateApp, type PocTemplateVersion } from "@/lib/pocsApi";

// 2026-12-07-77d3a: Download template app — the app codeably builds PoCs from, so a person building one locally does
// not start from nothing. Every reader of the list may download it; a failed download says why beside the button.
// 2026-12-09-06d8: an installation may upload its own template. One template on offer is a button as before; two are a
// small menu, codeably's entry saying that Chat a PoC works with it. codeably's is not offered when the admin turned it off.

export function PocTemplateDownload({ version, installation }: {
  /** codeably's template version; null when it is not offered (absent reads as offered, as before 2026-12-09-06d8). */
  version?: string | null;
  /** The installation's uploaded template, when there is one. */
  installation?: PocTemplateVersion | null;
}) {
  const t = useT();
  const [busy, setBusy] = useState(false);
  const [open, setOpen] = useState(false);
  const [failed, setFailed] = useState<string | null>(null);
  const box = useRef<HTMLSpanElement>(null);

  useEffect(() => {
    if (!open) return;
    const away = (event: MouseEvent) => { if (!box.current?.contains(event.target as Node)) setOpen(false); };
    document.addEventListener("mousedown", away);
    return () => document.removeEventListener("mousedown", away);
  }, [open]);

  const download = async (work: () => Promise<void>) => {
    setOpen(false);
    setBusy(true);
    setFailed(null);
    try {
      await work();
    } catch (cause) {
      setFailed(cause instanceof Error ? cause.message : String(cause));
    } finally {
      setBusy(false);
    }
  };
  const codeably = () => download(() => downloadTemplateApp(version));
  const ours = (template: PocTemplateVersion) => () => download(() => downloadInstallationTemplate(template.fileName));
  const failure = failed && (
    <span className="poc-template-failed" role="alert" data-testid="pocs-template-failed">{t("pocs.template.failed", { reason: failed })}</span>
  );
  const label = busy ? t("pocs.template.downloading") : t("pocs.template.download");

  const offersCodeably = version !== null;
  if (!installation) {
    if (!offersCodeably) return null;
    return (
      <>
        <button type="button" className="btn poc-template" onClick={() => void codeably()} disabled={busy}
          title={version ? t("pocs.template.version", { version }) : undefined} data-testid="pocs-template-download">
          {label}
        </button>
        {failure}
      </>
    );
  }
  if (!offersCodeably) {
    return (
      <>
        <button type="button" className="btn poc-template" onClick={() => void ours(installation)()} disabled={busy}
          title={installation.fileName} data-testid="pocs-template-download">
          {label}
        </button>
        {failure}
      </>
    );
  }
  return (
    <>
      <span className="poc-template poc-template-box" ref={box}
        onKeyDown={(event) => { if (event.key === "Escape") setOpen(false); }}>
        <button type="button" className="btn" onClick={() => setOpen(!open)} disabled={busy}
          aria-haspopup="menu" aria-expanded={open} data-testid="pocs-template-download">
          {label} ▾
        </button>
        {open && (
          <div className="poc-template-menu" role="menu" data-testid="pocs-template-menu">
            <button type="button" role="menuitem" className="poc-template-item" onClick={() => void codeably()}
              data-testid="pocs-template-codeably">
              <span>{t("pocs.template.codeably", { version: version ?? "" })}</span>
              <small>{t("pocs.template.codeablyNote")}</small>
            </button>
            <button type="button" role="menuitem" className="poc-template-item" onClick={() => void ours(installation)()}
              data-testid="pocs-template-installation">
              <span>{installation.fileName}</span>
              <small>{t("pocs.template.installationNote", { date: new Date(installation.at).toLocaleDateString() })}</small>
            </button>
          </div>
        )}
      </span>
      {failure}
    </>
  );
}
