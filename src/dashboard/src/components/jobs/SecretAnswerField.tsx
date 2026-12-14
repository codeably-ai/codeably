"use client";

import { useState } from "react";
import { ApiResponseError } from "@/lib/apiResponse";
import { putProjectSecrets } from "@/lib/configApi";
import { useLacksPermission } from "@/hooks/useLacksPermission";
import { useT } from "@/hooks/useT";

// 2026-11-30-9f35d: the answer to a question that asks for a project secret. The value goes to the project's secrets
// route (a project-secrets run) and is cleared at once; only once it is stored is the question answered, with "set",
// which the server replaces by its fixed text. A failed store answers nothing and shows the route's sentence. Without
// secrets.write in the project the card says who stores it and offers no field.
// 2026-12-14-666cd: one field for every store. A surface passes where the value goes (`store`), whether the caller may
// store it (`mayStore`) and its own words (`wording`); the project defaults keep 9f35d's route, check and sentences. A
// plain value (`secret` false) is typed in a text field.

/** What the field says, in the surface's own words. */
export interface SecretAnswerWording {
  label: string;
  note: string;
  who: string;
  /** What the empty field says after the label; "the value, not shown again" when absent. */
  placeholder?: string;
}

export function SecretAnswerField({ project = "", secretName, onStored, store, mayStore, wording, secret = true }: {
  /** The project whose secrets the default store writes, and whose secrets.write it checks. */
  project?: string;
  secretName: string;
  /** Sends the question's answer once the value is stored. */
  onStored: () => Promise<void> | void;
  /** Where the value is stored; the project's secrets when absent. */
  store?: (value: string) => Promise<unknown>;
  /** Whether the caller may store it; secrets.write in the project when absent. */
  mayStore?: boolean;
  wording?: SecretAnswerWording;
  /** A secret is typed blind; a plain value is shown. */
  secret?: boolean;
}) {
  const t = useT();
  const lacks = useLacksPermission("secrets.write", project);
  const [value, setValue] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const words = wording ?? {
    label: t("runs.question.secret.label", { name: secretName }),
    note: t("runs.question.secret.note", { project }),
    who: t("runs.question.secret.who", { project }),
  };
  if (mayStore === undefined ? lacks : !mayStore) return <div className="qm" data-testid="secret-answer-who">{words.who}</div>;

  const save = async () => {
    const sent = value;
    setValue("");
    setBusy(true);
    setError(null);
    try {
      await (store ? store(sent) : putProjectSecrets(project, { set: [{ name: secretName, value: sent }] }));
      await onStored();
    } catch (err: unknown) {
      setError(err instanceof ApiResponseError && err.reason ? err.reason : err instanceof Error ? err.message : String(err));
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="n-answer" style={{ marginTop: 12, flexWrap: "wrap" }} data-testid="secret-answer">
      <input type={secret ? "password" : "text"} autoComplete={secret ? "new-password" : "off"} value={value}
        onChange={(e) => setValue(e.target.value)}
        aria-label={words.label}
        placeholder={`${words.label} — ${words.placeholder ?? t("runs.question.secret.placeholder")}`}
        data-testid="secret-answer-input" />
      <button type="button" className="btn primary" disabled={busy || value === ""} data-testid="secret-answer-store"
        onClick={() => void save()}>
        {busy ? t("runs.question.secret.storing") : t("runs.question.secret.store")}
      </button>
      <div className="qm" style={{ flexBasis: "100%" }}>{words.note}</div>
      {error && <div className="qm" role="alert" style={{ color: "var(--bad)", flexBasis: "100%" }} data-testid="secret-answer-error">{error}</div>}
    </div>
  );
}
