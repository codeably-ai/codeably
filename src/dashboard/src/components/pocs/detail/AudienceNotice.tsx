"use client";

import { useDateLocale, useLanguage, useT } from "@/hooks/useT";
import { confirmPocPrivacy, type PocAudience } from "@/lib/pocAudienceApi";

// 2026-12-20-7534e: the frames a PoC's technical connections set, and the privacy notice a maker confirms before a PoC
// showing their data deploys. The confirmation covers exactly the notice shown: its token goes back with it.

export function AudienceNotice({ pocId, audience, busy, run }: {
  pocId: number; audience: PocAudience; busy: boolean; run: (work: () => Promise<PocAudience>) => Promise<boolean>;
}) {
  const t = useT();
  const language = useLanguage();
  const locale = useDateLocale();
  const { notice, connections } = audience;
  if (!notice.needed) return <p className="poc-meta" data-testid="poc-audience-no-connection">{t("pocs.audience.noConnection")}</p>;
  return (
    <div data-testid="poc-audience-notice">
      <h3>{t("pocs.audience.connections")}</h3>
      <ul className="poc-people-list">
        {connections.map((c) => (
          <li key={c.name}>
            <span>{c.name}</span>
            <span className="poc-meta">
              {c.maxPeople != null ? t("pocs.audience.maxPeople", { max: c.maxPeople }) : t("pocs.audience.noMax")}
              {c.note ? ` · ${c.note}` : ""}
            </span>
          </li>
        ))}
      </ul>
      <h3>{t("pocs.audience.notice")}</h3>
      <p data-testid="poc-audience-notice-text">{language === "de" ? notice.de : notice.en}</p>
      {notice.confirmedBy && notice.confirmedAt && (
        <p className="poc-meta" data-testid="poc-audience-confirmed">
          {t("pocs.audience.confirmedBy", {
            name: notice.confirmedBy,
            date: new Date(notice.confirmedAt).toLocaleString(locale),
          })}
        </p>
      )}
      {notice.refusal ? (
        <>
          <p className="poc-refusal" data-testid="poc-audience-stale">{notice.refusal}</p>
          <button type="button" className="btn primary" disabled={busy} data-testid="poc-audience-confirm"
            onClick={() => void run(() => confirmPocPrivacy(pocId, notice.token))}>{t("pocs.audience.confirm")}</button>
        </>
      ) : (
        <p className="poc-meta" data-testid="poc-audience-current">{t("pocs.audience.current")}</p>
      )}
    </div>
  );
}
