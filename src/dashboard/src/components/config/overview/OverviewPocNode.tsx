"use client";

import { useT } from "@/hooks/useT";
import type { PlacedInstance } from "./overviewLayout";
import type { OverviewFocus } from "./overviewModel";

// 2026-12-06-6e96b: one PoC hanging from its target — its number, the days it has left, its name, its state and scan.

export interface OverviewPocNodeProps {
  placed: PlacedInstance;
  focus: OverviewFocus | null;
  pinned: boolean;
  onEnter: (id: string) => void;
  onLeave: () => void;
  onPick: (id: string) => void;
}

export function OverviewPocNode({ placed, focus, pinned, onEnter, onLeave, onPick }: OverviewPocNodeProps) {
  const t = useT();
  const { instance } = placed;
  const dim = focus !== null && !focus.instances.has(instance.id);
  const words = [instance.state, instance.scan?.text, instance.days?.text].filter(Boolean).join(", ");
  return (
    <button
      type="button"
      className={`co-node tone-${instance.tone}${dim ? " dim" : ""}${pinned ? " pinned" : ""}`}
      style={{ left: placed.x, top: placed.y, width: placed.w, height: placed.h }}
      aria-pressed={pinned}
      aria-label={t("config.overview.pocLabel", { name: instance.name, words })}
      data-testid={`co-node-${instance.id}`}
      data-dim={dim ? "true" : "false"}
      onMouseEnter={() => onEnter(instance.id)}
      onMouseLeave={onLeave}
      onFocus={() => onEnter(instance.id)}
      onBlur={onLeave}
      onClick={() => onPick(instance.id)}
    >
      <span className="co-node-id">
        <span>#{instance.pocId}</span>
        {instance.days && <span className={`tone-${instance.days.tone}`}>{instance.days.text}</span>}
      </span>
      <span className="co-node-name">{instance.name}</span>
      <span className="co-node-state">
        <span className={`tone-${instance.tone}`}>{instance.state}</span>
        {instance.scan && <span className={`tone-${instance.scan.tone}`}>{instance.scan.text}</span>}
      </span>
    </button>
  );
}
