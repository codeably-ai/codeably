"use client";

import { useCallback, useEffect, useState } from "react";
import { startAuthSession } from "@/lib/auth/session";
import { getAccessTokenStore } from "@/lib/auth/AccessTokenStore";
import { PocSignInRefusal, pocSignInAskOf, requestPocAccess, requestPocSignInCode, type PocSignInAsk } from "@/lib/pocSignIn/pocSignIn";
import { fetchConsentPrompts, type PocConsentPrompt } from "@/lib/delegatedConnectionsApi";
import { PocConsentDialog } from "@/components/pocs/PocConsentDialog";
import { useT } from "@/hooks/useT";
import type { TextKey } from "@/lib/i18n/translate";

// 2026-12-20-7534a: where a PoC's guard sends a viewer who has no session. It renders outside the dashboard's shell
// (ShellSwitch), so nothing but this page's calls reaches the server: the silent sign-in first, the interactive one
// only when that found no directory session, then the code request and the way back to the PoC.
// 2026-12-20-7534e: a viewer the PoC refuses may ask its makers for access; the answer reads the same whatever became of it.
// 2026-12-20-7534d: before the code, the PoC's delegated connections the viewer has not allowed yet are asked one by one —
// never silently; declining still signs in, and the PoC's reads of that connection then answer "no consent".

type Refused = { sentence: string; poc: number | null };
type Asking = { ask: PocSignInAsk; prompts: PocConsentPrompt[] };

export default function PocSignInPage() {
  const t = useT();
  const [refused, setRefused] = useState<Refused | null>(null);
  const [asking, setAsking] = useState<Asking | null>(null);

  const fail = useCallback((err: unknown) => setRefused({
    sentence: err instanceof Error ? err.message : String(err),
    poc: err instanceof PocSignInRefusal && err.mayRequest ? pocSignInAskOf(window.location.search)?.poc ?? null : null,
  }), []);

  useEffect(() => {
    let live = true;
    void prepare().then(
      (next) => {
        if (!live || next === null) return;
        if (typeof next === "string") setRefused({ sentence: t(next), poc: null });
        else if (next.prompts.length > 0) setAsking(next);
        else void goToPoc(next.ask).catch((err: unknown) => live && fail(err));
      },
      (err: unknown) => live && fail(err),
    );
    return () => {
      live = false;
    };
  }, [t, fail]);

  const answered = () => {
    if (!asking) return;
    if (asking.prompts.length > 1) setAsking({ ...asking, prompts: asking.prompts.slice(1) });
    else {
      setAsking(null);
      void goToPoc(asking.ask).catch(fail);
    }
  };

  return (
    <div className="p-8 text-sm text-[var(--color-ink-mid)]" data-testid="poc-sign-in">
      {asking ? (
        <PocConsentDialog key={asking.prompts[0].connection} prompt={asking.prompts[0]} onDone={answered} />
      ) : refused ? t("pocs.signIn.refused", { refusal: refused.sentence }) : t("pocs.signIn.signingIn")}
      {refused?.poc != null && <RequestAccess poc={refused.poc} />}
    </div>
  );
}

function RequestAccess({ poc }: { poc: number }) {
  const t = useT();
  const [state, setState] = useState<"idle" | "busy" | "sent" | "failed">("idle");
  const ask = async () => {
    setState("busy");
    try {
      await requestPocAccess(poc);
      setState("sent");
    } catch {
      setState("failed");
    }
  };
  if (state === "sent") return <p className="mt-3" role="status" data-testid="poc-sign-in-requested">{t("pocs.signIn.requested")}</p>;
  return (
    <p className="mt-3">
      <button type="button" className="btn" disabled={state === "busy"} data-testid="poc-sign-in-request" onClick={() => void ask()}>
        {t("pocs.signIn.requestAccess")}
      </button>
      {state === "failed" && <span className="ml-2" role="alert">{t("pocs.signIn.requestFailed")}</span>}
    </p>
  );
}

/** Why the viewer stays here, null when they were sent away to sign in, or the consents to ask before the code. */
async function prepare(): Promise<TextKey | Asking | null> {
  const ask = pocSignInAskOf(window.location.search);
  if (!ask) return "pocs.signIn.badLink";
  const session = await startAuthSession();
  if (!session) return "pocs.signIn.noAuthority";
  await session.attempted;
  if (!(await getAccessTokenStore().current())) {
    await session.signIn(`${window.location.pathname}${window.location.search}`);
    return null;
  }
  // The code request says why a PoC is refused; a prompt that cannot be read asks nothing and the read answers "no consent".
  const prompts = await fetchConsentPrompts(ask.poc).catch((err: unknown) => {
    console.debug("the PoC's consent prompts could not be read; signing in without asking", err);
    return [];
  });
  return { ask, prompts };
}

/** Requests the code and leaves for the PoC; a refused request throws the server's sentence. */
async function goToPoc(ask: PocSignInAsk): Promise<void> {
  window.location.assign(await requestPocSignInCode(ask));
}
