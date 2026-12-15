"use client";

import { useCallback, useEffect, useState } from "react";
import { listOpenPocChats, type PocOpenChat } from "@/lib/pocChatApi";

// 2026-12-10-8f86: the caller's open PoC conversations that have no PoC yet, read once for the PoC list. A read that
// fails leaves the list without them; the PoCs themselves are unaffected.
// 2026-12-12-7fb3: remove drops a chat its card deleted, so the list and Chat a PoC no longer offer it.

export function useOpenPocChats(enabled: boolean): { chats: PocOpenChat[]; remove: (dialogId: string) => void } {
  const [chats, setChats] = useState<PocOpenChat[]>([]);
  useEffect(() => {
    if (!enabled) return;
    const controller = new AbortController();
    void listOpenPocChats(controller.signal).then(setChats).catch(() => {});
    return () => controller.abort();
  }, [enabled]);
  const remove = useCallback((dialogId: string) => setChats((now) => now.filter((chat) => chat.dialogId !== dialogId)), []);
  return { chats, remove };
}
