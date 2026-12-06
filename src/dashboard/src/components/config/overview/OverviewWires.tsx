"use client";

import type { OverviewLayout } from "./overviewLayout";
import type { OverviewFocus } from "./overviewModel";

// 2026-12-06-6e96b: the relations under the cards — solid where a stored reference holds them, dashed where they hold by
// name; a small square where a wire leaves, a dot where it arrives. A focused card lights its wires and dims the rest.

export function OverviewWires({ layout, focus }: { layout: OverviewLayout; focus: OverviewFocus | null }) {
  return (
    <svg className="co-wires" width={layout.width} height={layout.height} aria-hidden="true" data-testid="co-wires">
      {layout.spines.map((s) => {
        const on = focus !== null && (focus.instances.has(s.instanceId) && focus.cards.has(s.targetCard));
        const dim = focus !== null && !on;
        return <path key={s.instanceId} className={`co-wire spine${on ? " on" : ""}${dim ? " dim" : ""}`} d={s.d} data-testid={`co-spine-${s.instanceId}`} />;
      })}
      {layout.wires.map((w) => {
        const on = focus?.relations.has(w.relation.id) ?? false;
        const dim = focus !== null && !on;
        const cls = `${w.relation.solid ? "solid" : "dashed"}${on ? " on" : ""}${dim ? " dim" : ""}`;
        return (
          <g key={w.relation.id} className={`co-wire-g ${cls}`} data-testid={`co-wire-${w.relation.id}`} data-solid={w.relation.solid ? "true" : "false"}>
            <path className={`co-wire ${cls}`} d={w.d} />
            <rect className="co-wire-end" x={w.leftward ? w.x1 - 5 : w.x1} y={w.y1 - 2.5} width={5} height={5} />
            <circle className="co-wire-end" cx={w.x2} cy={w.y2} r={3.5} />
          </g>
        );
      })}
    </svg>
  );
}
