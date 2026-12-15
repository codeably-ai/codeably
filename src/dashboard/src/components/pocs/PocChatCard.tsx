"use client";

import Link from "next/link";
import { useState } from "react";
import { useLanguage, useT } from "@/hooks/useT";
import { deletePocChat, type PocOpenChat } from "@/lib/pocChatApi";
import { pocChatResumePath } from "@/lib/pocRevisionPath";
import { PocAppIcon } from "./PocAppIcon";
import { pocDate } from "./pocDate";

// 2026-12-10-8f86: a conversation its author left before it shaped a PoC, as a card beside the PoCs — what they asked
// first, when they started, and Continue chat back into it.
// 2026-12-12-7fb3: Delete asks once in the card's foot and drops the card once the chat is gone; a running turn says so.

export function PocChatCard({ chat, onDeleted }: { chat: PocOpenChat; onDeleted: (dialogId: string) => void }) {
  const t = useT();
  const language = useLanguage();
  const [asking, setAsking] = useState(false);
  const [busy, setBusy] = useState(false);
  const [said, setSaid] = useState<string | null>(null);
  const testId = `poc-chat-card-${chat.dialogId}`;
  const remove = async () => {
    setBusy(true);
    setSaid(null);
    try {
      if ((await deletePocChat(chat.dialogId)) === "deleted") return onDeleted(chat.dialogId); // the card goes with it
      setSaid(t("pocs.chat.deleteRunning"));
    } catch (error) {
      setSaid(t("pocs.chat.deleteFailed", { error: error instanceof Error ? error.message : String(error) }));
    }
    setBusy(false);
  };
  return (
    <article className="poc-card poc-chat-card" data-testid={testId} data-state="chat">
      <div className="poc-pic"><PocAppIcon size={56} /></div>
      <div className="poc-body">
        <h2 className="poc-name">{t("pocs.chat.inProgress")}</h2>
        <p className="poc-chat-first" title={chat.firstMessage} data-testid={`${testId}-first`}>{chat.firstMessage}</p>
        <div className="poc-state">
          <span className="poc-dot run" aria-hidden="true" />
          {t("pocs.chat.startedAt", { date: pocDate(chat.startedAt, language) })}
        </div>
        {asking ? (
          <div className="poc-foot poc-chat-ask" role="group" aria-label={t("pocs.chat.deleteAsk")}>
            <span>{t("pocs.chat.deleteAsk")}</span>
            <span className="poc-chat-ask-acts">
              <button type="button" className="poc-chat-delete" disabled={busy} onClick={() => setAsking(false)}
                data-testid={`${testId}-cancel`}>{t("common.cancel")}</button>
              <button type="button" className="poc-chat-delete danger" disabled={busy} onClick={() => void remove()}
                data-testid={`${testId}-confirm`}>{t("pocs.chat.deleteConfirm")}</button>
            </span>
          </div>
        ) : (
          <div className="poc-foot">
            <Link href={pocChatResumePath(chat.dialogId)} className="poc-chat-link" data-testid={`${testId}-continue`}>
              {t("pocs.card.continueChat")}
            </Link>
            <button type="button" className="poc-chat-delete" onClick={() => setAsking(true)} data-testid={`${testId}-delete`}>
              {t("pocs.chat.delete")}
            </button>
          </div>
        )}
        {said && <p className="poc-meta" role="status" data-testid={`${testId}-said`}>{said}</p>}
      </div>
    </article>
  );
}
