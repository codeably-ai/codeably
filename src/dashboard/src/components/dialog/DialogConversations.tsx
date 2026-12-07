"use client";

import { useDateLocale, useT } from "@/hooks/useT";
import { projectLabel } from "@/lib/installation";
import { useEffect, useState } from "react";
import Link from "next/link";
import type { T } from "@/lib/i18n/translate";
import type { SpecDialogConversationPage, SpecDialogOrigin, SpecDialogSessionSummary } from "@/types/spec-dialog";
import { lastActive, outcomeLabel, outcomeTone } from "./conversationRows";
import { DialogPaneHandle } from "./DialogPaneHandle";

// 2026-09-15-cb3e: "/spec" and "/spec new <project>" are a project picker and a button, and
// the caller's conversations are a list — open and closed, each opened by clicking it.
// 2026-09-22-2a86: and the strings stopped travelling. The button mints a tab the first typed
// message opens the conversation on, carrying the picked project; a row calls the resume ROUTE.
// Nothing here posts text for the server to parse back into a command.
// 2026-09-17-c7aed: the list is the left column, grouped by day and marked with what each
// conversation filed.
// 2026-09-17-042ef: the column is the Projects page's panel card, the day is its field label
// and the marks under a conversation are its marks — the local chip that drew them is gone.
// 2026-09-18-7a05: a row offers a delete, so the ROW stops being a button — a control nested in
// a button is invalid markup and warns. The row is a container now, with the open control and
// the delete control as siblings; neither is inside the other, and neither has to stop a click
// travelling out of it.
// 2026-09-23-6e3f: the project select is gone from here. It is asked once, in the exchange
// column's empty state, where a person starting a conversation is already looking — two places
// to pick one thing is how a select at the top of this column came to sit half a page away from
// the box it was silently disabling.
// 2026-11-17-d762a: the card became the page's section bar; the rows are text, not chips.
// 2026-12-07-0861: two tabs — the conversations a person opened, and those a series opened writing to a ticket in
// their name — each counted by the server. Mine is the start; the tab of the conversation open here is shown when it
// is listed. A row's title takes two lines and its facts lead with the ticket; the project is said once above the
// rows when they all share it. The bar's right edge is a handle.

export function DialogConversations({
  dialogId,
  sessionHere,
  conversations,
  totals,
  onStartNew,
  onOpen,
  onDelete,
  onResize,
}: {
  dialogId: string | null;
  sessionHere: string | null;
  conversations: SpecDialogSessionSummary[];
  totals?: SpecDialogConversationPage["totals"];
  onStartNew: () => void;
  onOpen: (sessionId: string, openDialogId: string | null) => void;
  onDelete: (sessionId: string) => void;
  onResize?: (width: number | null, remember?: boolean) => void;
}) {
  // Minting a dialog id and opening a session on it are two steps, and a second click
  // between them mints a second id: the first session opens on an id nothing is watching
  // while the page sits on the second with no session and no explanation. One click per
  // dialog id, released when the page is looking at one.
  const t = useT();
  const [starting, setStarting] = useState(false);
  useEffect(() => setStarting(false), [dialogId]);
  const [tab, setTab] = useState<SpecDialogOrigin>("person");
  // A series conversation open here shows its tab once the list holds it. Only that way round: Mine is the start, so
  // following a person's conversation back to it would undo a tab the reader picked before the list landed.
  const openRow = conversations.find((row) => row.sessionId === sessionHere);
  const openIsSeries = openRow !== undefined && originOf(openRow) === "series";
  useEffect(() => {
    if (openIsSeries) setTab("series");
  }, [sessionHere, openIsSeries]);
  const rows = drawn(conversations.filter((row) => originOf(row) === tab), sessionHere);
  const project = sharedProject(rows);

  return (
    // 2026-11-17-d762a: the page's own bar beside the icon-only app sidebar, in the ticket bar's look (8d1ca): the
    // page's name, New conversation as a row, a row per conversation and All conversations at its foot. Text and
    // hairlines only; the open conversation is the bright row.
    <aside data-testid="dialog-controls" className="dl-bar" aria-label={t("dialog.conversations.label")}>
      {/* 2026-12-07-0861: the bar's right edge, placed absolutely; first so All conversations stays the foot. */}
      {onResize && <DialogPaneHandle edge="bar" onResize={onResize} />}
      <div className="dl-bar-id">Work it out</div>
      <button
        type="button"
        data-testid="dialog-new"
        disabled={starting}
        onClick={() => {
          setStarting(true);
          onStartNew();
        }}
        className="dl-bar-new"
      >
        {t("dialog.conversations.new")}
      </button>
      {conversations.length > 0 && (
        <>
          <div role="tablist" aria-label={t("dialog.conversations.origin")} className="dl-tabs">
            {ORIGINS.map((origin) => (
              <button
                key={origin}
                type="button"
                role="tab"
                aria-selected={tab === origin}
                aria-controls="dialog-conversation-rows"
                data-testid={`dialog-tab-${origin}`}
                className="dl-tab"
                onClick={() => setTab(origin)}
              >
                {t(origin === "person" ? "dialog.conversations.mine" : "dialog.conversations.fromTickets")}
                <span className="dl-tab-n">{count(conversations, totals, origin)}</span>
              </button>
            ))}
          </div>
          {project !== null && <div className="dl-bar-group" data-testid="dialog-conversations-project">{projectLabel(project)}</div>}
          <nav id="dialog-conversation-rows" data-testid="dialog-conversations" className="dl-bar-rows" aria-label={t("dialog.conversations.recent")}>
            {rows.length === 0 && (
              <p className="dl-bar-empty">
                {t(tab === "person" ? "dialog.conversations.emptyMine" : "dialog.conversations.emptyTickets")}
              </p>
            )}
            {rows.map((conversation) => (
              <Conversation
                key={conversation.sessionId}
                conversation={conversation}
                current={conversation.sessionId === sessionHere}
                showProject={project === null}
                onOpen={onOpen}
                onDelete={onDelete}
              />
            ))}
          </nav>
        </>
      )}
      {/* 2026-09-21-f237b: the panel is not the only way to a conversation any more. */}
      <Link href="/spec-dialog/conversations" className="dl-bar-all" data-testid="dialog-see-all">
        {t("dialog.conversations.all")}
      </Link>
    </aside>
  );
}

const ORIGINS: SpecDialogOrigin[] = ["person", "series"];

/** 2026-12-07-0861: a row's origin; a server older than the field lists only a person's. */
export function originOf(row: SpecDialogSessionSummary): SpecDialogOrigin {
  return row.origin === "series" ? "series" : "person";
}

/** The tab's count: the server's, or what the list holds when the server sent none. */
function count(
  conversations: SpecDialogSessionSummary[],
  totals: SpecDialogConversationPage["totals"],
  origin: SpecDialogOrigin,
): number {
  return totals?.[origin] ?? conversations.filter((row) => originOf(row) === origin).length;
}

/** 2026-12-07-0861: the project every drawn row shares, said once above them; null when they differ or none show. */
export function sharedProject(rows: SpecDialogSessionSummary[]): string | null {
  const first = rows[0]?.project;
  return first !== undefined && rows.every((row) => row.project === first) ? first : null;
}

/** How many rows the panel draws. Not how many it HOLDS — see `drawn`. */
export const DRAWN = 20;

/**
 * 2026-09-21-f237c: the rows to draw — the first twenty, plus the conversation open here when
 * the list holds it and the twenty do not.
 *
 * The cap is taken HERE, on the way to the screen, and never on the array behind it. The hook
 * finds the conversation open here in that same array to decide whether the list is behind, and
 * the surface reads that conversation's fallback heading from it; a sliced array would make a
 * conversation below the twentieth unfindable in both, and the predicate would then answer
 * "behind" on every reply for ever. Twenty is how many a person scans; the fifty the server
 * serves is how far back the page can still recognise what it has open. Two numbers, two
 * questions.
 *
 * The open one is appended rather than left out because today every row is drawn, so the row
 * carrying aria-current is always on screen — and 2026-09-21-f237b made a twenty-first
 * conversation very reachable. A panel that does not contain what the reader is reading is worse
 * than one row too many.
 */
export function drawn(
  conversations: SpecDialogSessionSummary[],
  sessionHere: string | null,
): SpecDialogSessionSummary[] {
  const rows = conversations.slice(0, DRAWN);
  if (sessionHere === null || rows.some((row) => row.sessionId === sessionHere)) return rows;
  const open = conversations.find((row) => row.sessionId === sessionHere);
  return open ? [...rows, open] : rows;
}

function untitled(t: T, { sessionId }: SpecDialogSessionSummary): string {
  return t("dialog.conversations.untitled", { id: sessionId });
}

function Conversation({
  conversation,
  current,
  showProject,
  onOpen,
  onDelete,
}: {
  conversation: SpecDialogSessionSummary;
  current: boolean;
  showProject: boolean;
  onOpen: (sessionId: string, openDialogId: string | null) => void;
  onDelete: (sessionId: string) => void;
}) {
  const t = useT();
  const filed = outcomeLabel(t, conversation);
  const locale = useDateLocale();
  const time = lastActive(t, locale, conversation.lastActivityAt);
  // 2026-09-21-f237a: the ROW says what the conversation is about, the DELETE says what the
  // person wrote — opposite preferences over the same two strings, on purpose. A row twenty-five
  // characters wide cannot show enough of an opening sentence to tell one conversation from
  // another; a confirmation that quoted a model-minted subject would ask someone to approve the
  // loss of something they have never seen under that name. Where only one of the two exists,
  // both fall back to it, so neither ever says "untitled" about a row that is showing a name.
  const title = conversation.subject ?? conversation.title ?? untitled(t, conversation);
  const written = conversation.title ?? conversation.subject ?? untitled(t, conversation);
  return (
    <div className="dl-row">
      <button
        type="button"
        data-testid={`dialog-conversation-${conversation.sessionId}`}
        aria-current={current ? "true" : undefined}
        onClick={() => onOpen(conversation.sessionId, conversation.openDialogId)}
        className="dl-conv"
      >
        {/* 2026-11-17-d762a: the full subject is the tooltip. 2026-12-07-0861: two lines, then the ellipsis. */}
        <span className="dl-conv-title" title={title}>{title}</span>
        {/* The facts as one muted line of text, the outcome in its colour — no chips. */}
        <span className="dl-conv-meta">
          {/* 2026-09-27-5c1eb: a conversation bound to a ticket says which one, the way the
              tracker spells it. 2026-12-07-0861: first, where no project name can push it out of view. */}
          {conversation.ticket && (
            <span data-testid={`dialog-conversation-ticket-${conversation.sessionId}`} className="mono">
              {conversation.ticket}
            </span>
          )}
          {showProject && (
            <span data-testid={`dialog-conversation-project-${conversation.sessionId}`}>{projectLabel(conversation.project)}</span>
          )}
          <span>{t("dialog.conversations.turns", { count: conversation.turns })}</span>
          <span>{time}</span>
          {filed && (
            <span data-testid="dialog-conversation-outcome" className={`dl-tone ${outcomeTone(conversation)}`}>
              {filed}
            </span>
          )}
        </span>
      </button>
      <button
        type="button"
        data-testid={`dialog-delete-${conversation.sessionId}`}
        aria-label={t("dialog.conversations.deleteNamed", { name: written })}
        title={t("dialog.conversations.deleteThis")}
        onClick={() => onDelete(conversation.sessionId)}
        className="d-conv-x"
      >
        ×
      </button>
    </div>
  );
}
