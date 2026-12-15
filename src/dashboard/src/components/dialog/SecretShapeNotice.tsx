"use client";

import { useState } from "react";
import { ApiResponseError } from "@/lib/apiResponse";
import { useT } from "@/hooks/useT";
import type { SecretShapeMatch } from "@/lib/secretShapes";

// 2026-12-14-666ce: what the composer shows when a message holds a known secret shape. The message is not sent and the
// text stays. Where the surface passes a store the person may write to, Store as secret moves the matched value there
// under a name (prefilled from the shape) and the text then reads ${NAME}; a failed store keeps the text as it was.
// Without a store, or without the right to write to it, the notice says what to do instead.

/** Where a surface stores a caught value: the PoC's secrets in Chat a PoC, the project's elsewhere. */
export interface ComposerSecretStore {
  /** The project or PoC the value is stored in, as the note names it. */
  owner: string;
  mayStore: boolean;
  /** Who may store it, said when the caller may not; the project wording (secrets.write) when absent. */
  who?: string;
  store: (name: string, value: string) => Promise<unknown>;
}

const NAME = /^[A-Z_][A-Z0-9_]*$/;

export function SecretShapeNotice({ match, text, store, onStored }: {
  match: SecretShapeMatch;
  text: string;
  store?: ComposerSecretStore;
  /** The value is stored under `name`; `value` is what was stored, so an edit made meanwhile is not overwritten. */
  onStored: (name: string, value: string) => void;
}) {
  const t = useT();
  const [name, setName] = useState(match.shape.suggested_name);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const may = store?.mayStore ?? false;

  const save = async () => {
    if (!store) return;
    setBusy(true);
    setError(null);
    try {
      const value = text.slice(match.index, match.index + match.length);
      await store.store(name, value);
      onStored(name, value);
    } catch (thrown: unknown) {
      setError(thrown instanceof ApiResponseError && thrown.reason ? thrown.reason : thrown instanceof Error ? thrown.message : String(thrown));
    } finally {
      setBusy(false);
    }
  };

  return (
    <div role="alert" className="d-upload-note bad d-secret" data-testid="dialog-composer-secret">
      <p>{t("dialog.secret.caught", { label: match.shape.label })}</p>
      {store && may ? (
        <div className="d-secret-store">
          <input className="d-input" value={name} aria-label={t("dialog.secret.name")} data-testid="dialog-composer-secret-name"
            onChange={(event) => setName(event.target.value.trim().toUpperCase())} />
          <button type="button" className="btn primary" disabled={busy || !NAME.test(name)} data-testid="dialog-composer-secret-store"
            onClick={() => void save()}>
            {busy ? t("dialog.secret.storing") : t("dialog.secret.store")}
          </button>
          <p>{t("dialog.secret.note", { owner: store.owner, name })}</p>
        </div>
      ) : (
        <p data-testid="dialog-composer-secret-instead">
          {store ? store.who ?? t("runs.question.secret.who", { project: store.owner }) : t("dialog.secret.instead", { name: match.shape.suggested_name })}
        </p>
      )}
      {error && <p data-testid="dialog-composer-secret-error">{error}</p>}
    </div>
  );
}
