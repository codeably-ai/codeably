"use client";

import type { PocAudienceSetting, PocSignInSetting } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { PocArea } from "./PocAreaLayout";
import { NumberField, TextField, keep } from "./formFields";

// 2026-12-20-7534a: pocs.sign_in and pocs.audience — how long a PoC viewer stays signed in, and which claim names their email.

/** The server's defaults (PocSignInConfig, PocAudienceConfig); always sent back like the other pocs blocks. */
export const POC_SIGN_IN_DEFAULTS: PocSignInSetting = { sessionHours: 8 };
export const POC_AUDIENCE_DEFAULTS: PocAudienceSetting = { emailClaim: null };

export function PocSignInFields({ signIn, audience, onChange }: {
  signIn: PocSignInSetting;
  audience: PocAudienceSetting;
  onChange: (patch: { signIn?: PocSignInSetting; audience?: PocAudienceSetting }) => void;
}) {
  const t = useT();
  return (
    <PocArea title={t("config.pocs.signIn.title")} testId="setting-pocs-signIn">
      <span className="help">{t("config.pocs.signIn.help")}</span>
      <NumberField label={t("config.pocs.signIn.sessionHours")} value={signIn.sessionHours} testId="setting-pocs-signIn-sessionHours"
        help={t("config.pocs.signIn.sessionHours.help")}
        onChange={(v) => onChange({ signIn: { ...signIn, sessionHours: keep(v, signIn.sessionHours) } })} />
      <TextField label={t("config.pocs.signIn.emailClaim")} value={audience.emailClaim ?? ""} mono testId="setting-pocs-signIn-emailClaim"
        help={t("config.pocs.signIn.emailClaim.help")}
        onChange={(v) => onChange({ audience: { ...audience, emailClaim: v.trim() || null } })} />
    </PocArea>
  );
}
