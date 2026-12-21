"use client";

import type { PocAudienceSetting, PocSignInSetting } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { PocArea } from "./PocAreaLayout";
import { NumberField, TextField, keep } from "./formFields";

// 2026-12-20-7534a: pocs.sign_in and pocs.audience — how long a PoC viewer stays signed in, and which claim names their email.
// 2026-12-20-7534e: and the privacy notice a maker confirms before a PoC showing a connection's data deploys.

/** The server's defaults (PocSignInConfig, PocAudienceConfig); always sent back like the other pocs blocks. */
export const POC_SIGN_IN_DEFAULTS: PocSignInSetting = { sessionHours: 8 };
export const POC_AUDIENCE_DEFAULTS: PocAudienceSetting = { emailClaim: null, privacyNotice: { en: null, de: null } };

export function PocSignInFields({ signIn, audience, onChange }: {
  signIn: PocSignInSetting;
  audience: PocAudienceSetting;
  onChange: (patch: { signIn?: PocSignInSetting; audience?: PocAudienceSetting }) => void;
}) {
  const t = useT();
  const notice = audience.privacyNotice ?? { en: null, de: null };
  return (
    <PocArea title={t("config.pocs.signIn.title")} testId="setting-pocs-signIn">
      <span className="help">{t("config.pocs.signIn.help")}</span>
      <NumberField label={t("config.pocs.signIn.sessionHours")} value={signIn.sessionHours} testId="setting-pocs-signIn-sessionHours"
        help={t("config.pocs.signIn.sessionHours.help")}
        onChange={(v) => onChange({ signIn: { ...signIn, sessionHours: keep(v, signIn.sessionHours) } })} />
      <TextField label={t("config.pocs.signIn.emailClaim")} value={audience.emailClaim ?? ""} mono testId="setting-pocs-signIn-emailClaim"
        help={t("config.pocs.signIn.emailClaim.help")}
        onChange={(v) => onChange({ audience: { ...audience, emailClaim: v.trim() || null } })} />
      <NoticeField label={t("config.pocs.signIn.privacyNoticeEn")} value={notice.en} testId="setting-pocs-signIn-privacyNotice-en"
        help={t("config.pocs.signIn.privacyNotice.help")}
        onChange={(v) => onChange({ audience: { ...audience, privacyNotice: { ...notice, en: v.trim() ? v : null } } })} />
      <NoticeField label={t("config.pocs.signIn.privacyNoticeDe")} value={notice.de} testId="setting-pocs-signIn-privacyNotice-de"
        onChange={(v) => onChange({ audience: { ...audience, privacyNotice: { ...notice, de: v.trim() ? v : null } } })} />
    </PocArea>
  );
}

function NoticeField({ label, value, help, testId, onChange }: {
  label: string; value: string | null; help?: string; testId: string; onChange: (v: string) => void;
}) {
  return (
    <div className="field">
      <label htmlFor={testId}>
        {label}
        {help && <span className="help">{help}</span>}
      </label>
      <textarea id={testId} rows={4} data-testid={testId} value={value ?? ""} onChange={(e) => onChange(e.target.value)} />
    </div>
  );
}
