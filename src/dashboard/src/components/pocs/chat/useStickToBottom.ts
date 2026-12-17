import { useEffect, useRef, type RefObject } from "react";

/** How close to the end still counts as reading the end, in pixels. */
export const STICK_SLACK_PX = 48;

/**
 * 2026-12-17-b7c1: keeps a scrolling element at its end — it opens there, and new content keeps it there while the
 * person reads the end. Scrolling up to read back lets go; scrolling back down holds on again.
 */
export function useStickToBottom<T extends HTMLElement>(): RefObject<T | null> {
  const ref = useRef<T | null>(null);
  useEffect(() => {
    const el = ref.current;
    if (!el) return;
    let stuck = true;
    const toEnd = () => { el.scrollTop = el.scrollHeight; };
    const onScroll = () => { stuck = el.scrollHeight - el.scrollTop - el.clientHeight <= STICK_SLACK_PX; };
    const onGrow = () => { if (stuck) toEnd(); };
    toEnd();
    el.addEventListener("scroll", onScroll, { passive: true });
    // An image that finishes loading grows the transcript without changing its tree.
    el.addEventListener("load", onGrow, true);
    const observer = new MutationObserver(onGrow);
    observer.observe(el, { childList: true, subtree: true, characterData: true });
    return () => {
      observer.disconnect();
      el.removeEventListener("scroll", onScroll);
      el.removeEventListener("load", onGrow, true);
    };
  }, []);
  return ref;
}
