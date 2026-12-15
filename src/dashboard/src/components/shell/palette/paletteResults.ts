import { conversationHref } from "@/components/dialog/conversationHref";
import { bucketLabel } from "@/components/delivery/bucketPill";
import { POC_STATES } from "@/components/pocs/pocStates";
import { seriesStateWord } from "@/components/series/seriesNextStep";
import { conversationHref as ticketConversationHref } from "@/components/tickets/TicketNeedsYou";
import { pocDetailPagePath } from "@/lib/pocRevisionPath";
import type { PocRow } from "@/lib/pocsApi";
import { PLACE_KEYS, PLACES } from "@/lib/places";
import type { T } from "@/lib/i18n/translate";
import { seriesRunPath } from "@/lib/seriesRunAddress";
import { TICKET_PARAM } from "@/lib/specDialogAddress";
import { ticketPath } from "@/lib/tickets/ticketAddress";
import { ticketQuery } from "@/lib/tickets/ticketQuery";
import type { SeriesRunRow } from "@/types/seriesRuns";
import type { SpecDialogSessionSummary } from "@/types/spec-dialog";
import type { TicketSummary } from "@/types/tickets";

// 2026-12-14-666ch: what the top bar's search shows for a query — pure, over the rows the list routes returned on this
// open and the places table. Each group holds at most eight hits, ranked exact id, then prefix, then contains, the
// list's own order (newest first) within a rank; a query shaped like a ticket id puts the ticket groups first. An empty
// query shows the five most recent conversations and the pages.

export const GROUP_CAP = 8;
export const RECENT_CAP = 5;

/** The rows one open read: undefined while the read runs, null once it was refused, off or failed (the group is dropped). */
export interface PaletteSources {
  conversations: SpecDialogSessionSummary[] | null | undefined;
  tickets: TicketSummary[] | null | undefined;
  pocs: PocRow[] | null | undefined;
  series: SeriesRunRow[] | null | undefined;
}

/** Every read still running — what an open starts from. */
export const NO_SOURCES: PaletteSources = { conversations: undefined, tickets: undefined, pocs: undefined, series: undefined };

export interface PaletteItem {
  id: string;
  label: string;
  sub: string;
  href: string;
  /** A second address — a ticket's conversation — reached by ⌘Enter / Ctrl Enter or the row's own button. */
  altHref?: string;
}

export type PaletteGroupKey = "ticket" | "conversations" | "tickets" | "pocs" | "series" | "pages" | "settings";

export interface PaletteGroup {
  key: PaletteGroupKey;
  label: string;
  items: PaletteItem[];
}

/** A page by its name in the chosen language and in English, so either finds it. */
export interface PalettePlace {
  path: string;
  name: string;
  english: string;
}

/** Every place the search can go to, one path per name. */
export function palettePlaces(t: T): PalettePlace[] {
  return Object.entries(PLACES)
    .filter(([, name], i, all) => all.findIndex(([, other]) => other === name) === i)
    .map(([path, english]) => ({ path, english, name: PLACE_KEYS[path] ? t(PLACE_KEYS[path]) : english }));
}

/** 0 = an id or a field equals the query (an id also with a leading #), 1 = a field starts with it, 2 = one contains it;
 *  null = no match. */
export function rank(query: string, ids: ReadonlyArray<string | null | undefined>, words: ReadonlyArray<string | null | undefined>): number | null {
  const wanted = query.trim().toLowerCase();
  const all = [...ids, ...words].filter((v): v is string => !!v).map((v) => v.toLowerCase());
  const id = ids.filter((v): v is string => !!v).map((v) => v.toLowerCase().replace(/^#/, ""));
  if (id.includes(wanted.replace(/^#/, "")) || all.includes(wanted)) return 0;
  if (all.some((v) => v.startsWith(wanted))) return 1;
  if (all.some((v) => v.includes(wanted))) return 2;
  return null;
}

function ranked<R>(rows: ReadonlyArray<R>, query: string, score: (row: R) => number | null): R[] {
  return rows
    .map((row, at) => ({ row, at, by: score(row) }))
    .filter((hit): hit is { row: R; at: number; by: number } => hit.by !== null)
    .sort((a, b) => a.by - b.by || a.at - b.at)
    .slice(0, GROUP_CAP)
    .map((hit) => hit.row);
}

function conversationItem(t: T, row: SpecDialogSessionSummary): PaletteItem {
  const label = row.subject ?? row.title ?? t("dialog.conversations.untitled", { id: row.sessionId });
  return { id: `conversation-${row.sessionId}`, label, sub: row.project, href: conversationHref(row) };
}

function ticketItem(t: T, row: TicketSummary): PaletteItem {
  const name = row.ticketKey ?? `#${row.ticketId}`;
  return {
    id: `ticket-${row.project}-${row.ticketId}`,
    label: row.title ? `${name} ${row.title}` : name,
    sub: `${row.project} · ${bucketLabel(t, row.bucket)}`,
    href: ticketPath(row.project, row.ticketId),
    altHref: ticketConversationHref(row),
  };
}

function pocItem(t: T, row: PocRow): PaletteItem {
  const state = POC_STATES[row.state] ? t(POC_STATES[row.state].label) : row.state;
  return { id: `poc-${row.id}`, label: row.title || row.name, sub: `${row.name} · ${state}`, href: pocDetailPagePath(row.id) };
}

function seriesItem(t: T, row: SeriesRunRow): PaletteItem {
  return { id: `series-${row.id}`, label: row.name, sub: `${row.project} · ${seriesStateWord(row.state, t)}`, href: seriesRunPath(row.id) };
}

function placeItem(place: PalettePlace): PaletteItem {
  return { id: `place-${place.path}`, label: place.name, sub: place.path, href: place.path };
}

const isSetting = (place: PalettePlace) => place.path === "/config" || place.path.startsWith("/config/");

/** A typed ticket id none of the listed tickets carries — offered as a conversation about it, by address. Not before the
 *  ticket read settled: a listed ticket must win, or Enter would discuss a ticket it could have opened. */
function ticketOffer(t: T, query: string, tickets: ReadonlyArray<TicketSummary> | null | undefined): PaletteItem | null {
  const id = ticketQuery(query);
  if (id === null || tickets === undefined) return null;
  const wanted = id.toLowerCase();
  if ((tickets ?? []).some((row) => row.ticketId.toLowerCase() === wanted || row.ticketKey?.toLowerCase() === wanted)) return null;
  const shown = /^\d+$/.test(id) ? `#${id}` : id;
  return {
    id: `ticket-offer-${id}`,
    label: t("dialog.conversations.ticket", { id: shown }),
    sub: t("shell.palette.discuss"),
    href: `/spec-dialog?${new URLSearchParams({ [TICKET_PARAM]: id }).toString()}`,
  };
}

function group(key: PaletteGroupKey, label: string, items: PaletteItem[]): PaletteGroup[] {
  return items.length > 0 ? [{ key, label, items }] : [];
}

/** The groups a query shows, in display order; an empty group is left out. */
export function paletteResults(t: T, query: string, sources: PaletteSources, places: ReadonlyArray<PalettePlace>): PaletteGroup[] {
  const pages = places.filter((p) => !isSetting(p));
  if (query.trim().length === 0) {
    return [
      ...group("conversations", t("shell.palette.conversations"), (sources.conversations ?? []).slice(0, RECENT_CAP).map((row) => conversationItem(t, row))),
      ...group("pages", t("shell.palette.pages"), pages.slice(0, GROUP_CAP).map(placeItem)),
    ];
  }
  const offer = ticketOffer(t, query, sources.tickets);
  const byPlace = (p: PalettePlace) => rank(query, [], [p.name, p.english]);
  const conversations = group(
    "conversations",
    t("shell.palette.conversations"),
    ranked(sources.conversations ?? [], query, (row) => rank(query, [row.ticket], [row.subject, row.title])).map((row) => conversationItem(t, row)),
  );
  const ticketHits = [
    ...group("ticket", t("shell.palette.ticket"), offer ? [offer] : []),
    ...group("tickets", t("shell.palette.tickets"), ranked(sources.tickets ?? [], query, (row) => rank(query, [row.ticketId, row.ticketKey], [row.title])).map((row) => ticketItem(t, row))),
  ];
  // A query shaped like a ticket id is about a ticket: its group leads, so Enter opens the ticket.
  const idShaped = ticketQuery(query) !== null;
  return [
    ...(idShaped ? ticketHits : conversations),
    ...(idShaped ? conversations : ticketHits),
    ...group("pocs", t("shell.palette.pocs"), ranked(sources.pocs ?? [], query, (row) => rank(query, [], [row.title, row.name])).map((row) => pocItem(t, row))),
    ...group("series", t("shell.palette.series"), ranked(sources.series ?? [], query, (row) => rank(query, [], [row.name])).map((row) => seriesItem(t, row))),
    ...group("pages", t("shell.palette.pages"), ranked(pages, query, byPlace).map(placeItem)),
    ...group("settings", t("shell.palette.settings"), ranked(places.filter(isSetting), query, byPlace).map(placeItem)),
  ];
}
