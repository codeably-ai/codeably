"use client";

import { useState } from "react";
import { useT } from "@/hooks/useT";
import { addPocViewer, getPocViewerCandidates, type PocAudience, type PocViewerCandidate } from "@/lib/pocAudienceApi";

// 2026-12-20-7534e: a maker lists a viewer — a person picked from those the installation has seen sign in, or anyone by the
// email their sign-in carries.

export function AudienceAdd({ pocId, busy, run, onRefused }: {
  pocId: number; busy: boolean; run: (work: () => Promise<PocAudience>) => Promise<boolean>; onRefused: (err: unknown) => void;
}) {
  const t = useT();
  const [email, setEmail] = useState("");
  const [people, setPeople] = useState<PocViewerCandidate[] | null>(null);
  const [query, setQuery] = useState("");

  const open = async () => {
    try {
      setPeople(await getPocViewerCandidates(pocId));
    } catch (err) {
      onRefused(err);
    }
  };

  const add = async (viewer: { subject: string } | { email: string }) => {
    if (await run(() => addPocViewer(pocId, viewer))) {
      setEmail("");
      setPeople(null);
    }
  };

  const q = query.trim().toLowerCase();
  const shown = (people ?? []).filter((p) => !q || p.name.toLowerCase().includes(q));
  return (
    <div className="poc-picker" data-testid="poc-audience-add">
      <div className="poc-bar">
        <input type="email" value={email} disabled={busy} placeholder={t("pocs.audience.emailPlaceholder")}
          aria-label={t("pocs.audience.email")} data-testid="poc-audience-email" onChange={(e) => setEmail(e.target.value)} />
        <button type="button" className="btn" disabled={busy || !email.trim()} data-testid="poc-audience-add-email"
          onClick={() => void add({ email: email.trim() })}>{t("pocs.audience.addEmail")}</button>
        {people === null && (
          <button type="button" className="btn ghost" disabled={busy} data-testid="poc-audience-pick" onClick={() => void open()}>
            {t("pocs.audience.pick")}
          </button>
        )}
      </div>
      {people !== null && (
        <>
          <input type="search" value={query} placeholder={t("pocs.people.search")} aria-label={t("pocs.people.search")}
            data-testid="poc-audience-search" onChange={(e) => setQuery(e.target.value)} />
          <ul className="poc-picker-list" data-testid="poc-audience-choice">
            {shown.map((p) => (
              <li key={p.subject}>
                <button type="button" className="btn ghost sm" disabled={busy} data-testid={`poc-audience-option-${p.subject}`}
                  onClick={() => void add({ subject: p.subject })}>{p.name}</button>
              </li>
            ))}
            {shown.length === 0 && <li className="poc-picker-none">{t("pocs.people.nobody")}</li>}
          </ul>
          <button type="button" className="btn ghost sm" onClick={() => setPeople(null)}>{t("pocs.people.cancel")}</button>
        </>
      )}
    </div>
  );
}
