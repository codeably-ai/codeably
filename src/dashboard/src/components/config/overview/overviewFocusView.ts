import { orthogonalPath } from "@/components/series/page/seriesOrderLayout";
import type { T } from "@/lib/i18n/translate";
import { referencedSecretNames, secretUses, secretUseWords, type SecretUse } from "../EntityCard";
import type { OverviewAlert } from "./overviewAttention";
import { BODY_PAD, HEAD, ROW, cardHeight } from "./overviewLayout";
import {
  cardIdOf, secretIdOf, secretValueState, type OverviewCard, type OverviewInput, type OverviewInstance, type OverviewKind,
  type OverviewMark, type OverviewModel, type OverviewRow, type OverviewStat, type OverviewTone,
} from "./overviewModel";

// 2026-12-06-322b: the settings overview's focus view — a glance per kind, a list of every object, one object in the
// middle with what uses it on the left and what it uses on the right. Read from overviewModel's cards, relations and
// PoC instances; secrets become objects with every user secretUsers knows. The PoC settings and targets are "PoC setup";
// "PoCs" are the instances, counted as the map's group counts them. Pure: the components word and draw it.

export const FOCUS_KINDS = ["project", "agent", "tracker", "connection", "repo", "poc-setup", "poc", "secret"] as const;
export type FocusKind = (typeof FOCUS_KINDS)[number];

/** More than this many neighbours of one kind stack into one card; this many alike projects stack in the list. */
export const STACK_OVER = 3;
export const ALIKE_FROM = 3;

export interface FocusObject {
  id: string;
  kind: FocusKind;
  kindLabel: string;
  name: string;
  pill: OverviewMark;
  tone: OverviewTone;
  rows: OverviewRow[];
  stats: OverviewStat[] | null;
  href: string;
  /** One line for a neighbour card. */
  sub: string;
}

/** `from` uses `to`; `field` is the label of the row of `from` that names it. */
export interface FocusEdge {
  from: string;
  to: string;
  field: string;
  fromRow: number | null;
}

export interface FocusGraph {
  objects: FocusObject[];
  byId: Map<string, FocusObject>;
  edges: FocusEdge[];
  /** The server returned the secrets section: secrets are objects and have a tile. */
  secrets: boolean;
  /** The PoCs tile: the instances when the server returned the pocs section, else the targets; null without PoC settings. */
  pocs: { count: number; failing: number; toLook: number } | null;
}

const KIND_OF: Record<OverviewKind, FocusKind> = {
  project: "project", agent: "agent", tracker: "tracker", connection: "connection", repo: "repo", "poc-settings": "poc-setup", "poc-target": "poc-setup",
};

const fold = (name: string) => name.trim().toLowerCase();

const GROUP_OF = {
  project: "projects", agent: "agents", tracker: "trackers", connection: "connections", repo: "repos", "poc-setup": "pocSetup", poc: "pocs",
  secret: "secrets",
} as const satisfies Record<FocusKind, string>;

/** A kind's plural title, as the map's group headers word it. */
export const kindTitle = (t: T, kind: FocusKind): string => t(`config.overview.group.${GROUP_OF[kind]}`);

/** "13 projects", "1 tracker". */
export const kindCount = (t: T, kind: FocusKind, count: number): string => t(`config.overview.focus.count.${kind}`, { count });

export const isProblem = (o: { tone: OverviewTone }) => o.tone === "bad" || o.tone === "warn";

const subOf = (rows: OverviewRow[]) => rows.slice(0, 2).map((r) => r.value).join(" · ");

function cardObject(card: OverviewCard): FocusObject {
  return {
    id: card.id, kind: KIND_OF[card.kind], kindLabel: card.kindLabel, name: card.name, pill: card.pill, tone: card.tone,
    rows: card.rows, stats: card.stats, href: card.href, sub: subOf(card.rows),
  };
}

function instanceObject(t: T, i: OverviewInstance, target: string): FocusObject {
  const tone: OverviewTone = i.tone === "bad" ? "bad" : i.days?.tone === "warn" ? "warn" : i.tone;
  const rows: OverviewRow[] = [{ label: t("config.overview.focus.row.state"), value: i.state, ink: i.tone === "bad" ? "bad" : undefined }];
  if (i.scan) rows.push({ label: t("config.overview.row.scan"), value: i.scan.text, ink: i.scan.tone === "bad" ? "bad" : undefined });
  if (i.days) rows.push({ label: t("config.overview.focus.row.left"), value: i.days.text, ink: i.days.tone === "warn" ? "warn" : undefined });
  rows.push({ label: t("config.overview.focus.row.target"), value: target });
  return {
    id: i.id, kind: "poc", kindLabel: t("config.overview.focus.kind.poc"), name: i.name,
    pill: tone === "warn" && i.days ? i.days : { text: i.state, tone }, tone, rows, stats: null, href: `/pocs/${i.pocId}`,
    sub: [i.state, i.scan?.text, i.days?.text].filter(Boolean).join(" · "),
  };
}

/** The objects of the focus view and who uses what: the model's relations, a PoC on its target, a user on its secret. */
export function focusGraph(t: T, model: OverviewModel, { catalog, pocs, view }: OverviewInput): FocusGraph {
  const objects = model.cards.map(cardObject);
  const cardById = new Map(model.cards.map((c) => [c.id, c]));
  const edges: FocusEdge[] = model.relations.map((r) => ({
    from: r.fromCard, to: r.toCard, field: cardById.get(r.fromCard)?.rows[r.fromRow]?.label ?? "", fromRow: r.fromRow,
  }));
  const instances: FocusObject[] = [];
  for (const i of model.instances) {
    const target = cardById.get(i.targetCard);
    if (!target) continue;
    const o = instanceObject(t, i, target.name);
    instances.push(o);
    edges.push({ from: o.id, to: target.id, field: t("config.overview.focus.row.target"), fromRow: o.rows.length - 1 });
  }
  objects.push(...instances);

  const secrets = view?.secrets ?? null;
  if (secrets) {
    const registries = catalog.projects.flatMap((p) => p.registries ?? []);
    const targets = pocs?.targets ?? [];
    const machine = pocs?.machine ?? null;
    // One object per secret name, folded the way the server folds them: the catalog's spelling, else the first seen.
    const spellings = new Map<string, Set<string>>();
    const spell = (name: string) => {
      const key = fold(name);
      if (!spellings.has(key)) spellings.set(key, new Set());
      spellings.get(key)!.add(name.trim());
    };
    for (const s of catalog.secrets) spell(s.id);
    for (const name of referencedSecretNames(catalog, registries, targets, machine)) spell(name);

    for (const [key, names] of spellings) {
      const name = catalog.secrets.find((s) => fold(s.id) === key)?.id ?? [...names][0];
      const seen = new Set<string>();
      const uses = [...names].flatMap((n) => secretUses(catalog, registries, n, targets, machine)).filter((u) => {
        const id = JSON.stringify(u);
        if (seen.has(id)) return false;
        seen.add(id);
        return true;
      });
      const state = secretValueState(secrets, name);
      const tone: OverviewTone = state === "unset" ? "bad" : uses.length === 0 ? "warn" : "ok";
      const words = uses.map((u) => secretUseWords(t, u));
      const usedBy = words.length > 0 ? words.join(", ") : t("config.overview.focus.nothing");
      const o: FocusObject = {
        id: secretIdOf(name), kind: "secret", kindLabel: t("config.overview.focus.kind.secret"), name,
        pill: tone === "bad"
          ? { text: t("config.overview.secret.unset"), tone }
          : tone === "warn"
            ? { text: t("config.overview.focus.secret.unused"), tone }
            : { text: t("config.overview.secret.set"), tone },
        tone,
        rows: [
          state === "set"
            ? { label: t("config.overview.focus.row.value"), value: t("config.overview.secret.set") }
            : { label: t("config.overview.focus.row.value"), value: t("config.overview.secret.unset"), ink: "bad" },
          { label: t("config.overview.focus.row.usedBy"), value: usedBy, ink: words.length > 0 ? undefined : "warn" },
        ],
        stats: null, href: "/config/secrets",
        sub: words.length > 0 ? t("config.overview.focus.usedByNames", { names: usedBy }) : t("config.overview.focus.secret.unused"),
      };
      objects.push(o);
      for (const u of uses) {
        const edge = secretEdge(t, u, key, cardById);
        if (edge) edges.push({ ...edge, to: o.id });
      }
    }
  }

  const tally = (list: FocusObject[]) => ({
    count: list.length, failing: list.filter((o) => o.tone === "bad").length, toLook: list.filter((o) => o.tone === "warn").length,
  });
  const pocTally = !pocs
    ? null
    : view?.pocs
      ? tally(instances)
      : tally(objects.filter((o) => model.cards.some((c) => c.id === o.id && c.kind === "poc-target")));
  return { objects, byId: new Map(objects.map((o) => [o.id, o])), edges, secrets: !!secrets, pocs: pocTally };
}

/** The card a user of a secret is drawn as, and the row of it that names the secret; null for a user without a card. */
function secretEdge(t: T, use: SecretUse, key: string, cards: Map<string, OverviewCard>): Omit<FocusEdge, "to"> | null {
  const keyRowOf = (id: string): Omit<FocusEdge, "to"> | null => {
    const card = cards.get(id);
    if (!card) return null;
    const row = card.rows.findIndex((r) => !!r.secret && fold(r.secret) === key);
    return row >= 0
      ? { from: id, field: card.rows[row].label, fromRow: row }
      : { from: id, field: t("config.overview.row.key"), fromRow: null };
  };
  const plain = (id: string, field: string): Omit<FocusEdge, "to"> | null => (cards.has(id) ? { from: id, field, fromRow: null } : null);
  switch (use.kind) {
    case "agent":
    case "tracker":
    case "connection":
    case "repo":
      return keyRowOf(cardIdOf(use.kind, use.id));
    case "project-machine":
      return plain(cardIdOf("project", use.id), t("config.overview.focus.field.machine"));
    case "poc-machine":
      return plain(cardIdOf("poc-settings", "pocs"), t("config.overview.focus.field.machine"));
    case "poc-target":
      return plain(cardIdOf("poc-target", use.name), t("config.overview.focus.field.token"));
    default:
      return null;
  }
}

export interface GlanceTile {
  kind: FocusKind;
  count: number;
  failing: number;
  toLook: number;
  tone: "bad" | "warn" | "ok";
}

/** One tile per kind: projects always, secrets when their section is present, PoCs when PoCs are set up (counted as the
 *  map counts them), the other kinds when there are any. The PoC setup has no tile of its own: the PoCs tile covers it. */
export function glanceTiles(graph: FocusGraph): GlanceTile[] {
  const toned = (kind: FocusKind, n: { count: number; failing: number; toLook: number }): GlanceTile =>
    ({ kind, ...n, tone: n.failing > 0 ? "bad" : n.toLook > 0 ? "warn" : "ok" });
  return FOCUS_KINDS.flatMap((kind) => {
    if (kind === "poc-setup") return [];
    if (kind === "poc") return graph.pocs ? [toned(kind, graph.pocs)] : [];
    const all = graph.objects.filter((o) => o.kind === kind);
    const shown = kind === "project" || (kind === "secret" ? graph.secrets : all.length > 0);
    if (!shown) return [];
    return [toned(kind, {
      count: all.length, failing: all.filter((o) => o.tone === "bad").length, toLook: all.filter((o) => o.tone === "warn").length,
    })];
  });
}

/** A kind filter (a glance tile) shows its kind; the PoCs tile shows the PoC setup too. */
export const kindShown = (filter: FocusKind | null, kind: FocusKind): boolean =>
  !filter || filter === kind || (filter === "poc" && kind === "poc-setup");

export interface Neighbour {
  object: FocusObject;
  /** The fields of the focused object that name it (uses), or of it that name the focused object (used by). */
  fields: string[];
  /** The row of the focused object the first of them sits on (uses). */
  fromRow: number | null;
}

const kindRank = (k: FocusKind) => FOCUS_KINDS.indexOf(k);

/** One hop each way: who uses the object, and what it uses — each neighbour once, in kind order. */
export function focusNeighbours(graph: FocusGraph, id: string): { usedBy: Neighbour[]; uses: Neighbour[] } {
  const collect = (edges: FocusEdge[], other: (e: FocusEdge) => string, row: (e: FocusEdge) => number | null) => {
    const out = new Map<string, Neighbour>();
    for (const e of edges) {
      const o = graph.byId.get(other(e));
      if (!o || o.id === id) continue;
      const was = out.get(o.id);
      if (was) {
        if (!was.fields.includes(e.field)) was.fields.push(e.field);
      } else out.set(o.id, { object: o, fields: [e.field], fromRow: row(e) });
    }
    return [...out.values()].sort((a, b) => kindRank(a.object.kind) - kindRank(b.object.kind));
  };
  return {
    usedBy: collect(graph.edges.filter((e) => e.to === id), (e) => e.from, () => null),
    uses: collect(graph.edges.filter((e) => e.from === id), (e) => e.to, (e) => e.fromRow),
  };
}

export type ColumnEntry =
  | { type: "one"; neighbour: Neighbour }
  | { type: "stack"; kind: FocusKind; key: string; members: Neighbour[]; open: boolean };

/** More than three neighbours of one kind stack into one entry, unless that stack was opened. */
export function stackColumn(list: Neighbour[], side: "in" | "out", open: ReadonlySet<string>): ColumnEntry[] {
  const out: ColumnEntry[] = [];
  for (const kind of FOCUS_KINDS) {
    const members = list.filter((n) => n.object.kind === kind);
    const key = `${side}:${kind}`;
    // 2026-12-07-2af9: an opened stack keeps its card above its members, and that card folds them again.
    if (members.length > STACK_OVER) out.push({ type: "stack", kind, key, members, open: open.has(key) });
    if (members.length <= STACK_OVER || open.has(key)) out.push(...members.map((neighbour) => ({ type: "one" as const, neighbour })));
  }
  return out;
}

/** Everything upstream of the object — what uses it, what uses that, and on — counted by kind. */
export function focusImpact(graph: FocusGraph, id: string): { kind: FocusKind; count: number }[] {
  const seen = new Set<string>([id]);
  for (const queue = [id]; queue.length > 0;) {
    const at = queue.shift()!;
    for (const e of graph.edges) {
      if (e.to !== at || seen.has(e.from)) continue;
      seen.add(e.from);
      queue.push(e.from);
    }
  }
  seen.delete(id);
  const tally = new Map<FocusKind, number>();
  for (const other of seen) {
    const kind = graph.byId.get(other)?.kind;
    if (kind) tally.set(kind, (tally.get(kind) ?? 0) + 1);
  }
  return FOCUS_KINDS.filter((k) => tally.has(k)).map((kind) => ({ kind, count: tally.get(kind)! }));
}

/** A project's wiring — its agent, its tracker and the connections and repositories of its repos — as a key and the
 *  names it reads as. Two projects with one key say the same thing. */
export function projectSignature(graph: FocusGraph, id: string): { key: string; names: string[] } {
  const uses = focusNeighbours(graph, id).uses.map((n) => n.object);
  const names = (kinds: FocusKind[]) => uses.filter((o) => kinds.includes(o.kind)).map((o) => o.name)
    .sort((a, b) => a.localeCompare(b, undefined, { sensitivity: "base" }));
  const parts = [names(["agent"]), names(["tracker"]), names(["connection"]), names(["repo"])];
  return { key: JSON.stringify(parts), names: parts.map((p) => p.join(", ")).filter(Boolean) };
}

/** The key of the alike stack a project would sit in. */
export const alikeKey = (graph: FocusGraph, projectId: string): string => `alike:${projectSignature(graph, projectId).key}`;

export interface ListFilter {
  query: string;
  needsALook: boolean;
  kind: FocusKind | null;
}

export type ListRow =
  | { type: "object"; object: FocusObject; nested: boolean }
  | { type: "alike"; key: string; names: string[]; members: FocusObject[]; open: boolean; tone: OverviewTone; problems: number };

export interface ListGroup {
  kind: FocusKind;
  count: number;
  rows: ListRow[];
}

/** The list: grouped by kind, filtered by name, need and kind; with no name or need filter, three or more projects with
 *  one wiring stack into one row that opens. */
export function objectList(graph: FocusGraph, filter: ListFilter, open: ReadonlySet<string>): ListGroup[] {
  const q = filter.query.trim().toLowerCase();
  return FOCUS_KINDS.flatMap((kind) => {
    if (!kindShown(filter.kind, kind)) return [];
    const items = graph.objects.filter((o) =>
      o.kind === kind && (!q || o.name.toLowerCase().includes(q)) && (!filter.needsALook || isProblem(o)));
    if (items.length === 0) return [];
    const rows: ListRow[] = [];
    if (kind === "project" && !q && !filter.needsALook) {
      const bySignature = new Map<string, { names: string[]; members: FocusObject[] }>();
      for (const o of items) {
        const sig = projectSignature(graph, o.id);
        const entry = bySignature.get(sig.key) ?? { names: sig.names, members: [] };
        entry.members.push(o);
        bySignature.set(sig.key, entry);
      }
      for (const [sig, { names, members }] of bySignature) {
        if (members.length < ALIKE_FROM) {
          rows.push(...members.map((object) => ({ type: "object" as const, object, nested: false })));
          continue;
        }
        const key = `alike:${sig}`;
        const isOpen = open.has(key);
        const problems = members.filter(isProblem).length;
        const tone: OverviewTone = members.some((m) => m.tone === "bad") ? "bad" : problems > 0 ? "warn" : "ok";
        rows.push({ type: "alike", key, names, members, open: isOpen, tone, problems });
        if (isOpen) rows.push(...members.map((object) => ({ type: "object" as const, object, nested: true })));
      }
    } else rows.push(...items.map((object) => ({ type: "object" as const, object, nested: false })));
    return [{ kind, count: items.length, rows }];
  });
}

/** What the view opens on: the object of the first needs-a-look item, else the first project, else the first object. */
export function defaultFocus(graph: FocusGraph, alerts: OverviewAlert[]): string | null {
  const alert = alerts.find((a) => graph.byId.has(a.focus));
  if (alert) return alert.focus;
  return (graph.objects.find((o) => o.kind === "project") ?? graph.objects[0])?.id ?? null;
}

// --- where the focus view draws it ---
// 2026-12-06-de1f: the canvas is exactly as wide as the panel (up to FOCUS_MAX_W): the columns narrow first, the centre
// card next, and below what three columns need the panel stacks them — used by, the card, uses — so the card is never cut.

export const FOCUS_TOP = 26;
export const NEIGHBOUR_MAX_W = 250;
export const NEIGHBOUR_MIN_W = 160;
/** A neighbour card's three lines (kind 14 px, name 20 px, sub 16 px), their gaps, its padding and borders. */
export const NEIGHBOUR_H = 78;
const NEIGHBOUR_GAP = 12;
export const CENTRE_MAX_W = 320;
export const CENTRE_MIN_W = 240;
/** Room between a column and the centre card for the wires and their labels. */
const GUTTER = 64;
const STACKED_MAX_W = 380;
const COLUMN_HEAD = 26;
export const FOCUS_MAX_W = 1100;
const UNMEASURED_W = 1000;
/** Below this the three columns do not fit and the panel stacks them. */
export const COLUMNS_MIN_W = 2 * NEIGHBOUR_MIN_W + CENTRE_MIN_W + 2 * GUTTER;

export interface PlacedEntry {
  entry: ColumnEntry;
  x: number;
  y: number;
  w: number;
  tone: OverviewTone;
}

export interface FocusWire {
  key: string;
  d: string;
  x2: number;
  y2: number;
  tone: OverviewTone;
  label: { x: number; y: number; text: string } | null;
}

export interface FocusLayout {
  width: number;
  height: number;
  /** The columns did not fit: used by, the card and uses are stacked, without wires. */
  stacked: boolean;
  centre: { x: number; y: number; w: number; h: number };
  heads: { side: "in" | "out"; x: number; y: number; w: number }[];
  left: PlacedEntry[];
  right: PlacedEntry[];
  wires: FocusWire[];
}

export function entryTone(entry: ColumnEntry): OverviewTone {
  if (entry.type === "one") return entry.neighbour.object.tone;
  return entry.members.some((m) => m.object.tone === "bad") ? "bad" : entry.members.some((m) => isProblem(m.object)) ? "warn" : "ok";
}

const entryKey = (entry: ColumnEntry) => (entry.type === "one" ? entry.neighbour.object.id : entry.key);

/** The focused card in the middle, used-by on the left wired into its head, uses on the right wired from the row that
 *  names each — the label on the wire is that row's field. `width` is the panel's; 0 while unmeasured. */
export function focusLayout(focused: FocusObject, left: ColumnEntry[], right: ColumnEntry[], width: number): FocusLayout {
  const w = Math.min(FOCUS_MAX_W, width > 0 ? width : UNMEASURED_W);
  const ch = cardHeight(focused);
  const step = NEIGHBOUR_H + NEIGHBOUR_GAP;

  if (w < COLUMNS_MIN_W) {
    const cw = Math.min(w, STACKED_MAX_W);
    let y = 0;
    const column = (entries: ColumnEntry[]) => entries.map((entry) => {
      const placed = { entry, x: 0, y, w: cw, tone: entryTone(entry) };
      y += step;
      return placed;
    });
    const inHead = { side: "in" as const, x: 0, y, w: cw };
    y += COLUMN_HEAD;
    const l = column(left);
    const centre = { x: 0, y, w: cw, h: ch };
    y += ch + NEIGHBOUR_GAP + 8;
    const outHead = { side: "out" as const, x: 0, y, w: cw };
    y += COLUMN_HEAD;
    const r = column(right);
    return { width: w, height: y + 10, stacked: true, centre, heads: [inHead, outHead], left: l, right: r, wires: [] };
  }

  const spare = w - 2 * GUTTER;
  const cw = Math.max(CENTRE_MIN_W, Math.min(CENTRE_MAX_W, spare - 2 * NEIGHBOUR_MAX_W));
  const nw = Math.min(NEIGHBOUR_MAX_W, Math.floor((spare - cw) / 2));
  const cx = Math.round((w - cw) / 2);
  const rightX = w - nw;
  const place = (entries: ColumnEntry[], x: number) =>
    entries.map((entry, i) => ({ entry, x, y: FOCUS_TOP + i * step, w: nw, tone: entryTone(entry) }));
  const l = place(left, 0);
  const r = place(right, rightX);
  const wired = (p: PlacedEntry) => p.entry.type === "one" || !p.entry.open; // an opened stack's members carry its wires
  const head = FOCUS_TOP + HEAD / 2;
  const rowY = (row: number | null) => (row === null ? head : FOCUS_TOP + HEAD + BODY_PAD + row * ROW + ROW / 2);
  const leftLane = (nw + cx) / 2;
  const rightLane = (cx + cw + rightX) / 2;
  const wires: FocusWire[] = [
    ...l.filter(wired).map((p) => {
      const y1 = p.y + NEIGHBOUR_H / 2;
      return { key: `in:${entryKey(p.entry)}`, d: orthogonalPath(nw, y1, cx, head, leftLane), x2: cx, y2: head, tone: p.tone, label: null };
    }),
    ...r.filter(wired).map((p) => {
      const first = p.entry.type === "one" ? p.entry.neighbour : p.entry.members[0];
      const y2 = p.y + NEIGHBOUR_H / 2;
      const fields = p.entry.type === "one" ? first.fields : [...new Set(p.entry.members.flatMap((m) => m.fields))];
      return {
        key: `out:${entryKey(p.entry)}`, d: orthogonalPath(cx + cw, rowY(first.fromRow), rightX, y2, rightLane), x2: rightX, y2, tone: p.tone,
        label: { x: rightLane, y: y2 - 12, text: fields.join(", ") },
      };
    }),
  ];
  const bottom = (list: PlacedEntry[]) => (list.length > 0 ? list[list.length - 1].y + NEIGHBOUR_H : 0);
  return {
    width: w,
    height: Math.max(FOCUS_TOP + ch, bottom(l), bottom(r)) + 10,
    stacked: false,
    centre: { x: cx, y: FOCUS_TOP, w: cw, h: ch },
    heads: [{ side: "in", x: 0, y: 0, w: nw }, { side: "out", x: rightX, y: 0, w: nw }],
    left: l, right: r, wires,
  };
}
