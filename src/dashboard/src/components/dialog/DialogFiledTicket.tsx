"use client";

import { useId, useState } from "react";
import { useT } from "@/hooks/useT";
import type { FiledWork, FiledWorkTicket, SpecDialogFiledStart } from "@/types/spec-dialog";
import { DialogFiledRuns } from "./DialogFiledRuns";
import { filedCost, filedSentence, filedStatus } from "./filedCard";

// 2026-09-25-c4a6: one ticket in the pane — its name, what it became, and the work on it. Lifted
// out of DialogFiledPanel because the rows no longer all come from a FILING: a conversation bound
// to a ticket it did not file has a row of its own, and both are drawn the same way.
// 2026-09-17-042em: a ticket is named by its KEY, with its title beside it and the tracker's page
// behind both — a column of web urls differing in their last few digits is the one part of them
// nobody reads. A row with no key reads by its reference, as a filing written before that spec
// always did, and a bound ticket reads by the tracker's own id.
// 2026-12-14-666cg: one compact card — the name and a status word, one sentence, and '▸ N runs · $x.xx', which unfolds
// the runs as they were drawn before. The status word and the sentence took the place of the start line (state — reason):
// the state is the word when no run has taken the ticket up, and the reason is the sentence when nothing more pressing
// is. The runs stay in the page while folded (hidden).

/** What a filing's push row and the read's own row both carry — enough to name the ticket. */
export type NamedTicket = {
  reference: string;
  key?: string | null;
  title: string;
  start?: SpecDialogFiledStart | null;
};

export function DialogFiledTicket({
  ticket,
  work,
}: {
  ticket: NamedTicket;
  work: FiledWork | null;
}) {
  const t = useT();
  const row = work?.tickets.find((read) => read.reference === ticket.reference) ?? null;
  const facts = { start: startOf(work, ticket), runs: row?.runs ?? [], handback: row?.handback ?? null };
  const status = filedStatus(t, facts);
  const sentence = filedSentence(t, facts);
  return (
    <div className="dl-filed-card" data-testid={`dialog-filed-card-${ticket.reference}`}>
      <div className="dl-filed-head">
        <Named ticket={ticket} />
        {status && <span className="dl-filed-status" data-testid={`dialog-filed-status-${ticket.reference}`}>{status}</span>}
      </div>
      {sentence && <p className="dl-filed-line" data-testid={`dialog-filed-line-${ticket.reference}`}>{sentence}</p>}
      {row && <Runs row={row} />}
    </div>
  );
}

/** The runs behind '▸ N runs · $x.xx', folded until it is clicked. */
function Runs({ row }: { row: FiledWorkTicket }) {
  const t = useT();
  const [open, setOpen] = useState(false);
  const id = useId();
  // A hand-back with no run is said by the card's sentence already.
  if (row.runs.length === 0) return null;
  return (
    <>
      <button type="button" className="dl-filed-toggle" aria-expanded={open} aria-controls={id}
        data-testid={`dialog-filed-toggle-${row.reference}`} onClick={() => setOpen(!open)}>
        {open ? "▾" : "▸"} {t("dialog.filed.runs", { count: row.runs.length, cost: filedCost(row.runs) })}
      </button>
      <div id={id} hidden={!open}>
        {/* The hand-back is the card's sentence already. */}
        <Work work={{ dialogId: "", tickets: [{ ...row, handback: null }] }} reference={row.reference} />
      </div>
    </>
  );
}

// The read answers for the same tickets the pane names, so a ticket is matched by the one thing
// both carry. A read that has not come back yet, or an older one, simply shows nothing.
function Work({ work, reference }: { work: FiledWork | null; reference: string }) {
  const row = work?.tickets.find((ticket) => ticket.reference === reference);
  if (!row) return null;
  return <DialogFiledRuns runs={row.runs} handback={row.handback} reference={reference} />;
}

// 2026-09-22-9519: THE READ ANSWERS FIRST. The push is what filing said at filing time and it is
// never sent again, so a ticket the conversation withdrew afterwards would have gone on saying it
// was started until someone reloaded the page. The read is refetched on the nudge the withdrawal
// sends, and it carries the same start state — so it is the one that is rendered, with the push
// behind it for the moment before the first read comes back.
function startOf(work: FiledWork | null, ticket: NamedTicket): SpecDialogFiledStart | null {
  const row = work?.tickets.find((read) => read.reference === ticket.reference);
  return row?.start ?? ticket.start ?? null;
}


// The key and the title, linked to the tracker wherever the reference is a web URL — and plain
// text where it is not, because a bare reference is not a link and must not read as one. A bound
// ticket's reference is the tracker's own id, which is exactly that case: the domain ticket
// carries no url, so there is no page to send a reader to.
function Named({ ticket }: { ticket: NamedTicket }) {
  const name = ticket.key ?? ticket.reference;
  const body = (
    <>
      <span className="fv">{name}</span>
      <span className="ml-2 dsh-body">{ticket.title}</span>
    </>
  );
  if (!/^https?:\/\//.test(ticket.reference)) return <div className="text-ink">{body}</div>;
  return (
    <a href={ticket.reference} target="_blank" rel="noreferrer" className="d-link">
      {body}
    </a>
  );
}
