"use client";

import { useEffect, useRef } from "react";
import { useT } from "@/hooks/useT";
import { PocDetailVariables } from "../detail/PocDetailVariables";

// 2026-12-14-666cd: Chat a PoC's variables and secrets, in a panel over the right pane — the detail page's editor
// (PocDetailVariables) without its cluster card, writing through the same route. Saving restarts an up preview with the
// change; the deployment takes it at its next deploy. Escape and × close it.

export function PocVariablesPanel({ pocId, mayAct, onClose }: { pocId: number; mayAct: boolean; onClose: () => void }) {
  const t = useT();
  const close = useRef<HTMLButtonElement>(null);
  useEffect(() => {
    close.current?.focus();
    const leave = (event: KeyboardEvent) => {
      if (event.key === "Escape") onClose();
    };
    document.addEventListener("keydown", leave);
    return () => document.removeEventListener("keydown", leave);
  }, [onClose]);
  return (
    <div className="pcw-vars" role="dialog" aria-label={t("pocs.chat.variables.title")} data-testid="poc-chat-variables">
      <div className="pcw-vars-head">
        <b>{t("pocs.chat.variables.title")}</b>
        <button ref={close} type="button" className="pcw-icon" aria-label={t("pocs.chat.variables.close")} title={t("pocs.chat.variables.close")}
          onClick={onClose} data-testid="poc-chat-variables-close">
          <svg aria-hidden="true" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"
            strokeLinecap="round" strokeLinejoin="round"><path d="M18 6 6 18" /><path d="m6 6 12 12" /></svg>
        </button>
      </div>
      <div className="pcw-vars-body">
        <p className="pcw-muted">{t("pocs.chat.variables.intro")}</p>
        <PocDetailVariables pocId={pocId} mayAct={mayAct} onSaved={() => {}} />
      </div>
    </div>
  );
}
