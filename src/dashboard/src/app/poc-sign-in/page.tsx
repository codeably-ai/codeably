"use client";

import { useEffect, useState } from "react";
import { startAuthSession } from "@/lib/auth/session";
import { getAccessTokenStore } from "@/lib/auth/AccessTokenStore";
import { PocSignInRefusal, pocSignInAskOf, requestPocAccess, requestPocSignInCode } from "@/lib/pocSignIn/pocSignIn";
import { useT } from "@/hooks/useT";
import type { TextKey } from "@/lib/i18n/translate";

// 2026-12-20-7534a: where a PoC's guard sends a viewer who has no session. It renders outside the dashboard's shell
// (ShellSwitch), so nothing but this page's one call reaches the server: the silent sign-in first, the interactive one
// only when that found no directory session, then the code request and the way back to the PoC.
// 2026-12-20-7534e: a viewer the PoC refuses may ask its makers for access; the answer reads the same whatever became of it.

type Refused = { sentence: string; poc: number | null };

export default function PocSignInPage() {
  const t = useT();
  const [refused, setRefused] = useState<Refused | null>(null);

  useEffect(() => {
    let live = true;
    void signInAndReturn().then(
      (said) => live && said && setRefused({ sentence: t(said), poc: null }),
      (err: unknown) => live && setRefused({
        sentence: err instanceof Error ? err.message : String(err),
        poc: err instanceof PocSignInRefusal && err.mayRequest ? pocSignInAskOf(window.location.search)?.poc ?? null : null,
      }),
    );
    return () => {
      live = false;
    };
  }, [t]);

  return (
    <div className="p-8 text-sm text-[var(--color-ink-mid)]" data-testid="poc-sign-in">
      {refused ? t("pocs.signIn.refused", { refusal: refused.sentence }) : t("pocs.signIn.signingIn")}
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

/** Returns why the viewer stays here; navigates away otherwise. A refused code request throws the server's sentence. */
async function signInAndReturn(): Promise<TextKey | null> {
  const ask = pocSignInAskOf(window.location.search);
  if (!ask) return "pocs.signIn.badLink";
  const session = await startAuthSession();
  if (!session) return "pocs.signIn.noAuthority";
  await session.attempted;
  if (!(await getAccessTokenStore().current())) {
    await session.signIn(`${window.location.pathname}${window.location.search}`);
    return null;
  }
  window.location.assign(await requestPocSignInCode(ask));
  return null;
}
