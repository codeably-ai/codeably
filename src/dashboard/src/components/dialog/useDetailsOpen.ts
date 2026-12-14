"use client";

import { useCallback, useEffect, useRef, useState } from "react";

// 2026-12-14-666cg: whether Details — the pane beside the exchange — is open. The person's choice is kept per browser
// under codeably.dialog-details, absent meaning open. A conversation that filed nothing and runs no series starts
// collapsed whatever is stored, since there is nothing beside it to read; a toggle there is stored all the same. A new
// filing that arrives while the conversation is open, or an upload chip in the transcript, opens it, so the outcome the
// conversation produced is not hidden behind the strip.

export const DETAILS_KEY = "codeably.dialog-details";

export interface DetailsOpen {
  open: boolean;
  /** Whether the last change came from the person's own toggle, so the control that appears takes the focus. */
  toggled: boolean;
  toggle: () => void;
  /** Opens Details for this conversation without storing it — something the person should see arrived. */
  reveal: () => void;
}

function readStored(): boolean {
  try {
    return window.localStorage.getItem(DETAILS_KEY) !== "closed";
  } catch {
    return true;
  }
}

function store(open: boolean) {
  try {
    window.localStorage.setItem(DETAILS_KEY, open ? "open" : "closed");
  } catch {
    /* kept for this page only */
  }
}

/**
 * @param hasWork whether the conversation filed a ticket or runs a series.
 * @param conversation the open conversation's session id; a change starts the choice over.
 * @param nudge what the conversation filed; a new value while the same conversation stays open reveals Details.
 */
export function useDetailsOpen(hasWork: boolean, conversation: string | null, nudge: unknown): DetailsOpen {
  const [stored, setStored] = useState(true);
  useEffect(() => setStored(readStored()), []);
  // The choice made in this conversation — a toggle or a reveal — over the rule; null until one is made.
  const [choice, setChoice] = useState<boolean | null>(null);
  const [toggled, setToggled] = useState(false);
  const seen = useRef<{ conversation: string | null; nudge: unknown }>({ conversation, nudge });
  useEffect(() => {
    const held = seen.current;
    seen.current = { conversation, nudge };
    if (held.conversation !== conversation) {
      setChoice(null);
      setToggled(false);
      return;
    }
    if (nudge != null && nudge !== held.nudge) {
      setChoice(true);
      setToggled(false);
    }
  }, [conversation, nudge]);
  const open = choice ?? (hasWork ? stored : false);
  const toggle = useCallback(() => {
    const next = !open;
    setChoice(next);
    setToggled(true);
    setStored(next);
    store(next);
  }, [open]);
  const reveal = useCallback(() => {
    setChoice(true);
    setToggled(false);
  }, []);
  return { open, toggled, toggle, reveal };
}

/** ⌘. or Ctrl+. toggles Details while `enabled`. */
export function useDetailsShortcut(enabled: boolean, toggle: () => void) {
  const latest = useRef(toggle);
  latest.current = toggle;
  useEffect(() => {
    if (!enabled) return;
    const onKey = (event: KeyboardEvent) => {
      if (!(event.metaKey || event.ctrlKey) || event.key !== "." || event.defaultPrevented) return;
      // A modal on top owns the keyboard.
      if (document.querySelector("dialog[open]")) return;
      event.preventDefault();
      latest.current();
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [enabled]);
}
