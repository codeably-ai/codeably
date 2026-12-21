"use client";

import { useEffect, useState } from "react";
import { startAuthSession } from "@/lib/auth/session";
import { getAccessTokenStore } from "@/lib/auth/AccessTokenStore";
import { pocSignInAskOf, requestPocSignInCode } from "@/lib/pocSignIn/pocSignIn";
import { useT } from "@/hooks/useT";
import type { TextKey } from "@/lib/i18n/translate";

// 2026-12-20-7534a: where a PoC's guard sends a viewer who has no session. It renders outside the dashboard's shell
// (ShellSwitch), so nothing but this page's one call reaches the server: the silent sign-in first, the interactive one
// only when that found no directory session, then the code request and the way back to the PoC.

export default function PocSignInPage() {
  const t = useT();
  const [refusal, setRefusal] = useState<string | null>(null);

  useEffect(() => {
    let live = true;
    void signInAndReturn().then(
      (said) => live && said && setRefusal(t(said)),
      (err: unknown) => live && setRefusal(err instanceof Error ? err.message : String(err)),
    );
    return () => {
      live = false;
    };
  }, [t]);

  return (
    <div className="p-8 text-sm text-[var(--color-ink-mid)]" data-testid="poc-sign-in">
      {refusal ? t("pocs.signIn.refused", { refusal }) : t("pocs.signIn.signingIn")}
    </div>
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
