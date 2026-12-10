"use client";

import { useT } from "@/hooks/useT";
import { useCallback, useEffect, useRef, useState, type CSSProperties, type KeyboardEvent, type PointerEvent } from "react";

// 2026-11-19-7c42b: the proposal pane is as wide as the operator drags it. It starts at 40% of the page, stays
// between 320px and 70% of what the conversations' bar leaves, and the width is remembered per browser, as the
// sidebar's collapse is; a double-click on the handle goes back to the start, and the arrow keys move it. The CSS
// clamps the same bounds, so a width saved on a wider screen never squeezes the exchange. Below the two-column
// breakpoint the pane sits under the exchange and the handle hides.
// 2026-12-07-0861: the same handle sizes the conversations' bar at its right edge (edge "bar"), remembered under a
// key of its own. The pane's share is then taken from what the bar actually leaves, not from a fixed 236px.
// 2026-12-10-0bcec: the hook takes its storage key and the handle what lies beside the pane, so Chat a PoC splits its
// conversation and preview with the same handle under a key of its own and no conversations' bar.

const KEY = "codeably.dialog-pane-width";
const BAR_KEY = "codeably.dialog-bar-width";
export const BAR_MIN_PX = 200;
export const BAR_MAX_PX = 480;
export const PANE_MIN_PX = 320;
export const PANE_MAX_SHARE = 0.7;
/** The conversations' bar at its start width and the handle, which the pane's share is not taken from. */
export const PANE_BESIDE_PX = 245;
const KEY_STEP_PX = 32;

/** The width clamped to the pane's bounds within a shell of `shellWidth` pixels. */
export function clampPaneWidth(width: number, shellWidth: number, beside = PANE_BESIDE_PX): number {
  const most = Math.max(PANE_MIN_PX, (shellWidth - beside) * PANE_MAX_SHARE);
  return Math.round(Math.max(PANE_MIN_PX, Math.min(width, most)));
}

/** The handle's own track in the shell's grid. */
const HANDLE_TRACK_PX = PANE_BESIDE_PX - 236;

/** 2026-12-07-0861: what the pane's share is not taken from — the bar as wide as it is now, and the handle; a shell
 *  without the bar (2026-12-10-0bcec) takes `fallback`. */
function besideOf(handle: HTMLElement, fallback: number): number {
  const bar = handle.parentElement?.querySelector(":scope > .dl-bar");
  return bar ? bar.getBoundingClientRect().width + HANDLE_TRACK_PX : fallback;
}

/** 2026-12-07-0861: the bar's width clamped to its bounds. */
export function clampBarWidth(width: number): number {
  return Math.round(Math.max(BAR_MIN_PX, Math.min(width, BAR_MAX_PX)));
}

type WidthChoice = [number | null, (width: number | null, remember?: boolean) => void];

/** The pane width in pixels the operator chose, null for the start share; `remember` keeps it for the next visit.
 *  2026-12-10-0bcec: `key` names where it is kept — Work it out's pane by default. */
export function usePaneWidth(key: string = KEY): WidthChoice {
  return useStoredWidth(key);
}

/** 2026-12-07-0861: the bar width the operator chose, null for the 236px start. */
export function useBarWidth(): WidthChoice {
  return useStoredWidth(BAR_KEY);
}

function useStoredWidth(key: string): WidthChoice {
  const [width, setWidth] = useState<number | null>(null);
  useEffect(() => {
    try {
      const stored = Number(window.localStorage.getItem(key));
      if (stored > 0) setWidth(stored);
    } catch {
      /* starts at the default */
    }
  }, [key]);
  const choose = useCallback((next: number | null, remember = true) => {
    setWidth(next);
    if (!remember) return;
    try {
      if (next === null) window.localStorage.removeItem(key);
      else window.localStorage.setItem(key, String(next));
    } catch {
      /* kept for this page only */
    }
  }, [key]);
  return [width, choose];
}

/** The shell's style carrying the pane width and (2026-12-07-0861) the bar width, read by the grid template. */
export function paneWidthStyle(width: number | null, bar: number | null = null): CSSProperties | undefined {
  if (width === null && bar === null) return undefined;
  return {
    ...(width === null ? {} : { "--dl-pane-w": `${width}px` }),
    ...(bar === null ? {} : { "--dl-bar-w": `${bar}px` }),
  } as CSSProperties;
}

/**
 * The pane's handle sits in the shell between the exchange and the pane, and the pane is what lies right of it. The
 * bar's (2026-12-07-0861) sits inside the bar at its right edge, and the bar is its parent.
 */
export function DialogPaneHandle({
  onResize,
  edge = "pane",
  beside = PANE_BESIDE_PX,
}: {
  onResize: (width: number | null, remember?: boolean) => void;
  edge?: "pane" | "bar";
  /** 2026-12-10-0bcec: what the pane's share is not taken from when the shell has no conversations' bar. */
  beside?: number;
}) {
  const t = useT();
  const dragged = useRef<{ moved: boolean; width: number } | null>(null);
  const shellOf = (handle: HTMLElement) => handle.parentElement?.getBoundingClientRect() ?? null;
  const bar = edge === "bar";
  const widthAt = (handle: HTMLElement, clientX: number) => {
    const box = shellOf(handle);
    if (!box) return null;
    if (bar) return clampBarWidth(clientX - box.left);
    return clampPaneWidth(box.right - clientX, box.width, besideOf(handle, beside));
  };
  // The pane's track — everything right of the handle, its margins included — which is what --dl-pane-w sets; the
  // bar's is the bar itself.
  const paneWidth = (handle: HTMLElement) => {
    const box = shellOf(handle);
    if (bar) return box ? box.width : BAR_MIN_PX;
    return box ? box.right - handle.getBoundingClientRect().right : PANE_MIN_PX;
  };
  const start = (event: PointerEvent<HTMLDivElement>) => {
    event.preventDefault();
    event.currentTarget.setPointerCapture(event.pointerId);
    dragged.current = { moved: false, width: paneWidth(event.currentTarget) };
  };
  const move = (event: PointerEvent<HTMLDivElement>) => {
    if (dragged.current === null) return;
    const width = widthAt(event.currentTarget, event.clientX);
    if (width === null) return;
    dragged.current = { moved: true, width };
    onResize(width, false);
  };
  // Released or lost (a touch cancel, an unmount): the width reached is kept once, not on every move; a click that
  // moved nothing keeps nothing, so the 40% start stays until the operator really drags.
  const end = () => {
    if (dragged.current?.moved) onResize(dragged.current.width, true);
    dragged.current = null;
  };
  const key = (event: KeyboardEvent<HTMLDivElement>) => {
    const left = event.key === "ArrowLeft" ? 1 : event.key === "ArrowRight" ? -1 : 0;
    if (left === 0) return;
    event.preventDefault();
    const handle = event.currentTarget;
    const box = shellOf(handle);
    if (!box) return;
    // Left widens the pane and narrows the bar.
    if (bar) onResize(clampBarWidth(paneWidth(handle) - left * KEY_STEP_PX), true);
    else onResize(clampPaneWidth(paneWidth(handle) + left * KEY_STEP_PX, box.width, besideOf(handle, beside)), true);
  };
  return (
    <div
      role="separator"
      aria-orientation="vertical"
      aria-label={t(bar ? "dialog.bar.resize" : "dialog.pane.resize")}
      title={t("dialog.pane.resizeHint")}
      tabIndex={0}
      className={bar ? "dl-bar-handle" : "dl-pane-handle"}
      data-testid={bar ? "dialog-bar-handle" : "dialog-pane-handle"}
      onPointerDown={start}
      onPointerMove={move}
      onPointerUp={end}
      onLostPointerCapture={end}
      onKeyDown={key}
      onDoubleClick={() => onResize(null, true)}
    />
  );
}
