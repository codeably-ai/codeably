"use client";

import type { PocChatSetting } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { PocArea } from "./PocAreaLayout";
import { NumberField, keep } from "./formFields";

// 2026-12-07-77d3f: pocs.chat — one person writes in a PoC conversation at a time; their claim lapses after this idle time.

/** The server's defaults (PocChatConfig); always sent back like the other pocs blocks. */
export const POC_CHAT_DEFAULTS: PocChatSetting = { claimIdleSeconds: 300 };

export function PocChatFields({ chat, onChange }: { chat: PocChatSetting; onChange: (chat: PocChatSetting) => void }) {
  const t = useT();
  return (
    <PocArea title={t("config.pocs.chat.title")} testId="setting-pocs-chat">
      <span className="help">{t("config.pocs.chat.help")}</span>
      <NumberField label={t("config.pocs.chat.claimIdleSeconds")} value={chat.claimIdleSeconds} testId="setting-pocs-chat-claimIdleSeconds"
        help={t("config.pocs.chat.claimIdleSeconds.help")}
        onChange={(v) => onChange({ ...chat, claimIdleSeconds: keep(v, chat.claimIdleSeconds) })} />
    </PocArea>
  );
}
