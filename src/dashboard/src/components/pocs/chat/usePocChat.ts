"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { transcriptEntries, type DialogEntry } from "@/hooks/useSpecDialog";
import { ApiResponseError } from "@/lib/apiResponse";
import { openPocChat, readPocChat, sendPocChat } from "@/lib/pocChatApi";
import type { SpecDialogView } from "@/types/spec-dialog";

// 2026-12-07-77d3g: a PoC conversation as the workspace holds it. It is opened on the PoCs group (the PoC's own, or a new
// one by its first message), read again every few seconds — often while a turn runs, rarely otherwise, since a PoC maker
// has no hub group to be told by — and written by its dialog id. What the person sent shows at once and gives way to
// the transcript once a read holds it. A 409 is the writer claim: someone else writes, and the page reads along.

export const WORKING_POLL_MS = 3_000;
export const IDLE_POLL_MS = 10_000;

export interface PocChat {
  dialogId: string | null;
  view: SpecDialogView | null;
  entries: DialogEntry[];
  working: boolean;
  /** The writer claim's sentence while someone else writes; null otherwise. */
  readAlong: string | null;
  failure: string | null;
  /** The conversation is not open (any more), or not the caller's. */
  gone: boolean;
  send: (text: string) => Promise<void>;
  writeAgain: () => void;
}

/** `pocId` opens the PoC's own conversation; without it the first message opens a new one (or `dialogId` resumes it). */
export function usePocChat(pocId: number | null, initialDialogId: string | null, onOpened?: (dialogId: string) => void): PocChat {
  const [dialogId, setDialogId] = useState<string | null>(initialDialogId);
  const [view, setView] = useState<SpecDialogView | null>(null);
  const [said, setSaid] = useState<{ entry: DialogEntry; after: number } | null>(null);
  const [sending, setSending] = useState(false);
  const [readAlong, setReadAlong] = useState<string | null>(null);
  const [failure, setFailure] = useState<string | null>(null);
  const [gone, setGone] = useState(false);
  const opened = useRef(onOpened);
  opened.current = onOpened;

  // The PoC's own conversation is opened (or returned) on arrival.
  useEffect(() => {
    if (pocId === null) return;
    const controller = new AbortController();
    void openPocChat(pocId, undefined, controller.signal)
      .then((answer) => setDialogId(answer.dialogId))
      .catch((thrown: unknown) => {
        if (!controller.signal.aborted) setFailure(reasonOf(thrown));
      });
    return () => controller.abort();
  }, [pocId]);

  const read = useCallback(async (id: string) => {
    try {
      const next = await readPocChat(id);
      if (next === null) setGone(true);
      else setView(next);
    } catch (thrown) {
      setFailure(reasonOf(thrown));
    }
  }, []);

  const computing = view?.turn?.computing ?? false;
  useEffect(() => {
    if (!dialogId) return;
    void read(dialogId);
    const timer = setInterval(() => void read(dialogId), computing || said ? WORKING_POLL_MS : IDLE_POLL_MS);
    return () => clearInterval(timer);
  }, [dialogId, computing, said, read]);

  const held = view ? transcriptEntries(view) : [];
  const turns = view?.session?.transcript.length ?? 0;
  // What was sent stays until a read holds a turn after it.
  useEffect(() => {
    if (said && turns > said.after) setSaid(null);
  }, [said, turns]);

  const send = useCallback(async (text: string) => {
    const message = text.trim();
    if (!message) return;
    setFailure(null);
    setSending(true);
    const entry: DialogEntry = { key: `said-${Date.now()}`, kind: "user", text: message, at: new Date().toISOString() };
    try {
      if (dialogId) await sendPocChat(dialogId, message);
      else {
        const answer = await openPocChat(null, message);
        setDialogId(answer.dialogId);
        opened.current?.(answer.dialogId);
      }
      setSaid({ entry, after: turns });
    } catch (thrown) {
      if (thrown instanceof ApiResponseError && thrown.status === 409) setReadAlong(thrown.reason ?? thrown.message);
      else setFailure(reasonOf(thrown));
    } finally {
      setSending(false);
    }
  }, [dialogId, turns]);

  const writeAgain = useCallback(() => setReadAlong(null), []);

  return {
    dialogId, view,
    entries: said ? [...held, said.entry] : held,
    working: sending || said !== null || computing,
    readAlong, failure, gone, send, writeAgain,
  };
}

function reasonOf(thrown: unknown): string {
  return thrown instanceof ApiResponseError ? thrown.reason ?? thrown.message : thrown instanceof Error ? thrown.message : String(thrown);
}
