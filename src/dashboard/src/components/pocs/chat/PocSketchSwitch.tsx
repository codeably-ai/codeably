"use client";

import { useT } from "@/hooks/useT";

// 2026-12-14-666cc: Sketch | Preview, heading the right pane of Chat a PoC once the conversation holds a sketch.

export function PocSketchSwitch({ count, onSketch, onSketchPick, onPreviewPick }: {
  /** 2026-12-17-c4a2: how many sketches the conversation holds. */
  count: number;
  /** The sketch side is shown. */
  onSketch: boolean;
  onSketchPick: () => void;
  onPreviewPick: () => void;
}) {
  const t = useT();
  return (
    <div className="pcw-switch" role="group" aria-label={t("pocs.chat.pane.label")} data-testid="poc-chat-pane-switch">
      <button type="button" aria-pressed={onSketch} onClick={onSketchPick} data-testid="poc-chat-pane-sketch">
        {t("pocs.chat.pane.sketch", { count })}
      </button>
      <button type="button" aria-pressed={!onSketch} onClick={onPreviewPick} data-testid="poc-chat-pane-preview">
        {t("pocs.chat.pane.preview")}
      </button>
    </div>
  );
}
