"use client";

import { useEffect, useState } from "react";
import { listOpenPocChats, type PocOpenChat } from "@/lib/pocChatApi";

// 2026-12-10-8f86: the caller's open PoC conversations that have no PoC yet, read once for the PoC list. A read that
// fails leaves the list without them; the PoCs themselves are unaffected.

export function useOpenPocChats(enabled: boolean): PocOpenChat[] {
  const [chats, setChats] = useState<PocOpenChat[]>([]);
  useEffect(() => {
    if (!enabled) return;
    const controller = new AbortController();
    void listOpenPocChats(controller.signal).then(setChats).catch(() => {});
    return () => controller.abort();
  }, [enabled]);
  return chats;
}
