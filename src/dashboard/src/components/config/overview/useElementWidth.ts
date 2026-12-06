"use client";

import { useEffect, useState } from "react";

// 2026-12-06-322b: the width an overview view has to draw in — the focus view lays its columns out in it, the map
// scales down to it. 0 until measured (and where nothing can measure, as in a test's DOM). A callback ref, because the
// element appears only once the overview has loaded. A change under WIDTH_SLACK px is ignored: scaling the map changes
// its height, which can bring the page's scrollbar in and out, and that would rescale it again without end.

export const WIDTH_SLACK = 20;

/** The width to draw in after a measurement: the first one, or one that moved by WIDTH_SLACK px or more. */
export function settledWidth(was: number, now: number): number {
  return was > 0 && Math.abs(now - was) < WIDTH_SLACK ? was : now;
}

export function useElementWidth<E extends HTMLElement>(): [(el: E | null) => void, number] {
  const [el, setEl] = useState<E | null>(null);
  const [width, setWidth] = useState(0);
  useEffect(() => {
    if (!el) return;
    setWidth((was) => settledWidth(was, el.clientWidth));
    if (typeof ResizeObserver === "undefined") return;
    const observer = new ResizeObserver(() => setWidth((was) => settledWidth(was, el.clientWidth)));
    observer.observe(el);
    return () => observer.disconnect();
  }, [el]);
  return [setEl, width];
}

/** The scale that fits `natural` into `available`: never above 1, and 1 while unmeasured. */
export function fitScale(natural: number, available: number): number {
  if (available <= 0 || natural <= 0) return 1;
  return Math.min(1, available / natural);
}
