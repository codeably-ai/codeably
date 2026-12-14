"use client";

import Link from "next/link";
import { useLanguage, useT } from "@/hooks/useT";
import type { PocOpenChat } from "@/lib/pocChatApi";
import { pocChatResumePath } from "@/lib/pocRevisionPath";
import { PocAppIcon } from "./PocAppIcon";
import { pocDate } from "./pocDate";
import { discardPocChat } from "@/lib/pocChatApi";
import { PocDiscard } from "./PocDiscard";

// 2026-12-10-8f86: a conversation its author left before it shaped a PoC, as a card beside the PoCs — what they asked
// first, when they started, and Continue chat back into it. 2026-12-14-666cm: and Discard, which closes it.

export function PocChatCard({ chat, onDiscarded }: { chat: PocOpenChat; onDiscarded?: () => void }) {
  const t = useT();
  const language = useLanguage();
  const testId = `poc-chat-card-${chat.dialogId}`;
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
        <div className="poc-foot">
          <Link href={pocChatResumePath(chat.dialogId)} className="poc-chat-link" data-testid={`${testId}-continue`}>
            {t("pocs.card.continueChat")}
          </Link>
          {onDiscarded && (
            <PocDiscard question={t("pocs.discard.askChat")} discard={() => discardPocChat(chat.dialogId)} onGone={onDiscarded}
              testId={`${testId}-discard`} className="poc-discard" />
          )}
        </div>
      </div>
    </article>
  );
}
