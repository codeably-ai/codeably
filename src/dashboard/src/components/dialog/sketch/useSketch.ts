"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import type { SpecDialogMock } from "@/types/spec-dialog";
import { newestSketch, sketchName, type SketchSlot } from "./sketchKeys";

// 2026-12-14-666ca: which sketch the right-side slot shows, or null for Details. A version written after the
// conversation was opened on this page opens the panel on it — the person asked for it — while the versions the first
// read of a conversation already held wait for the head chip or a transcript card. Another conversation starts over.

export interface SketchShown {
  /** 2026-12-17-c4a2: "all" is the gallery of the conversation's sketches. */
  shown: SketchSlot | null;
  show: (slot: SketchSlot) => void;
  close: () => void;
}

export function useSketch(conversation: string | null, mocks: ReadonlyArray<SpecDialogMock>): SketchShown {
  // The conversation rides with the shown sketch, so a switch never draws the old one against the new conversation.
  const [held, setHeld] = useState<{ conversation: string | null; ref: SketchSlot } | null>(null);
  const known = useRef<{ conversation: string | null; names: Set<string> }>({ conversation: null, names: new Set() });
  const names = mocks.map(sketchName).join(" ");

  useEffect(() => {
    const seen = known.current;
    if (seen.conversation !== conversation) {
      known.current = { conversation, names: new Set(mocks.map(sketchName)) };
      setHeld(null);
      return;
    }
    const written = mocks.filter((mock) => !seen.names.has(sketchName(mock)));
    for (const mock of written) seen.names.add(sketchName(mock));
    const newest = newestSketch(written);
    if (newest) setHeld({ conversation, ref: newest });
    // `names` stands for the mocks: a read hands a new array with the same versions on every reply.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [conversation, names]);

  const latest = useRef(conversation);
  latest.current = conversation;
  const show = useCallback((ref: SketchSlot) => setHeld({ conversation: latest.current, ref }), []);
  const close = useCallback(() => setHeld(null), []);
  return { shown: held && held.conversation === conversation ? held.ref : null, show, close };
}
