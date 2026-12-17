"use client";

import { useEffect, useState } from "react";
import { Check, Copy } from "lucide-react";
import { useT } from "@/hooks/useT";
import type { TextKey } from "@/lib/i18n/translate";
import type { RunAct } from "./actRefusal";

// 2026-11-23-c81ed: deleting a PoC asks for its name first; the server checks the name it is sent against the PoC's.
// 2026-12-01-7adec: name is the TITLE the header shows (the key only for a PoC without one) — never the technical key.
// 2026-12-02-765fb: one dialog per act, each with its own confirmation — delete deletes the deployment, remove the PoC.
// 2026-12-02-7754: `waits` holds only the confirmation while another act or run is under way; Cancel stays.
// 2026-12-16-4915: the title can be copied beside the label, so it need not be typed by hand; a browser without a
// clipboard (an insecure origin) leaves the button saying so, and the title can still be typed.

export type DeleteAct = "delete" | "remove";

const WORDS: Record<DeleteAct, { title: TextKey; help: TextKey; confirm: TextKey }> = {
  delete: { title: "pocs.detail.delete.title", help: "pocs.detail.delete.help", confirm: "pocs.detail.delete.confirm" },
  remove: { title: "pocs.detail.remove.title", help: "pocs.detail.remove.help", confirm: "pocs.detail.remove.confirm" },
};

export function DeleteDialog({ act = "delete", name, busy, waits = false, onAct, onClose }: {
  act?: DeleteAct; name: string; busy: boolean; waits?: boolean; onAct: RunAct; onClose: () => void;
}) {
  const t = useT();
  const [typed, setTyped] = useState("");
  const [copied, setCopied] = useState<"yes" | "no" | null>(null);
  useEffect(() => {
    if (copied === null) return;
    const timer = setTimeout(() => setCopied(null), 2000);
    return () => clearTimeout(timer);
  }, [copied]);
  const copy = async () => {
    try {
      await navigator.clipboard.writeText(name);
      setCopied("yes");
    } catch {
      setCopied("no");
    }
  };
  const id = `poc-${act}-name`;
  const words = WORDS[act];
  const submit = async () => {
    if (await onAct(act, { confirmName: typed })) onClose();
  };
  return (
    <section className="poc-box poc-delete" role="dialog" aria-modal="false" aria-labelledby={`poc-${act}-title`}
      data-testid="poc-detail-delete-dialog" data-act={act}>
      <h2 id={`poc-${act}-title`}>{t(words.title, { name })}</h2>
      <p>{t(words.help)}</p>
      <div className="poc-delete-label">
        <label className="poc-meta" htmlFor={id}>{t("pocs.detail.delete.label", { name })}</label>
        <button type="button" className="btn sm poc-copy" data-testid="poc-detail-delete-copy" onClick={() => void copy()}>
          {copied === "yes" ? <Check size={13} aria-hidden="true" /> : <Copy size={13} aria-hidden="true" />}
          <span role="status">{t(copied === "yes" ? "pocs.detail.delete.copied" : copied === "no" ? "pocs.detail.delete.notCopied" : "pocs.detail.delete.copy")}</span>
        </button>
      </div>
      <div className="poc-field">
        <input id={id} type="text" className="mono" value={typed} spellCheck={false} autoComplete="off"
          data-testid="poc-detail-delete-name" onChange={(e) => setTyped(e.target.value)} />
      </div>
      <div className="poc-bar">
        <button type="button" className="btn danger" disabled={busy || waits || typed.trim() !== name.trim()} data-testid="poc-detail-delete-confirm"
          onClick={() => void submit()}>
          {t(words.confirm)}
        </button>
        <button type="button" className="btn" disabled={busy} data-testid="poc-detail-delete-cancel" onClick={onClose}>
          {t("pocs.detail.delete.cancel")}
        </button>
      </div>
    </section>
  );
}
