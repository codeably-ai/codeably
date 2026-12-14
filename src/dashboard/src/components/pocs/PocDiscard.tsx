"use client";

import { useState } from "react";
import { ConfirmDialog, useConfirmDialog } from "@/components/dialog/ConfirmDialog";
import { useT } from "@/hooks/useT";
import { ApiResponseError } from "@/lib/apiResponse";

// 2026-12-14-666cm: Discard for a draft PoC or a chat that has shaped none — one confirm (no typed name; there is no
// undo), then the surface's route; on success the surface drops the card or leaves the chat. A refusal shows its sentence.

export function PocDiscard({ question, discard, onGone, testId, className = "btn", disabled = false }: {
  question: string;
  /** While a turn runs the discard would be refused; the button waits. */
  disabled?: boolean;
  discard: () => Promise<unknown>;
  onGone: () => void;
  testId: string;
  className?: string;
}) {
  const t = useT();
  const confirmation = useConfirmDialog();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const go = async () => {
    if (!(await confirmation.ask(question, { confirmLabel: t("pocs.discard.confirm"), cancelLabel: t("pocs.discard.keep") }))) return;
    setBusy(true);
    setError(null);
    try {
      await discard();
      onGone();
    } catch (thrown: unknown) {
      setError(reasonOf(thrown));
    } finally {
      setBusy(false);
    }
  };
  return (
    <>
      <button type="button" className={className} disabled={busy || disabled} onClick={() => void go()} data-testid={testId}>
        {busy ? t("pocs.discard.discarding") : t("pocs.discard.label")}
      </button>
      {error && <span className="poc-discard-error" role="alert" data-testid={`${testId}-error`}>{error}</span>}
      <ConfirmDialog {...confirmation.dialog} />
    </>
  );
}

function reasonOf(thrown: unknown): string {
  return thrown instanceof ApiResponseError ? thrown.reason ?? thrown.message : thrown instanceof Error ? thrown.message : String(thrown);
}
