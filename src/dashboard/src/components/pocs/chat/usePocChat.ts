"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { useT } from "@/hooks/useT";
import { transcriptEntries, type DialogEntry, type TranscriptMock } from "@/hooks/useSpecDialog";
import { removalReason } from "@/hooks/useDialogUploads";
import { withImages } from "@/components/dialog/transcriptImages";
import { refusedNote, storedNote, type UploadNote } from "@/components/dialog/uploadNote";
import type { PickLeftOut } from "@/components/dialog/referenceSelection";
import { ApiResponseError } from "@/lib/apiResponse";
import {
  deletePocChatImage, openPocChat, readPocChat, sendPocChat, uploadPocChatImage, uploadPocChatReferences,
} from "@/lib/pocChatApi";
import type { SpecDialogView } from "@/types/spec-dialog";

// 2026-12-07-77d3g: a PoC conversation as the workspace holds it. It is opened on the PoCs group (the PoC's own, or a new
// one by its first message), read again every few seconds — often while a turn runs, rarely otherwise, since a PoC maker
// has no hub group to be told by — and written by its dialog id. What the person sent shows at once and gives way to
// the transcript once a read holds it. A 409 is the writer claim: someone else writes, and the page reads along.
// 2026-12-10-0bcec: a screenshot or files go into the conversation the moment they are picked, as in Work it out; the
// read that follows puts them in the transcript, and the next turn copies them into the build sandbox.
// 2026-12-11-4f08: the conversation's images and uploads stand among the turns by their moment, as in Work it out, and an
// image is taken out again by the PoC route; a refused removal is said where the upload notes are.
// 2026-12-14-666cc: the builder's sketch versions stand among the turns too, each read through the PoC sketch routes.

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
  /** `accepted`: 2026-12-14-666cc — a sketch acceptance was stored just before, one turn the next read holds ahead of this
   *  message; what was sent stays until a read holds a turn after that one too. */
  send: (text: string, accepted?: boolean) => Promise<void>;
  writeAgain: () => void;
  /** 2026-12-10-0bcec: a screenshot into the conversation; nothing until the conversation is open. */
  attach: (file: File) => Promise<void>;
  /** 2026-12-10-0bcec: files into the conversation, stored as one set. */
  attachSite: (files: File[], leftOut?: PickLeftOut) => Promise<void>;
  /** What the last upload left: its refusal, or what a stored set went without. */
  uploadNote: UploadNote | null;
  /** 2026-12-10-8f86: leaves this conversation for a fresh one, opened by its first message. */
  startNew: () => void;
  /** 2026-12-11-4f08: takes an image out of the conversation, then reads it again. */
  removeImage: (imageId: number) => Promise<void>;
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
  const [uploadNote, setUploadNote] = useState<UploadNote | null>(null);
  const t = useT();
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

  const held = view ? placed(view) : [];
  const turns = view?.session?.transcript.length ?? 0;
  // What was sent stays until a read holds a turn after it.
  useEffect(() => {
    if (said && turns > said.after) setSaid(null);
  }, [said, turns]);

  const waitsForVariable = Boolean(view?.question?.pocVariable);
  const send = useCallback(async (text: string, accepted = false) => {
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
      setSaid({ entry, after: turns + (accepted ? 1 : 0) });
    } catch (thrown) {
      // 2026-12-14-666cd: while a variable question waits, its 409 is "not stored yet" (refused before the claim),
      // so the card stays and the sentence shows; read-along is the writer claim's 409 only.
      if (thrown instanceof ApiResponseError && thrown.status === 409 && !waitsForVariable) setReadAlong(thrown.reason ?? thrown.message);
      else setFailure(reasonOf(thrown));
    } finally {
      setSending(false);
    }
  }, [dialogId, turns, waitsForVariable]);

  const writeAgain = useCallback(() => setReadAlong(null), []);

  const startNew = useCallback(() => {
    setDialogId(null);
    setView(null);
    setSaid(null);
    setReadAlong(null);
    setFailure(null);
    setGone(false);
    setUploadNote(null);
  }, []);

  const attach = useCallback(async (file: File) => {
    if (!dialogId) return;
    setUploadNote(null);
    try {
      await uploadPocChatImage(dialogId, file);
    } catch (thrown) {
      setUploadNote(refusedNote(t, thrown));
      return;
    }
    await read(dialogId);
  }, [dialogId, read, t]);

  const attachSite = useCallback(async (files: File[], leftOut?: PickLeftOut) => {
    if (!dialogId || files.length === 0) return;
    setUploadNote(null);
    try {
      setUploadNote(storedNote(t, await uploadPocChatReferences(dialogId, files), leftOut));
    } catch (thrown) {
      setUploadNote(refusedNote(t, thrown));
      return;
    }
    await read(dialogId);
  }, [dialogId, read, t]);

  const removeImage = useCallback(async (imageId: number) => {
    if (!dialogId) return;
    setUploadNote(null);
    try {
      await deletePocChatImage(dialogId, imageId);
    } catch (thrown) {
      setUploadNote({ tone: "refused", text: removalReason(t, thrown) });
      return;
    }
    await read(dialogId);
  }, [dialogId, read, t]);

  return {
    dialogId, view,
    entries: said ? [...held, said.entry] : held,
    working: sending || said !== null || computing,
    readAlong, failure, gone, send, writeAgain, attach, attachSite, uploadNote, startNew, removeImage,
  };
}

/** The read's turns with its images, uploads and (2026-12-14-666cc) sketch versions placed among them by their moment. */
function placed(view: SpecDialogView): DialogEntry[] {
  const session = view.session;
  const mocks: TranscriptMock[] = session ? (session.mocks ?? []).map((mock) => ({ ...mock, sessionId: session.sessionId })) : [];
  return withImages(transcriptEntries(view), session?.images ?? [], session?.references ?? [], mocks);
}

function reasonOf(thrown: unknown): string {
  return thrown instanceof ApiResponseError ? thrown.reason ?? thrown.message : thrown instanceof Error ? thrown.message : String(thrown);
}
