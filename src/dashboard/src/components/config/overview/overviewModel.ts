import type { PocsSetting, PocTargetSetting, StudioAgent, StudioConnection, StudioProject, StudioRepo, StudioTracker } from "@/lib/configApi";
import type { ConfigOverviewView, ProjectActivityFact } from "@/lib/configOverviewApi";
import type { T } from "@/lib/i18n/translate";
import { POC_STATES } from "@/components/pocs/pocStates";
import { ago } from "@/components/tickets/ticketFormat";
import type { ConfigCatalog } from "../useConfigCatalog";
import { resolveRepoRef, resolves } from "../integrity";
import { effectiveEntry, resolvePrice } from "../agent/modelCatalog";
import { secretUsers } from "../EntityCard";

// 2026-12-06-6e96b: the settings overview's content — one card per configured object with the facts that steer it, the
// PoC instances hanging from their target, and the relations between cards. A relation is drawn from the catalog by
// name; it is solid when a stored reference of the server matches it. Pure: the layout places it, the page draws it.

export type OverviewTone = "ok" | "warn" | "bad" | "idle" | "run" | "person";
export type OverviewKind = "project" | "agent" | "tracker" | "connection" | "repo" | "poc-settings" | "poc-target";
export type OverviewGroupId = "projects" | "agents" | "trackers" | "connections" | "repos" | "pocs";
export type OverviewColumn = "left" | "middle" | "right";

export interface OverviewMark {
  text: string;
  tone: OverviewTone;
}

export interface OverviewRow {
  label: string;
  value: string;
  /** Other cards point at this row (a connection's repository); the repository ref. */
  port?: string;
  /** The secret a Key row names (2026-12-06-322b: the focus view makes it an object). */
  secret?: string;
  ink?: OverviewTone;
  strong?: boolean;
  mark?: OverviewMark;
  bar?: { fraction: number; tone: OverviewTone };
}

export interface OverviewStat {
  value: string;
  label: string;
  tone?: OverviewTone;
}

export interface OverviewCard {
  id: string;
  kind: OverviewKind;
  group: OverviewGroupId;
  kindLabel: string;
  name: string;
  pill: OverviewMark;
  tone: OverviewTone;
  rows: OverviewRow[];
  stats: OverviewStat[] | null;
  /** Its catalog page. */
  href: string;
}

export interface OverviewInstance {
  id: string;
  pocId: number;
  targetCard: string;
  name: string;
  state: string;
  tone: OverviewTone;
  scan: OverviewMark | null;
  days: OverviewMark | null;
}

export interface OverviewRelation {
  id: string;
  fromCard: string;
  fromRow: number;
  toCard: string;
  /** The target row (a connection's repository), or null for the card itself. */
  toRow: number | null;
  /** A stored reference of the server matches it; otherwise it holds by name. */
  solid: boolean;
}

export interface OverviewGroup {
  id: OverviewGroupId;
  column: OverviewColumn;
  title: string;
  count: number;
  cards: string[];
}

export interface OverviewFooter {
  secrets: number;
  unusedSecrets: string[];
  mcpServers: string[];
  designSources: string[];
}

export interface OverviewModel {
  groups: OverviewGroup[];
  cards: OverviewCard[];
  instances: OverviewInstance[];
  relations: OverviewRelation[];
  footer: OverviewFooter;
}

export interface OverviewInput {
  catalog: ConfigCatalog;
  pocs: PocsSetting | null;
  view: ConfigOverviewView | null;
}

/** The server's config doc type keys a relation is matched on (ConfigDocTypes). */
const DOC_TYPE: Record<"agent" | "tracker" | "connection" | "repo" | "project" | "pocs", string> = {
  agent: "agent",
  tracker: "tracker",
  connection: "connection",
  repo: "repo",
  project: "project",
  pocs: "pocs",
};

const POCS_SINGLETON = "default";

export const cardIdOf = (kind: OverviewKind, id: string): string => `${kind}:${id}`;
export const instanceIdOf = (pocId: number): string => `poc:${pocId}`;
/** A secret's object id: the server folds secret names ignoring case, so the id does too. */
export const secretIdOf = (name: string): string => `secret:${name.trim().toLowerCase()}`;

/** 2026-12-06-322b: whether a secret has a value, from the server's secrets section — one answer for a card's Key row
 *  and for the secret itself. A secret the section does not list has no value; no section, nothing is known (null). */
export function secretValueState(secrets: ConfigOverviewView["secrets"] | undefined, name: string): "set" | "unset" | null {
  if (!secrets) return null;
  return secrets.find((s) => same(s.name, name))?.set ? "set" : "unset";
}

const same = (a: string | null | undefined, b: string | null | undefined) =>
  !!a && !!b && a.trim().toLowerCase() === b.trim().toLowerCase();

const platformOf = (value: string) => value.toLowerCase().replace(/[^a-z]/g, "");

interface Pending {
  fromCard: string;
  fromRow: number;
  toCard: string;
  port: string | null;
  ref: { fromType: string; fromId: string; toType: string; toId: string };
}

/** The cards, instances and relations of the overview. */
export function overviewModel(t: T, input: OverviewInput): OverviewModel {
  const { catalog, pocs, view } = input;
  const pending: Pending[] = [];
  const activity = view?.activity ?? null;
  const activityOf = (project: string): ProjectActivityFact | null =>
    activity?.find((a) => same(a.project, project)) ?? null; // a project outside the caller's run scope shows no activity, not zeros

  const keyRow = (secret: string | null | undefined): OverviewRow => {
    const row: OverviewRow = { label: t("config.overview.row.key"), value: secret || t("config.overview.none") };
    if (secret) row.secret = secret;
    const state = secret ? secretValueState(view?.secrets, secret) : null;
    if (!state) return row;
    row.mark = state === "set"
      ? { text: t("config.overview.secret.set"), tone: "ok" }
      : { text: t("config.overview.secret.unset"), tone: "bad" };
    return row;
  };
  const keyUnset = (row: OverviewRow) => row.mark?.tone === "bad";

  // A row naming a repository: a connection-scoped ref points at that connection's repository row, a catalog repo at
  // its card. A ref that resolves to neither is marked missing.
  const repoRow = (label: string, ref: string, from: { card: string; type: string; id: string }, rows: OverviewRow[]): boolean => {
    const resolved = resolveRepoRef(catalog, ref);
    const index = rows.length;
    if (resolved.via === "connection") {
      const connection = ref.slice(0, ref.indexOf("/"));
      rows.push({ label, value: ref });
      pending.push({
        fromCard: from.card, fromRow: index, toCard: cardIdOf("connection", connection), port: ref,
        ref: { fromType: from.type, fromId: from.id, toType: DOC_TYPE.connection, toId: connection },
      });
      return true;
    }
    if (resolved.via === "repo") {
      rows.push({ label, value: ref });
      pending.push({
        fromCard: from.card, fromRow: index, toCard: cardIdOf("repo", ref), port: null,
        ref: { fromType: from.type, fromId: from.id, toType: DOC_TYPE.repo, toId: ref },
      });
      return true;
    }
    rows.push({ label, value: ref, ink: "bad", mark: { text: t("config.overview.missing"), tone: "bad" } });
    return false;
  };

  // A row naming an agent or tracker by id.
  const entityRow = (
    label: string, kind: "agent" | "tracker", id: string | null | undefined, from: { card: string; type: string; id: string }, rows: OverviewRow[],
  ): boolean => {
    const index = rows.length;
    if (!id) {
      rows.push({ label, value: t("config.overview.none"), ink: "idle" });
      return true;
    }
    if (!resolves(catalog, kind === "agent" ? "agents" : "trackers", id)) {
      rows.push({ label, value: id, ink: "bad", mark: { text: t("config.overview.missing"), tone: "bad" } });
      return false;
    }
    rows.push({ label, value: id });
    pending.push({
      fromCard: from.card, fromRow: index, toCard: cardIdOf(kind, id), port: null,
      ref: { fromType: from.type, fromId: from.id, toType: DOC_TYPE[kind], toId: id },
    });
    return true;
  };

  const failingConnections = new Set(
    (view?.discovery ?? []).filter((d) => d.lastError).map((d) => d.connection.toLowerCase()),
  );

  const projectCards = catalog.projects.map((p) => projectCard(t, p, activityOf(p.id), entityRow, repoRow, failingConnections));
  const agentCards = catalog.agents.map((a) => agentCard(t, a, view, keyRow, keyUnset));
  const trackerCards = catalog.trackers.map((tracker) => trackerCard(t, tracker, catalog, view, activity, keyRow, keyUnset));
  const connectionCards = catalog.connections.map((c) => connectionCard(t, c, catalog, pocs, view, keyRow, keyUnset));
  const repoCards = catalog.repos.map((r) => repoCard(t, r, keyRow, keyUnset));

  const pocCards: OverviewCard[] = [];
  const instances: OverviewInstance[] = [];
  if (pocs) {
    pocCards.push(pocSettingsCard(t, pocs, entityRow));
    for (const target of pocs.targets) {
      const mine = (view?.pocs ?? []).filter((p) => same(p.target, target.name));
      const placed = mine.map((p) => pocInstance(t, p, target));
      instances.push(...placed);
      pocCards.push(pocTargetCard(t, target, placed, repoRow));
    }
  }

  const cards = [...projectCards, ...agentCards, ...trackerCards, ...connectionCards, ...repoCards, ...pocCards];
  const byId = new Map(cards.map((c) => [c.id, c]));
  const references = view?.references ?? [];
  const relations: OverviewRelation[] = [];
  for (const p of pending) {
    const target = byId.get(p.toCard);
    if (!target) continue;
    const toRow = p.port === null ? null : target.rows.findIndex((r) => r.port === p.port);
    relations.push({
      id: `${p.fromCard}#${p.fromRow}`,
      fromCard: p.fromCard,
      fromRow: p.fromRow,
      toCard: p.toCard,
      toRow: toRow === null || toRow < 0 ? null : toRow,
      solid: references.some((r) =>
        same(r.fromType, p.ref.fromType) && same(r.fromId, p.ref.fromId) && same(r.toType, p.ref.toType) && same(r.toId, p.ref.toId)),
    });
  }

  const group = (id: OverviewGroupId, column: OverviewColumn, list: OverviewCard[], count = list.length): OverviewGroup =>
    ({ id, column, title: t(`config.overview.group.${id}`), count, cards: list.map((c) => c.id) });
  const groups: OverviewGroup[] = [group("projects", "left", projectCards)];
  if (agentCards.length > 0) groups.push(group("agents", "middle", agentCards));
  if (trackerCards.length > 0) groups.push(group("trackers", "middle", trackerCards));
  if (connectionCards.length > 0) groups.push(group("connections", "middle", connectionCards));
  if (repoCards.length > 0) groups.push(group("repos", "middle", repoCards));
  if (pocs) groups.push(group("pocs", "right", pocCards, view?.pocs ? instances.length : pocs.targets.length));

  return {
    groups,
    cards,
    instances,
    relations,
    footer: {
      secrets: catalog.secrets.length,
      unusedSecrets: unusedSecrets(t, catalog, pocs),
      mcpServers: catalog["mcp-servers"].map((m) => m.id),
      designSources: catalog["design-sources"].map((d) => d.displayName || d.id),
    },
  };
}

/** Secrets nothing in the catalog or the PoC settings uses. */
export function unusedSecrets(t: T, catalog: ConfigCatalog, pocs: PocsSetting | null): string[] {
  const registries = catalog.projects.flatMap((p) => p.registries ?? []);
  return catalog.secrets
    .filter((s) => secretUsers(t, catalog, registries, s.id, pocs?.targets ?? [], pocs?.machine ?? null).length === 0)
    .map((s) => s.id);
}

type EntityRow = (
  label: string, kind: "agent" | "tracker", id: string | null | undefined, from: { card: string; type: string; id: string }, rows: OverviewRow[],
) => boolean;
type RepoRow = (label: string, ref: string, from: { card: string; type: string; id: string }, rows: OverviewRow[]) => boolean;
type KeyRow = (secret: string | null | undefined) => OverviewRow;

function projectCard(
  t: T, p: StudioProject, activity: ProjectActivityFact | null, entityRow: EntityRow, repoRow: RepoRow, failing: Set<string>,
): OverviewCard {
  const id = cardIdOf("project", p.id);
  const from = { card: id, type: DOC_TYPE.project, id: p.id };
  const rows: OverviewRow[] = [];
  let whole = entityRow(t("config.overview.row.agent"), "agent", p.agent, from, rows);
  whole = entityRow(t("config.overview.row.tracker"), "tracker", p.tracker, from, rows) && whole;
  for (const ref of p.repos) whole = repoRow(t("config.overview.row.repo"), ref, from, rows) && whole;
  rows.push({ label: t("config.overview.row.review"), value: reviewWords(t, p.review) });
  const pipelines = pipelineWords(t, p);
  if (pipelines) rows.push({ label: t("config.overview.row.pipelines"), value: pipelines });
  if (p.designSources && p.designSources.length > 0) rows.push({ label: t("config.overview.row.design"), value: p.designSources.join(", ") });

  const unreachable = p.repos.some((ref) => ref.includes("/") && failing.has(ref.slice(0, ref.indexOf("/")).toLowerCase()));
  const pill: OverviewMark = !whole
    ? { text: t("config.overview.pill.brokenReference"), tone: "bad" }
    : activity && activity.running > 0
      ? { text: t("config.overview.pill.running", { count: activity.running }), tone: "run" }
      : activity && activity.needsYou > 0
        ? { text: t("config.overview.pill.needsYou", { count: activity.needsYou }), tone: "person" }
        : activity
          ? { text: t("config.overview.pill.idle"), tone: "idle" }
          : { text: t("config.overview.pill.configured"), tone: "ok" };
  return {
    id, kind: "project", group: "projects", kindLabel: t("config.overview.kind.project"), name: p.id, pill,
    tone: !whole ? "bad" : unreachable ? "warn" : "ok",
    rows,
    stats: activity ? [
      { value: String(activity.needsYou), label: t("config.overview.stat.needsYou"), tone: activity.needsYou > 0 ? "person" : undefined },
      { value: String(activity.running), label: t("config.overview.stat.running"), tone: activity.running > 0 ? "run" : undefined },
      { value: String(activity.openPullRequests), label: t("config.overview.stat.openPullRequests") },
      { value: String(activity.openTickets), label: t("config.overview.stat.openTickets") },
    ] : null,
    href: "/config/projects",
  };
}

function reviewWords(t: T, review: string | null | undefined): string {
  if (review === "each") return t("config.overview.review.each");
  if (review === "none") return t("config.overview.review.none");
  return t("config.overview.review.end");
}

function pipelineWords(t: T, p: StudioProject): string | null {
  const fallback = p.defaultPipeline || p.pipeline;
  const names = [...new Set([fallback, ...p.pipelines].filter((n): n is string => !!n))];
  if (names.length === 0) return null;
  return names.map((n) => (n === fallback ? t("config.overview.pipeline.default", { name: n }) : n)).join(", ");
}

function tokens(n: number): string {
  return n >= 1000 ? `${Math.round(n / 1000)}k` : String(n);
}

function agentCard(t: T, a: StudioAgent, view: ConfigOverviewView | null, keyRow: KeyRow, keyUnset: (row: OverviewRow) => boolean): OverviewCard {
  const rows: OverviewRow[] = [];
  const primary = effectiveEntry("primary", a.models ?? {});
  const entry = primary ? a.catalog?.[primary] : undefined;
  const model = entry?.model ?? primary;
  rows.push({
    label: t("config.overview.row.model"),
    value: model
      ? entry?.deployment ? t("config.overview.model.deployment", { model, deployment: entry.deployment }) : model
      : t("config.overview.none"),
    strong: !!model,
    ink: model ? undefined : "bad",
  });
  const planning = a.models?.planning;
  if (planning) rows.push({ label: t("config.overview.row.planning"), value: a.catalog?.[planning]?.model ?? planning });

  const runs = view?.runsInUse?.find((r) => same(r.agent, a.id)) ?? null;
  if (runs) {
    rows.push(runs.limit !== null
      ? {
        label: t("config.overview.row.capacity"),
        value: t("config.overview.capacity.of", { inUse: runs.inUse, limit: runs.limit }),
        bar: { fraction: runs.limit > 0 ? Math.min(1, runs.inUse / runs.limit) : 1, tone: runs.inUse >= runs.limit ? "warn" : "run" },
      }
      : { label: t("config.overview.row.capacity"), value: t("config.overview.capacity.noLimit", { inUse: runs.inUse }) });
  } else {
    rows.push({
      label: t("config.overview.row.capacity"),
      value: a.maxConcurrentRuns != null
        ? t("config.overview.capacity.limit", { limit: a.maxConcurrentRuns })
        : t("config.overview.capacity.noLimitSet"),
    });
  }
  const perMinute = a.rateLimit?.inputTokensPerMinute;
  if (perMinute != null) rows.push({ label: t("config.overview.row.rateLimit"), value: t("config.overview.rateLimit.input", { tokens: tokens(perMinute) }) });
  if (model) {
    const price = resolvePrice(model, a.pricing, null);
    if (price.source !== "none") {
      rows.push({
        label: t("config.overview.row.price"),
        value: t("config.overview.price", { input: price.inputPerMillion ?? 0, output: price.outputPerMillion ?? 0 }),
      });
    }
  }
  const key = keyRow(a.keySecret);
  rows.push(key);
  const pill: OverviewMark = runs
    ? runs.inUse > 0
      ? { text: runs.limit !== null
        ? t("config.overview.pill.runsOf", { inUse: runs.inUse, limit: runs.limit })
        : t("config.overview.pill.running", { count: runs.inUse }), tone: "run" }
      : { text: t("config.overview.pill.idle"), tone: "idle" }
    : { text: t("config.overview.pill.configured"), tone: "ok" };
  return {
    id: cardIdOf("agent", a.id), kind: "agent", group: "agents",
    kindLabel: t("config.overview.kind.agentOf", { provider: a.provider }), name: a.id, pill,
    tone: keyUnset(key) || !model ? "bad" : "ok", rows, stats: null, href: "/config/agents",
  };
}

function trackerCard(
  t: T, tracker: StudioTracker, catalog: ConfigCatalog, view: ConfigOverviewView | null, activity: ProjectActivityFact[] | null,
  keyRow: KeyRow, keyUnset: (row: OverviewRow) => boolean,
): OverviewCard {
  const rows: OverviewRow[] = [];
  const scope = [tracker.organization, tracker.project].filter(Boolean).join(" / ");
  if (scope) rows.push({ label: t("config.overview.row.scope"), value: scope });
  const hook = view?.webhooks?.find((w) => platformOf(w.platform) === platformOf(tracker.type)) ?? null;
  let pill: OverviewMark;
  if (hook && (hook.secretConfigured || hook.lastReceivedAt)) {
    const when = ago(t, hook.lastReceivedAt);
    rows.push({ label: t("config.overview.row.mode"), value: when ? t("config.overview.mode.pushLast", { when }) : t("config.overview.mode.push") });
    pill = { text: t("config.overview.pill.push"), tone: "ok" };
  } else if (tracker.polling?.enabled) {
    rows.push({ label: t("config.overview.row.mode"), value: t("config.overview.mode.pull", { seconds: tracker.polling.intervalSeconds }) });
    pill = { text: t("config.overview.pill.pull", { seconds: tracker.polling.intervalSeconds }), tone: "ok" };
  } else if (view?.webhooks) {
    rows.push({ label: t("config.overview.row.mode"), value: t("config.overview.mode.none"), ink: "warn" });
    pill = { text: t("config.overview.pill.noIntake"), tone: "warn" };
  } else {
    rows.push({ label: t("config.overview.row.mode"), value: t("config.overview.mode.webhook") });
    pill = { text: t("config.overview.pill.push"), tone: "idle" };
  }
  const starts = [
    ...(tracker.triggerStatuses?.length ? [t("config.overview.starts.status", { list: tracker.triggerStatuses.join(", ") })] : []),
    ...(tracker.pipelineFromLabel && Object.keys(tracker.pipelineFromLabel).length > 0
      ? [t("config.overview.starts.labels", { list: Object.keys(tracker.pipelineFromLabel).join(", ") })] : []),
  ];
  if (starts.length > 0) rows.push({ label: t("config.overview.row.startsOn"), value: starts.join(" · ") });
  const known = activity
    ? catalog.projects.filter((p) => p.tracker === tracker.id).flatMap((p) => activity.filter((a) => same(a.project, p.id)))
    : [];
  if (known.length > 0) {
    const open = known.reduce((sum, a) => sum + a.openTickets, 0);
    rows.push({ label: t("config.overview.row.tickets"), value: t("config.overview.tickets.open", { count: open }) });
  }
  const key = keyRow(tracker.authSecret);
  rows.push(key);
  return {
    id: cardIdOf("tracker", tracker.id), kind: "tracker", group: "trackers",
    kindLabel: t("config.overview.kind.trackerOf", { type: tracker.type }), name: tracker.id, pill,
    tone: keyUnset(key) ? "bad" : pill.tone === "warn" ? "warn" : "ok", rows, stats: null, href: "/config/trackers",
  };
}

/** The connection-scoped repository refs ("conn/Name") the projects and PoC targets use on this connection. */
function refsOn(connection: StudioConnection, catalog: ConfigCatalog, pocs: PocsSetting | null): string[] {
  const refs = [
    ...catalog.projects.flatMap((p) => p.repos),
    ...(pocs?.targets ?? []).flatMap((target) => [target.sourceRepo, target.gitopsRepo ?? ""]),
  ];
  return [...new Set(refs.filter((ref) => resolveRepoRef(catalog, ref).via === "connection" && ref.slice(0, ref.indexOf("/")) === connection.id))]
    .sort((a, b) => a.localeCompare(b, undefined, { sensitivity: "base" }));
}

function connectionCard(
  t: T, c: StudioConnection, catalog: ConfigCatalog, pocs: PocsSetting | null, view: ConfigOverviewView | null,
  keyRow: KeyRow, keyUnset: (row: OverviewRow) => boolean,
): OverviewCard {
  const rows: OverviewRow[] = [];
  const scope = [c.host, c.organization, c.project].filter(Boolean).join(" / ");
  if (scope) rows.push({ label: t("config.overview.row.scope"), value: scope });
  const refs = refsOn(c, catalog, pocs);
  for (const ref of refs) rows.push({ label: t("config.overview.row.repo"), value: ref.slice(ref.indexOf("/") + 1), port: ref });
  const discovery = view?.discovery.find((d) => same(d.connection, c.id)) ?? null;
  let pill: OverviewMark;
  if (discovery?.lastError) {
    rows.push({ label: t("config.overview.row.discovery"), value: discovery.lastError, ink: "bad" });
    pill = { text: t("config.overview.pill.discoveryFailed"), tone: "bad" };
  } else if (discovery && discovery.reposFound !== null) {
    rows.push({ label: t("config.overview.row.found"), value: t("config.overview.found", { count: discovery.reposFound, inUse: refs.length }) });
    pill = { text: t("config.overview.pill.repos", { count: discovery.reposFound }), tone: "ok" };
  } else {
    rows.push({ label: t("config.overview.row.found"), value: t("config.overview.notDiscovered"), ink: "idle" });
    pill = { text: t("config.overview.pill.notDiscovered"), tone: "idle" };
  }
  const key = keyRow(c.authSecret);
  rows.push(key);
  return {
    id: cardIdOf("connection", c.id), kind: "connection", group: "connections",
    kindLabel: t("config.overview.kind.connectionOf", { type: c.type }), name: c.id, pill,
    tone: pill.tone === "bad" || keyUnset(key) ? "bad" : "ok", rows, stats: null, href: "/config/connections",
  };
}

function repoCard(t: T, r: StudioRepo, keyRow: KeyRow, keyUnset: (row: OverviewRow) => boolean): OverviewCard {
  const rows: OverviewRow[] = [
    { label: t("config.overview.row.repo"), value: r.name },
    { label: t("config.overview.row.branch"), value: r.branch },
  ];
  const key = r.authSecret ? keyRow(r.authSecret) : null;
  if (key) rows.push(key);
  return {
    id: cardIdOf("repo", r.id), kind: "repo", group: "repos", kindLabel: t("config.overview.kind.repo"), name: r.id,
    pill: { text: t("config.overview.pill.standalone"), tone: "idle" },
    tone: key && keyUnset(key) ? "bad" : "ok", rows, stats: null, href: "/config/repos",
  };
}

function pocSettingsCard(t: T, pocs: PocsSetting, entityRow: EntityRow): OverviewCard {
  const id = cardIdOf("poc-settings", "pocs");
  const from = { card: id, type: DOC_TYPE.pocs, id: POCS_SINGLETON };
  const rows: OverviewRow[] = [];
  let whole = entityRow(t("config.overview.row.agent"), "agent", pocs.projectAgent, from, rows);
  whole = entityRow(t("config.overview.row.tracker"), "tracker", pocs.projectTracker, from, rows) && whole;
  rows.push({
    label: t("config.overview.row.scan"),
    value: pocs.scan?.unfixedCriticalBlock ? t("config.overview.scan.block") : t("config.overview.scan.noBlock"),
  });
  rows.push({ label: t("config.overview.row.lifetime"), value: t("config.overview.lifetime.extend", { days: pocs.lifetime?.extendDays ?? 0 }) });
  return {
    id, kind: "poc-settings", group: "pocs", kindLabel: t("config.overview.kind.pocSettings"), name: t("config.overview.group.pocs"),
    pill: pocs.enabled ? { text: t("config.overview.pill.on"), tone: "ok" } : { text: t("config.overview.pill.off"), tone: "idle" },
    tone: !whole ? "bad" : pocs.enabled ? "ok" : "idle", rows, stats: null, href: "/config/settings/pocs",
  };
}

function pocTargetCard(t: T, target: PocTargetSetting, instances: OverviewInstance[], repoRow: RepoRow): OverviewCard {
  const id = cardIdOf("poc-target", target.name);
  const from = { card: id, type: DOC_TYPE.pocs, id: POCS_SINGLETON };
  const rows: OverviewRow[] = [];
  let whole = target.sourceRepo
    ? repoRow(t("config.overview.row.source"), target.sourceRepo, from, rows)
    : (rows.push({ label: t("config.overview.row.source"), value: t("config.overview.none"), ink: "bad" }), false);
  if (target.gitopsRepo) whole = repoRow(t("config.overview.row.gitops"), target.gitopsRepo, from, rows) && whole;
  rows.push(target.argo
    ? { label: t("config.overview.row.argo"), value: target.argo.url }
    : { label: t("config.overview.row.argo"), value: t("config.overview.argo.none"), ink: "idle" });
  rows.push(target.registry
    ? { label: t("config.overview.row.registry"), value: `${target.registry.loginServer}/${target.registry.repository}` }
    : { label: t("config.overview.row.registry"), value: t("config.overview.none"), ink: "bad" });
  rows.push({
    label: t("config.overview.row.limits"),
    value: t("config.overview.limits", { days: target.lifetimeDays, perPerson: target.perPersonLimit }),
  });
  const failing = instances.some((i) => i.tone === "bad");
  return {
    id, kind: "poc-target", group: "pocs", kindLabel: t("config.overview.kind.pocTarget"), name: target.name,
    pill: failing
      ? { text: t("config.overview.pill.pocsFailing"), tone: "bad" }
      : { text: t("config.overview.pill.pocs", { count: instances.length }), tone: instances.length > 0 ? "ok" : "idle" },
    tone: !whole || !target.registry ? "bad" : failing ? "warn" : "ok", rows, stats: null, href: "/config/settings/pocs",
  };
}

/** The earliest reminder of a target (its largest reminder day, as PocLifetime opens the window): a PoC with that many
 *  days left or fewer deserves attention. */
export function reminderDay(target: PocTargetSetting | undefined): number | null {
  const days = (target?.reminderDays ?? []).filter((d): d is number => typeof d === "number");
  return days.length > 0 ? Math.max(...days) : null;
}

/** Whether a PoC failed: its state, or its rollout. */
export function pocFailed(state: string, rollout: string | null): boolean {
  return state === "failed" || rollout === "failed";
}

function pocInstance(t: T, p: NonNullable<ConfigOverviewView["pocs"]>[number], target: PocTargetSetting): OverviewInstance {
  const look = POC_STATES[p.state];
  const stateWord = look ? t(look.label) : p.state;
  const state = stateWord;
  const tone: OverviewTone = p.expired
    ? "idle"
    : pocFailed(p.state, p.rollout) || p.scanBlocked || look?.dot === "bad"
      ? "bad"
      : look?.dot ?? "idle";
  const reminder = reminderDay(target);
  return {
    id: instanceIdOf(p.id),
    pocId: p.id,
    targetCard: cardIdOf("poc-target", target.name),
    name: p.name,
    state,
    tone,
    scan: p.scanBlocked === null
      ? null
      : p.scanBlocked
        ? { text: t("config.overview.scan.blocked", { count: p.scanBlocks ?? 0 }), tone: "bad" }
        : { text: t("config.overview.scan.passed"), tone: "ok" },
    days: p.expired
      ? { text: t("config.overview.days.expired"), tone: "idle" }
      : p.daysLeft !== null
        ? { text: t("config.overview.days.left", { count: p.daysLeft }), tone: reminder !== null && p.daysLeft <= reminder ? "warn" : "idle" }
        : null,
  };
}

export interface OverviewFocus {
  cards: Set<string>;
  instances: Set<string>;
  relations: Set<string>;
  /** `${cardId}#${row}` of every row a lit relation starts or ends at. */
  rows: Set<string>;
}

/** What a focused card or instance lights: one hop of relations, its instances (a target) or its target (an instance). */
export function overviewFocus(model: OverviewModel, focus: string | null): OverviewFocus | null {
  if (!focus) return null;
  const lit: OverviewFocus = { cards: new Set(), instances: new Set(), relations: new Set(), rows: new Set() };
  const instance = model.instances.find((i) => i.id === focus);
  if (instance) {
    lit.instances.add(instance.id);
    lit.cards.add(instance.targetCard);
    return lit;
  }
  lit.cards.add(focus);
  for (const r of model.relations) {
    if (r.fromCard !== focus && r.toCard !== focus) continue;
    lit.relations.add(r.id);
    lit.cards.add(r.fromCard);
    lit.cards.add(r.toCard);
    lit.rows.add(`${r.fromCard}#${r.fromRow}`);
    if (r.toRow !== null) lit.rows.add(`${r.toCard}#${r.toRow}`);
  }
  for (const i of model.instances) if (i.targetCard === focus) lit.instances.add(i.id);
  return lit;
}
