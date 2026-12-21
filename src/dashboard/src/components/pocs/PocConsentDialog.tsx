"use client";

import { useState } from "react";
import { allowPoc, type PocConsentPrompt } from "@/lib/delegatedConnectionsApi";
import { useT } from "@/hooks/useT";

// 2026-12-20-7534d: the consent a PoC needs before its code reads a delegated connection with the person's access. It names
// the PoC and its makers above the operator-approved text, which names the PoC, the connection and the mailbox. Allow
// records the consent (connecting first when needed); Decline records nothing and the sign-in goes on.

export function PocConsentDialog({ prompt, onDone }: { prompt: PocConsentPrompt; onDone: () => void }) {
  const t = useT();
  const [state, setState] = useState<"idle" | "busy">("idle");
  const [error, setError] = useState<string | null>(null);
  const allow = async () => {
    setState("busy");
    setError(null);
    try {
      await allowPoc(prompt.connection, prompt.poc);
      onDone();
    } catch (err) {
      setError((err as { reason?: string | null }).reason ?? (err instanceof Error ? err.message : String(err)));
      setState("idle");
    }
  };
  return (
    <div role="dialog" aria-modal="true" aria-labelledby="poc-consent-title" className="max-w-xl flex flex-col gap-3" data-testid="poc-consent">
      <h1 id="poc-consent-title" className="text-base font-semibold text-[var(--color-ink)]" data-testid="poc-consent-poc">{prompt.title}</h1>
      <p data-testid="poc-consent-makers">{t("pocs.signIn.consent.makers", { makers: prompt.makers.join(", ") })}</p>
      <p data-testid="poc-consent-text">
        {t("pocs.signIn.consent.text", { poc: prompt.title, connection: prompt.connection, mailbox: prompt.mailbox })}
      </p>
      {error && <p role="alert" data-testid="poc-consent-error">{error}</p>}
      <p className="flex gap-2">
        <button type="button" className="btn primary" disabled={state === "busy"} data-testid="poc-consent-allow" onClick={() => void allow()}>
          {t("pocs.signIn.consent.allow")}
        </button>
        <button type="button" className="btn" disabled={state === "busy"} data-testid="poc-consent-decline" onClick={onDone}>
          {t("pocs.signIn.consent.decline")}
        </button>
      </p>
    </div>
  );
}
