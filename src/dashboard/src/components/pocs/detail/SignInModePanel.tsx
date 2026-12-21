"use client";

import { useState } from "react";
import { useT } from "@/hooks/useT";
import type { TextKey } from "@/lib/i18n/translate";
import { putPocSignInMode, type PocGuardState, type PocSignInMode } from "@/lib/pocsApi";
import { actRefusal } from "./actRefusal";

// 2026-12-20-7534a: who may open the PoC. Everyone in the company, only the named people, or anyone with the link —
// public is for pocs.admin alone, and a change to or from it queues an apply run because the guard is rendered anew.

const MODES: { mode: PocSignInMode; label: TextKey; help: TextKey }[] = [
  { mode: "tenant", label: "pocs.signInMode.tenant", help: "pocs.signInMode.tenant.help" },
  { mode: "named", label: "pocs.signInMode.named", help: "pocs.signInMode.named.help" },
  { mode: "public", label: "pocs.signInMode.public", help: "pocs.signInMode.public.help" },
];

// 2026-12-21-0b32: and whether its guard was rendered and seen (Pocs.GuardState); a public PoC needs none.
const GUARD: Record<PocGuardState, TextKey> = {
  none: "pocs.guardState.none", rendered: "pocs.guardState.rendered", verified: "pocs.guardState.verified", missing: "pocs.guardState.missing",
};

export function SignInModePanel({ pocId, mode, mayChange, maySetPublic, guardState, onChanged }: {
  pocId: number; mode: PocSignInMode; mayChange: boolean; maySetPublic: boolean; guardState?: PocGuardState; onChanged: () => void;
}) {
  const t = useT();
  const [current, setCurrent] = useState(mode);
  const [busy, setBusy] = useState(false);
  const [said, setSaid] = useState<string | null>(null);

  const choose = async (next: PocSignInMode) => {
    setBusy(true);
    setSaid(null);
    try {
      const answer = await putPocSignInMode(pocId, next);
      setCurrent(answer.mode);
      setSaid(answer.note ?? (answer.runId ? t("pocs.signInMode.applyQueued") : null));
      onChanged();
    } catch (err) {
      setSaid(actRefusal(t, err));
    } finally {
      setBusy(false);
    }
  };

  const locked = (m: PocSignInMode) => !mayChange || busy || ((m === "public" || current === "public") && !maySetPublic);
  return (
    <section className="poc-box" data-testid="poc-sign-in-mode">
      <h2>{t("pocs.signInMode.title")}</h2>
      <div role="radiogroup" aria-label={t("pocs.signInMode.title")}>
        {MODES.map(({ mode: m, label, help }) => (
          <label key={m} className="poc-sign-in-mode-option">
            <input type="radio" name={`poc-${pocId}-sign-in-mode`} value={m} checked={current === m} disabled={locked(m)}
              data-testid={`poc-sign-in-mode-${m}`} onChange={() => void choose(m)} />
            <span>{t(label)}</span>
            <span className="poc-meta">{t(help)}</span>
          </label>
        ))}
      </div>
      {current !== "public" && guardState && (
        <p className="poc-meta" data-testid="poc-guard-state" data-state={guardState}>
          <span className={`poc-badge ${guardState === "verified" ? "ok" : guardState === "rendered" ? "run" : "bad"}`}>{t(GUARD[guardState])}</span>
        </p>
      )}
      {said && <p className="poc-meta" role="status" data-testid="poc-sign-in-mode-said">{said}</p>}
    </section>
  );
}
