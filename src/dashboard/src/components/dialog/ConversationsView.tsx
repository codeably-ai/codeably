"use client";

import { useDateLocale, useT } from "@/hooks/useT";
import { projectLabel } from "@/lib/installation";
import { useCallback, useEffect, useState } from "react";
import Link from "next/link";

import type { SpecDialogConversationPage, SpecDialogOrigin, SpecDialogSessionSummary } from "@/types/spec-dialog";
import { ticketQuery } from "@/lib/tickets/ticketQuery";
import { TICKET_PARAM } from "@/lib/specDialogAddress";
import { refusalIn } from "@/lib/apiResponse";
import {
  deleteSpecDialogConversation,
  fetchSpecDialogConversations,
} from "@/lib/specDialogApi";
import { RefusalSurface } from "@/components/shell/RefusalSurface";
import { PageHead } from "@/components/system/PageHead";
import { ConfirmDialog, useConfirmDialog } from "./ConfirmDialog";
import { conversationHref } from "./conversationHref";
import { deletionWarning } from "./conversationDelete";
import { lastActive, outcomeLabel } from "./conversationRows";
import "@/styles/spec-dialog.css";

// 2026-09-21-f237b: every conversation the caller holds, with room to read one.
//
// Until this page the panel beside the exchange was the ONLY place a past conversation could be
// reached — no page, no search, no address — so one that had scrolled out of it was gone as far
// as the operator was concerned. The rows here are the panel's rows with the space the panel
// does not have, and they carry the delete the panel alone used to carry, which is what lets
// 2026-09-21-f237c bound the panel to twenty.
//
// It asks for the CEILING rather than the server's default: the point of the page is the rows
// the panel does not show. What it cannot promise is "all" — the cap is taken by id while the
// order is by last activity, so a conversation started long ago and resumed today can fall
// outside any limit. The page therefore counts out loud and says "the most recent", never "all".

// 2026-12-14-666cg: and it is Work it out's entry — the sidebar links here. A search over subject and title, chips by
// who opened a conversation (Mine is the start), a typed ticket id offered as "discuss in chat", and + New conversation,
// which goes to the home composer, the one way a conversation starts (d6fba). The read is split by origin, as the bar's
// was (0861), so a series' flood of ticket conversations cannot push the person's own out of the window.

/** What the page asks the list for. The server clamps to its own ceiling either way. */
export const PAGE_LIMIT = 200;

/** 2026-12-14-666cg: the chips — an origin, or both. */
export type ConversationChip = SpecDialogOrigin | "all";

const CHIPS: ConversationChip[] = ["person", "series", "all"];

/** 2026-12-14-666cg: a row's origin; a server older than the field lists only a person's (0861). */
export function originOf(row: SpecDialogSessionSummary): SpecDialogOrigin {
  return row.origin === "series" ? "series" : "person";
}

/** 2026-12-14-666cg: the rows a chip and a typed query keep — the query matched case-insensitively in subject and title. */
export function pickedRows(rows: SpecDialogSessionSummary[], chip: ConversationChip, query: string): SpecDialogSessionSummary[] {
  const words = query.trim().toLowerCase();
  return rows.filter((row) => (chip === "all" || originOf(row) === chip)
    && (words === "" || `${row.subject ?? ""}\n${row.title ?? ""}`.toLowerCase().includes(words)));
}

/** 2026-12-14-666cg: how many conversations a chip stands for — the server's per-origin totals, else what the list holds. */
export function chipTotal(page: Pick<SpecDialogConversationPage, "conversations" | "total" | "totals">, chip: ConversationChip): number {
  if (chip === "all") return page.total;
  return page.totals?.[chip] ?? page.conversations.filter((row) => originOf(row) === chip).length;
}

export function ConversationsView() {
  const [page, setPage] = useState<SpecDialogConversationPage | null>(null);
  const [failure, setFailure] = useState<Error | null>(null);
  const [chip, setChip] = useState<ConversationChip>("person");
  const [query, setQuery] = useState("");
  const t = useT();
  const confirmation = useConfirmDialog();

  const load = useCallback(async (signal?: AbortSignal) => {
    try {
      setPage(await fetchSpecDialogConversations(PAGE_LIMIT, signal, true));
    } catch (thrown) {
      if (signal?.aborted) return;
      setFailure(thrown instanceof Error ? thrown : new Error(String(thrown)));
    }
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    void load(controller.signal);
    return () => controller.abort();
  }, [load]);

  // The same question the panel asks, from the same rule, so a conversation is not easier to
  // lose from here than from there.
  const remove = useCallback(async (conversation: SpecDialogSessionSummary) => {
    const warning = deletionWarning(t, conversation);
    if (warning !== null && !(await confirmation.ask(warning, { confirmLabel: t("common.delete") }))) return;
    try {
      await deleteSpecDialogConversation(conversation.sessionId);
    } catch (thrown) {
      setFailure(thrown instanceof Error ? thrown : new Error(String(thrown)));
      return;
    }
    setPage((held) => held && withoutRow(held, conversation));
  }, [confirmation, t]);

  const refusal = refusalIn(failure);
  const ticket = ticketQuery(query);

  return (
    <div className="mock-shell mock-dialog" data-testid="conversations-page">
      <main className="main dl-pick">
        <PageHead
          title={t("shell.nav.workItOut")}
          sub={t("dialog.conversations.sub")}
          right={
            <Link href="/" className="btn primary" data-testid="conversations-new">
              {t("dialog.conversations.new")}
            </Link>
          }
        />
        {/* A refusal reads as one: the list route needs the dialog permission, and the rail
            offers Work it out to every caller, so a caller without it must be told which
            permission is missing rather than shown a page that looks like an empty history. */}
        {refusal
          ? <RefusalSurface refusal={refusal} surface={t("dialog.conversations.label")} />
          : <>
            <input
              type="search"
              className="dl-pick-search"
              data-testid="conversations-search"
              aria-label={t("dialog.conversations.search")}
              placeholder={t("dialog.conversations.searchHint")}
              value={query}
              onChange={(event) => setQuery(event.target.value)}
            />
            <div className="dl-pick-chips" role="group" aria-label={t("dialog.conversations.origin")}>
              {CHIPS.map((held) => (
                <button key={held} type="button" className="dl-pick-chip" aria-pressed={chip === held}
                  data-testid={`conversations-chip-${held}`} onClick={() => setChip(held)}>
                  {t(CHIP_LABEL[held])}
                  {page && <span className="dl-pick-n">{chipTotal(page, held)}</span>}
                </button>
              ))}
            </div>
            {ticket && (
              <Link href={`/spec-dialog?${TICKET_PARAM}=${encodeURIComponent(ticket)}`} className="dl-pick-ticket"
                data-testid="conversations-ticket">
                <span className="dl-pick-ticket-id">{t("dialog.conversations.ticket", { id: /^\d+$/.test(ticket) ? `#${ticket}` : ticket })}</span>
                <span className="dl-pick-ticket-go">{t("dialog.conversations.discuss")}</span>
              </Link>
            )}
            <Listed page={page} chip={chip} query={query} failure={failure} onDelete={remove} />
          </>}
      </main>
      <ConfirmDialog {...confirmation.dialog} />
    </div>
  );
}

const CHIP_LABEL = {
  person: "dialog.conversations.mine",
  series: "dialog.conversations.fromTickets",
  all: "dialog.conversations.allChip",
} as const;

/** The page without a deleted row, its counts lowered with it. */
function withoutRow(page: SpecDialogConversationPage, gone: SpecDialogSessionSummary): SpecDialogConversationPage {
  const origin = originOf(gone);
  const totals = page.totals?.[origin] === undefined ? page.totals
    : { ...page.totals, [origin]: Math.max(0, (page.totals[origin] ?? 0) - 1) };
  return {
    conversations: page.conversations.filter((row) => row.sessionId !== gone.sessionId),
    total: Math.max(0, page.total - 1),
    totals,
  };
}

function Listed({
  page,
  chip,
  query,
  failure,
  onDelete,
}: {
  page: SpecDialogConversationPage | null;
  chip: ConversationChip;
  query: string;
  failure: Error | null;
  onDelete: (conversation: SpecDialogSessionSummary) => void;
}) {
  const t = useT();
  if (failure) {
    return (
      <p className="ec-sub" role="alert" data-testid="conversations-failed">
        {t("dialog.conversations.failed", { reason: failure.message })}
      </p>
    );
  }
  if (page === null) return <p className="ec-sub" data-testid="conversations-loading">{t("dialog.conversations.reading")}</p>;
  if (page.conversations.length === 0) {
    return (
      <p className="ec-sub" data-testid="conversations-none">
        {t("dialog.conversations.none")}
      </p>
    );
  }
  const windowed = pickedRows(page.conversations, chip, "");
  const rows = pickedRows(windowed, chip, query);
  const total = chipTotal(page, chip);
  return (
    <section className="ecard inert">
      <div className="d-head">
        <div className="d-head-t">
          <h2 className="ec-name sans">{t("dialog.conversations.label")}</h2>
          {/* Counted, not inferred from the row count — which would be wrong for exactly the
              caller who holds the limit exactly. */}
          <span className="ec-sub" data-testid="conversations-count">
            {windowed.length >= total
              ? t("dialog.conversations.countAll", { count: total })
              : t("dialog.conversations.countSome", { shown: windowed.length, count: total })}
          </span>
        </div>
      </div>
      <div className="d-body flex flex-col gap-1" data-testid="conversations-rows">
        {rows.length === 0 && (
          <p className="ec-sub" data-testid="conversations-no-match">
            {t(query.trim() ? "dialog.conversations.noMatch"
              : chip === "series" ? "dialog.conversations.emptyTickets" : "dialog.conversations.emptyMine")}
          </p>
        )}
        {rows.map((conversation) => (
          <Row key={conversation.sessionId} conversation={conversation} onDelete={onDelete} />
        ))}
      </div>
    </section>
  );
}

function Row({
  conversation,
  onDelete,
}: {
  conversation: SpecDialogSessionSummary;
  onDelete: (conversation: SpecDialogSessionSummary) => void;
}) {
  const t = useT();
  const locale = useDateLocale();
  const filed = outcomeLabel(t, conversation);
  // 2026-09-21-f237a: the row says what the conversation is ABOUT; the delete says what the
  // person wrote. Opposite preferences over the same two strings, the same way the panel's row
  // resolves them.
  const untitled = t("dialog.conversations.untitled", { id: conversation.sessionId });
  const name = conversation.subject ?? conversation.title ?? untitled;
  const written = conversation.title ?? conversation.subject ?? untitled;
  return (
    <div className="d-conv-row">
      <Link
        href={conversationHref(conversation)}
        data-testid={`conversations-open-${conversation.sessionId}`}
        className="d-conv"
      >
        <span className="block dsh-body font-medium text-ink">{name}</span>
        <span className="ec-marks ec-sub items-center">
          <span className="ec-mark given">{projectLabel(conversation.project)}</span>
          {/* 2026-09-27-5c1eb: the same mark as the panel's row, built separately — see there. */}
          {conversation.ticket && (
            <span
              data-testid={`conversations-ticket-${conversation.sessionId}`}
              className="ec-mark filed"
            >
              {conversation.ticket}
            </span>
          )}
          <span>{t("dialog.conversations.turns", { count: conversation.turns })}</span>
          <span>{lastActive(t, locale, conversation.lastActivityAt)}</span>
          {conversation.openDialogId && <span data-testid="conversations-open-mark">{t("dialog.conversations.openMark")}</span>}
          {filed && <span className="ec-mark filed">{filed}</span>}
        </span>
      </Link>
      <button
        type="button"
        data-testid={`conversations-delete-${conversation.sessionId}`}
        aria-label={t("dialog.conversations.deleteNamed", { name: written })}
        title={t("dialog.conversations.deleteThis")}
        onClick={() => onDelete(conversation)}
        className="d-conv-x"
      >
        ×
      </button>
    </div>
  );
}
