import { apiFetch, readJson } from "@/lib/apiResponse";

// 2026-12-20-7534a: the one call the PoC sign-in page makes. A PoC's guard sent the viewer here with the PoC, its state and
// where they were; the answer is the PoC's own callback carrying a one-time code, or the server's sentence why not.

export const POC_SIGN_IN_CODE_PATH = "/api/poc-sign-in/code";

export interface PocSignInAsk {
  poc: number;
  state: string;
  return: string;
}

/** The guard's question, read off the page's address; null when a part is missing. */
export function pocSignInAskOf(search: string): PocSignInAsk | null {
  const query = new URLSearchParams(search);
  const poc = Number(query.get("poc"));
  const state = query.get("state");
  const back = query.get("return") ?? "/";
  if (!Number.isSafeInteger(poc) || poc <= 0 || !state) return null;
  return { poc, state, return: back };
}

/** The address to send the viewer to, or throws with the server's refusal. */
export async function requestPocSignInCode(ask: PocSignInAsk): Promise<string> {
  const res = await apiFetch(POC_SIGN_IN_CODE_PATH, {
    method: "POST", body: JSON.stringify(ask), headers: { "Content-Type": "application/json" },
  });
  if (!res.ok) {
    const said = (await res.text().catch(() => "")).trim();
    throw new Error(said || `HTTP ${res.status}`);
  }
  return (await readJson<{ redirect: string }>(res, POC_SIGN_IN_CODE_PATH)).redirect;
}
