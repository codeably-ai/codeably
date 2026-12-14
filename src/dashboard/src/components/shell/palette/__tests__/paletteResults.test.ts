import { describe, expect, it } from "vitest";
import { translator } from "@/lib/i18n/translate";
import type { PocRow } from "@/lib/pocsApi";
import type { SeriesRunRow } from "@/types/seriesRuns";
import type { SpecDialogSessionSummary } from "@/types/spec-dialog";
import { ticket } from "@/components/tickets/__tests__/ticketFixtures";
import { GROUP_CAP, NO_SOURCES, palettePlaces, paletteResults, rank, RECENT_CAP, type PaletteSources } from "../paletteResults";

// 2026-12-14-666ch: what the top bar's search shows for a query.

const t = translator("en");
const places = palettePlaces(t);

function conversation(over: Partial<SpecDialogSessionSummary> = {}): SpecDialogSessionSummary {
  return {
    sessionId: "s1", project: "shop", turns: 2, lastActivityAt: "2026-12-14T10:00:00Z", title: "Make checkout faster",
    subject: null, outcome: null, openDialogId: "d1", ticket: null, ...over,
  };
}

function poc(over: Partial<PocRow> = {}): PocRow {
  return {
    id: 7, name: "visitor-signup", title: "Visitor sign-up", address: "visitor", project: "shop", target: "t", host: null,
    state: "ready", ownerName: "someone", lastRunId: null, ...over,
  } as PocRow;
}

function series(over: Partial<SeriesRunRow> = {}): SeriesRunRow {
  return {
    id: "sr1", name: "Coupon rules", project: "shop", state: "running",
    counts: { total: 0, landed: 0, waiting: 0, held: 0, notStarted: 0 },
    nextMerge: null, question: null, lastActivityAt: "2026-12-14T10:00:00Z", ...over,
  };
}

const sources = (over: Partial<PaletteSources> = {}): PaletteSources => ({ ...NO_SOURCES, ...over });
const results = (query: string, over: Partial<PaletteSources> = {}) => paletteResults(t, query, sources(over), places);
const group = (query: string, key: string, over: Partial<PaletteSources> = {}) => results(query, over).find((g) => g.key === key);

describe("paletteResults", () => {
  it("Conversation_MatchesBySubjectAndTitle_AndOpensItsAddress", () => {
    const rows = [conversation({ sessionId: "a", subject: "Coupon checks", title: "the coupons" }), conversation({ sessionId: "b", title: "Faster coupon page" })];
    const hits = group("coupon", "conversations", { conversations: rows })!.items;
    expect(hits.map((i) => i.label)).toEqual(["Coupon checks", "Faster coupon page"]);
    expect(hits[0].href).toBe("/spec-dialog?open=a&on=d1");
    expect(group("the coupons", "conversations", { conversations: rows })!.items.map((i) => i.id)).toEqual(["conversation-a"]);
  });

  it("Ticket_MatchesByIdKeyAndTitle_ExactIdFirst", () => {
    const rows = [
      ticket({ ticketId: "4120", ticketKey: null, title: "Something about 412" }),
      ticket({ ticketId: "412", ticketKey: null, title: "Check the coupon" }),
      ticket({ ticketId: "9", ticketKey: "GH-9", title: "Login" }),
    ];
    const hits = group("412", "tickets", { tickets: rows })!.items;
    expect(hits.map((i) => i.id)).toEqual(["ticket-shop-412", "ticket-shop-4120"]);
    expect(hits[0].href).toBe("/tickets/shop/412");
    expect(hits[0].altHref).toBe("/spec-dialog?ticket=412&project=shop");
    expect(hits[0].sub).toBe("shop · Working");
    expect(group("gh-9", "tickets", { tickets: rows })!.items.map((i) => i.id)).toEqual(["ticket-shop-9"]);
    expect(group("login", "tickets", { tickets: rows })!.items.map((i) => i.id)).toEqual(["ticket-shop-9"]);
  });

  it("Pocs_MatchByTitleAndName_Series_ByName", () => {
    const over = { pocs: [poc()], series: [series()] };
    expect(group("visitor sign", "pocs", over)!.items[0].href).toBe("/pocs/7");
    expect(group("signup", "pocs", over)!.items[0].id).toBe("poc-7");
    expect(group("coupon", "series", over)!.items[0].href).toBe("/series/sr1");
    const de = translator("de");
    const german = paletteResults(de, "coupon", sources(over), palettePlaces(de)).find((g) => g.key === "series")!.items[0];
    expect(german.sub).not.toContain("running");
  });

  it("Places_SplitIntoPagesAndSettings_ByConfig", () => {
    expect(group("delivery", "pages")!.items[0].href).toBe("/delivery");
    expect(group("Queue", "settings")!.items[0].href).toBe("/config/settings/queue");
    expect(group("Permissions", "settings")!.items[0].href).toBe("/config/access");
    expect(group("Permissions", "pages")).toBeUndefined();
    expect(group("Runs", "pages")!.items[0].href).toBe("/runs");
  });

  it("EveryGroup_HoldsAtMostEight", () => {
    const rows = Array.from({ length: 12 }, (_, i) => ticket({ ticketId: `${i + 1}`, ticketKey: null, title: `coupon ${i}` }));
    expect(group("coupon", "tickets", { tickets: rows })!.items).toHaveLength(GROUP_CAP);
    expect(group("e", "settings")!.items.length).toBeLessThanOrEqual(GROUP_CAP);
  });

  it("ATicketNumberNotListed_OffersItsConversationByAddress", () => {
    const offer = group("412", "ticket", { tickets: [ticket({ ticketId: "9" })] })!.items;
    expect(offer).toHaveLength(1);
    expect(offer[0].href).toBe("/spec-dialog?ticket=412");
    expect(offer[0].label).toBe("Ticket #412");
    expect(group("#412", "ticket", { tickets: [ticket({ ticketId: "412" })] })).toBeUndefined();
    expect(group("abc-3", "ticket", { tickets: null })!.items[0].href).toBe("/spec-dialog?ticket=ABC-3");
    // While the ticket read runs nothing is offered: a listed ticket must win the Enter.
    expect(group("412", "ticket")).toBeUndefined();
  });

  it("ATicketShapedQuery_PutsTheTicketGroupsFirst_AnyOtherTheConversations", () => {
    const over = { conversations: [conversation({ ticket: "412", title: "coupon 412" })], tickets: [ticket({ ticketId: "412", title: "coupon" })] };
    expect(results("412", over).map((g) => g.key)).toEqual(["tickets", "conversations"]);
    expect(results("coupon", over).map((g) => g.key)).toEqual(["conversations", "tickets"]);
  });

  it("EmptyQuery_ShowsFiveRecentConversationsAndThePages", () => {
    const rows = Array.from({ length: 9 }, (_, i) => conversation({ sessionId: `s${i}` }));
    const shown = results("  ", { conversations: rows, tickets: [ticket()] });
    expect(shown.map((g) => g.key)).toEqual(["conversations", "pages"]);
    expect(shown[0].items).toHaveLength(RECENT_CAP);
    expect(shown[0].items[0].id).toBe("conversation-s0");
  });

  it("AnAbsentGroup_IsLeftOut", () => {
    expect(results("coupon", { conversations: [conversation({ title: "coupon" })], tickets: null }).map((g) => g.key)).toEqual(["conversations"]);
  });

  it("Rank_ExactIdBeforePrefixBeforeContains", () => {
    expect(rank("#12", ["12"], [])).toBe(0);
    expect(rank("log", [], ["Login"])).toBe(1);
    expect(rank("gin", [], ["Login"])).toBe(2);
    expect(rank("xyz", ["12"], ["Login"])).toBeNull();
  });

  it("PalettePlaces_OnePathPerName_InTheChosenLanguage_WithTheEnglishName", () => {
    const names = places.map((p) => p.name);
    expect(new Set(names).size).toBe(names.length);
    const de = palettePlaces(translator("de")).find((p) => p.path === "/overview")!;
    expect(de).toEqual({ path: "/overview", name: "Übersicht", english: "Overview" });
  });
});
