"use client";

import { useEffect, useState } from "react";
import { useDateLocale, useT } from "@/hooks/useT";
import { getPocAudience, removePocViewer, settlePocAccessRequest, type PocAudience } from "@/lib/pocAudienceApi";
import { actRefusal } from "./actRefusal";
import { AudienceAdd } from "./AudienceAdd";
import { AudienceNotice } from "./AudienceNotice";

// 2026-12-20-7534e: who views a named-mode PoC besides its makers. A maker lists people (picked from those the installation
// has seen sign in, or by email), answers access requests, sees the frames its technical connections set and confirms the
// privacy notice before a PoC showing their data deploys. A removed viewer keeps the app's own pages until their session
// ends; its data stops at once.

export function AudiencePanel({ pocId }: { pocId: number }) {
  const t = useT();
  const locale = useDateLocale();
  const [audience, setAudience] = useState<PocAudience | null>(null);
  const [busy, setBusy] = useState(false);
  const [refusal, setRefusal] = useState<string | null>(null);

  useEffect(() => {
    const abort = new AbortController();
    getPocAudience(pocId, abort.signal).then(setAudience, (err: unknown) => !abort.signal.aborted && setRefusal(actRefusal(t, err)));
    return () => abort.abort();
  }, [pocId, t]);

  const run = async (work: () => Promise<PocAudience>) => {
    setBusy(true);
    setRefusal(null);
    try {
      setAudience(await work());
      return true;
    } catch (err) {
      setRefusal(actRefusal(t, err));
      return false;
    } finally {
      setBusy(false);
    }
  };

  return (
    <section className="poc-box poc-people" data-testid="poc-audience">
      <h2>{t("pocs.audience.title")}</h2>
      {audience && (
        <>
          <p className="poc-meta" data-testid="poc-audience-session-note">{t("pocs.audience.removedNote", { hours: audience.sessionHours })}</p>
          <ul className="poc-people-list" data-testid="poc-audience-viewers">
            {audience.viewers.map((v) => (
              <li key={v.id} data-testid={`poc-audience-viewer-${v.id}`}>
                <span>{v.name}{!v.pinned && <span className="poc-meta"> {t("pocs.audience.notSignedInYet")}</span>}</span>
                <button type="button" className="btn ghost sm" disabled={busy} data-testid={`poc-audience-remove-${v.id}`}
                  aria-label={t("pocs.audience.removeNamed", { name: v.name })} onClick={() => void run(() => removePocViewer(pocId, v.id))}>
                  {t("pocs.people.remove")}
                </button>
              </li>
            ))}
          </ul>
          {audience.viewers.length === 0 && <p className="poc-meta">{t("pocs.audience.none")}</p>}
          <AudienceAdd pocId={pocId} busy={busy} run={run} onRefused={(err) => setRefusal(actRefusal(t, err))} />
          {audience.requests.length > 0 && (
            <>
              <h3>{t("pocs.audience.requests")}</h3>
              <ul className="poc-people-list" data-testid="poc-audience-requests">
                {audience.requests.map((r) => (
                  <li key={r.id} data-testid={`poc-audience-request-${r.id}`}>
                    <span>{r.name}{r.email && r.email !== r.name && <span className="poc-meta"> {r.email}</span>}
                      <span className="poc-meta"> {new Date(r.at).toLocaleString(locale)}</span></span>
                    <span className="poc-bar">
                      <button type="button" className="btn sm" disabled={busy} data-testid={`poc-audience-accept-${r.id}`}
                        onClick={() => void run(() => settlePocAccessRequest(pocId, r.id, "accept"))}>{t("pocs.audience.accept")}</button>
                      <button type="button" className="btn ghost sm" disabled={busy} data-testid={`poc-audience-decline-${r.id}`}
                        onClick={() => void run(() => settlePocAccessRequest(pocId, r.id, "decline"))}>{t("pocs.audience.decline")}</button>
                    </span>
                  </li>
                ))}
              </ul>
            </>
          )}
          <AudienceNotice pocId={pocId} audience={audience} busy={busy} run={run} />
        </>
      )}
      {refusal && <p className="poc-refusal" role="alert" data-testid="poc-audience-refusal">{refusal}</p>}
    </section>
  );
}
