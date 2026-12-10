"use client";

import { useEffect, useState } from "react";
import type { PocTemplateSetting } from "@/lib/configApi";
import {
  deleteInstallationTemplate, fetchInstallationTemplates, uploadInstallationTemplate, type PocTemplateVersion,
} from "@/lib/pocsApi";
import { useT } from "@/hooks/useT";
import { PocArea } from "./PocAreaLayout";
import { CheckField } from "./formFields";

// 2026-12-09-06d8: the installation's own PoC template. An admin uploads a ZIP (the server holds it to the PoC import
// checks, a root Dockerfile among them); every upload is a new version and the newest is offered on the PoCs page.
// Uploads and deletes take effect at once, unlike the rest of the form. The switch (pocs.template.offer_codeably) is saved
// with the form and only shown once a version exists, because without one codeably's template is always offered.

/** The server's default (PocTemplateConfig); always sent back like the other pocs blocks. */
export const POC_TEMPLATE_DEFAULTS: PocTemplateSetting = { offerCodeably: true };

export function PocAppTemplateFields({ template, onChange }: {
  template: PocTemplateSetting; onChange: (template: PocTemplateSetting) => void;
}) {
  const t = useT();
  const [versions, setVersions] = useState<PocTemplateVersion[] | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    fetchInstallationTemplates(controller.signal)
      .then(setVersions)
      .catch((cause: Error) => { if (cause.name !== "AbortError") setError(cause.message); });
    return () => controller.abort();
  }, []);

  const act = async (work: () => Promise<void>) => {
    setBusy(true);
    setError(null);
    try {
      await work();
      setVersions(await fetchInstallationTemplates());
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : String(cause));
    } finally {
      setBusy(false);
    }
  };

  const onFile = (file: File | undefined) => { if (file) void act(async () => { await uploadInstallationTemplate(file); }); };

  return (
    <PocArea title={t("config.pocs.appTemplate.title")} testId="setting-pocs-app-template">
      <span className="help">{t("config.pocs.appTemplate.help")}</span>
      <div className="picks">
        <label className="pick" aria-disabled={busy}>
          {busy ? t("config.pocs.appTemplate.uploading") : t("config.pocs.appTemplate.upload")}
          <input type="file" accept=".zip,application/zip" className="sr-only" disabled={busy}
            onChange={(e) => { onFile(e.target.files?.[0]); e.target.value = ""; }} data-testid="setting-pocs-app-template-file" />
        </label>
      </div>
      {error && <div className="dsh-body" role="alert" style={{ color: "var(--bad)" }} data-testid="setting-pocs-app-template-error">{error}</div>}
      {versions && versions.length === 0 && (
        <span className="help" data-testid="setting-pocs-app-template-none">{t("config.pocs.appTemplate.none")}</span>
      )}
      {versions && versions.length > 0 && (
        <>
          <ul className="flex flex-col gap-1" data-testid="setting-pocs-app-template-versions">
            {versions.map((version, i) => (
              <li key={version.id} className="dsh-body" data-testid={`setting-pocs-app-template-version-${version.id}`}>
                <span className="mono">{version.fileName}</span>
                {" · "}{new Date(version.at).toLocaleString()}
                {" · "}{Math.max(1, Math.round(version.bytes / 1024))} KB
                {i === 0 && <> · <strong>{t("config.pocs.appTemplate.offered")}</strong></>}{" "}
                <button type="button" className="btn" disabled={busy}
                  onClick={() => void act(() => deleteInstallationTemplate(version.id))}
                  data-testid={`setting-pocs-app-template-delete-${version.id}`}>
                  {t("config.pocs.appTemplate.delete")}
                </button>
              </li>
            ))}
          </ul>
          <CheckField label={t("config.pocs.appTemplate.offerCodeably")} value={template.offerCodeably}
            help={t("config.pocs.appTemplate.offerCodeably.help")} testId="setting-pocs-app-template-offer-codeably"
            onChange={(v) => onChange({ ...template, offerCodeably: v })} />
        </>
      )}
    </PocArea>
  );
}
