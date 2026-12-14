"use client";

import { useCallback, useEffect, useState } from "react";
import { listOpenPocChats, type PocOpenChat } from "@/lib/pocChatApi";

// 2026-12-10-8f86: the caller's open PoC conversations that have no PoC yet, read once for the PoC list. A read that
// fails leaves the list without them; the PoCs themselves are unaffected. 2026-12-14-666cm: read again after a discard.

export function useOpenPocChats(enabled: boolean): { chats: PocOpenChat[]; reload: () => void } {
  const [chats, setChats] = useState<PocOpenChat[]>([]);
  const [reads, setReads] = useState(0);
  useEffect(() => {
    if (!enabled) return;
    const controller = new AbortController();
    void listOpenPocChats(controller.signal).then(setChats).catch(() => {});
    return () => controller.abort();
  }, [enabled, reads]);
  const reload = useCallback(() => setReads((n) => n + 1), []);
  return { chats, reload };
}
