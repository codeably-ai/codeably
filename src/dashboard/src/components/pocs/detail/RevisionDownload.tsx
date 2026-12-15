"use client";

import { useState } from "react";
import { useT } from "@/hooks/useT";
import { PocArchiveUnavailable, downloadPocRevision } from "@/lib/pocsApi";

// 2026-12-15-1de8d: a revision's ZIP as it was uploaded, saved through a link. When the upload is gone (purged, or a
// revision published from the branch), the server's sentence shows instead, with its source commit's link when it has one.

export function RevisionDownload({ pocId, pocName, revision }: { pocId: number; pocName: string; revision: number }) {
  const t = useT();
  const [busy, setBusy] = useState(false);
  const [why, setWhy] = useState<{ reason: string; commitUrl: string | null } | null>(null);
  const id = `poc-deployment-${revision}-download`;

  async function download() {
    setBusy(true);
    setWhy(null);
    try {
      await downloadPocRevision(pocId, revision, `${pocName}-r${revision}.zip`);
    } catch (err) {
      setWhy(err instanceof PocArchiveUnavailable ? { reason: err.reason, commitUrl: err.commitUrl }
        : { reason: err instanceof Error ? err.message : String(err), commitUrl: null });
    } finally {
      setBusy(false);
    }
  }

  return (
    <>
      <button type="button" className="btn poc-dep-download" disabled={busy} data-testid={id} onClick={() => void download()}>
        {t("pocs.deployments.download")}
      </button>
      {why && (
        <span className="poc-meta poc-dep-download-why" role="status" data-testid={`${id}-why`}>
          {why.reason}
          {why.commitUrl && <>{" "}<a href={why.commitUrl} target="_blank" rel="noreferrer" data-testid={`${id}-commit`}>{t("pocs.deployments.commit")}</a></>}
        </span>
      )}
    </>
  );
}
