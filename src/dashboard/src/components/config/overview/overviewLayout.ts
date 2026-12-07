import { orthogonalPath } from "@/components/series/page/seriesOrderLayout";
import type { OverviewCard, OverviewColumn, OverviewGroup, OverviewInstance, OverviewModel, OverviewRelation } from "./overviewModel";

// 2026-12-06-6e96b: where the settings overview puts everything — three columns (projects | agents, trackers,
// connections, repositories | PoCs), each group stacked under its header, a card as high as its rows. A collapsed card
// is its head, a collapsed group its header, and wires to anything inside end there. Wires run orthogonally: from a
// project's row right to its target, from a PoC card's row left to its target, one vertical lane per target in each
// gutter so references to one object share a run. PoC instances hang below their target on a spine.

export const COLUMNS: Record<OverviewColumn, { x: number; w: number }> = {
  left: { x: 0, w: 330 },
  middle: { x: 450, w: 300 },
  right: { x: 870, w: 310 },
};
export const WIDTH = 1180;
export const HEAD = 54;
export const ROW = 26;
export const BODY_PAD = 4;
const STATS = 48;
const CARD_GAP = 14;
export const GROUP_HEAD = 30;
const GROUP_GAP = 10;
export const GROUP_ANCHOR = 8;
const LANE_START = 18;
const LANE_STEP = 11;
export const NODE_H = 62;
const NODE_GAP = 10;
const NODE_INDENT = 22;
const SPINE = 9;

export interface PlacedGroup {
  group: OverviewGroup;
  x: number;
  y: number;
  w: number;
  collapsed: boolean;
}

export interface PlacedCard {
  card: OverviewCard;
  column: OverviewColumn;
  x: number;
  y: number;
  w: number;
  h: number;
  collapsed: boolean;
  /** Its group is collapsed: the card is not drawn. */
  hidden: boolean;
}

export interface PlacedInstance {
  instance: OverviewInstance;
  x: number;
  y: number;
  w: number;
  h: number;
}

export interface PlacedWire {
  relation: OverviewRelation;
  d: string;
  x1: number;
  y1: number;
  x2: number;
  y2: number;
  /** The lane's x, the vertical run. */
  lane: number;
  /** Right to left (a PoC card's wire). */
  leftward: boolean;
}

export interface PlacedSpine {
  instanceId: string;
  targetCard: string;
  d: string;
}

export interface OverviewLayout {
  groups: PlacedGroup[];
  cards: PlacedCard[];
  instances: PlacedInstance[];
  wires: PlacedWire[];
  spines: PlacedSpine[];
  width: number;
  height: number;
}

export interface OverviewCollapsed {
  cards: ReadonlySet<string>;
  groups: ReadonlySet<string>;
}

const NONE: OverviewCollapsed = { cards: new Set(), groups: new Set() };

/** A card's full height from its row count and stats. */
export function cardHeight(card: Pick<OverviewCard, "rows" | "stats">): number {
  return HEAD + BODY_PAD * 2 + card.rows.length * ROW + (card.stats ? STATS : 0) + BODY_PAD;
}

export function overviewLayout(model: OverviewModel, collapsed: OverviewCollapsed = NONE): OverviewLayout {
  const cardOf = new Map(model.cards.map((c) => [c.id, c]));
  const instancesOf = new Map<string, OverviewInstance[]>();
  for (const i of model.instances) instancesOf.set(i.targetCard, [...(instancesOf.get(i.targetCard) ?? []), i]);

  const colY: Record<OverviewColumn, number> = { left: 0, middle: 0, right: 0 };
  const groups: PlacedGroup[] = [];
  const cards: PlacedCard[] = [];
  const instances: PlacedInstance[] = [];
  for (const group of model.groups) {
    const col = COLUMNS[group.column];
    const groupCollapsed = collapsed.groups.has(group.id);
    groups.push({ group, x: col.x, y: colY[group.column], w: col.w, collapsed: groupCollapsed });
    const groupY = colY[group.column];
    colY[group.column] += GROUP_HEAD;
    for (const id of group.cards) {
      const card = cardOf.get(id);
      if (!card) continue;
      const cardCollapsed = collapsed.cards.has(id);
      if (groupCollapsed) {
        cards.push({ card, column: group.column, x: col.x, y: groupY, w: col.w, h: 0, collapsed: cardCollapsed, hidden: true });
        continue;
      }
      const h = cardCollapsed ? HEAD : cardHeight(card);
      cards.push({ card, column: group.column, x: col.x, y: colY[group.column], w: col.w, h, collapsed: cardCollapsed, hidden: false });
      colY[group.column] += h + CARD_GAP;
      for (const instance of instancesOf.get(id) ?? []) {
        instances.push({ instance, x: col.x + NODE_INDENT, y: colY[group.column] - CARD_GAP + 12, w: col.w - NODE_INDENT, h: NODE_H });
        colY[group.column] += NODE_H + NODE_GAP;
      }
    }
    colY[group.column] += GROUP_GAP;
  }

  const placed = new Map(cards.map((c) => [c.card.id, c]));
  /** Where a row of a card sits: its row, the head of a collapsed card, the header of a collapsed group. */
  const anchorY = (p: PlacedCard, row: number | null): number => {
    if (p.hidden) return p.y + GROUP_ANCHOR;
    if (p.collapsed || row === null) return p.y + HEAD / 2;
    return p.y + HEAD + BODY_PAD + row * ROW + ROW / 2;
  };

  const ends = model.relations.flatMap((relation) => {
    const from = placed.get(relation.fromCard);
    const to = placed.get(relation.toCard);
    if (!from || !to || from.column === "middle") return [];
    return [{ relation, from, to, y1: anchorY(from, relation.fromRow), y2: anchorY(to, relation.toRow) }];
  });
  // One lane per target in each gutter, handed out top to bottom by where the target sits.
  const lanes = { left: new Map<string, number>(), right: new Map<string, number>() };
  const targetKey = (e: (typeof ends)[number]) => `${e.to.card.id}@${e.y2}`;
  for (const e of [...ends].sort((a, b) => a.y2 - b.y2)) {
    const side = e.from.column === "left" ? lanes.left : lanes.right;
    if (!side.has(targetKey(e))) side.set(targetKey(e), side.size);
  }
  // Every target keeps its own lane: past what fits at the usual step, the lanes close up to fill the gutter.
  const gutter = COLUMNS.middle.x - (COLUMNS.left.x + COLUMNS.left.w) - 2 * LANE_START;
  const stepOf = (count: number) => (count > 1 ? Math.min(LANE_STEP, gutter / (count - 1)) : LANE_STEP);
  const step = { left: stepOf(lanes.left.size), right: stepOf(lanes.right.size) };
  const wires: PlacedWire[] = ends.map((e) => {
    const leftward = e.from.column === "right";
    const index = (leftward ? lanes.right : lanes.left).get(targetKey(e)) ?? 0;
    const x1 = leftward ? e.from.x : e.from.x + e.from.w;
    const x2 = leftward ? e.to.x + e.to.w : e.to.x;
    const lane = leftward
      ? COLUMNS.right.x - LANE_START - index * step.right
      : COLUMNS.left.x + COLUMNS.left.w + LANE_START + index * step.left;
    return { relation: e.relation, d: orthogonalPath(x1, e.y1, x2, e.y2, lane), x1, y1: e.y1, x2, y2: e.y2, lane, leftward };
  });

  // The spine leaves the target's left edge just above its bottom (hidden under the card) and turns into each node.
  const spines: PlacedSpine[] = instances.flatMap((n) => {
    const target = placed.get(n.instance.targetCard);
    if (!target || target.hidden) return [];
    const x0 = target.x;
    const y0 = target.y + target.h - 8;
    return [{ instanceId: n.instance.id, targetCard: target.card.id, d: orthogonalPath(x0, y0, n.x, n.y + n.h / 2, x0 + SPINE) }];
  });

  const height = Math.max(colY.left, colY.middle, colY.right) + 10;
  return { groups, cards, instances, wires, spines, width: WIDTH, height };
}
