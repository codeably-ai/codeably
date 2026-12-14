"use client";

import { Fragment, useState } from "react";
import Link from "next/link";
import type { DeliveryTicket } from "@/lib/deliveryApi";
import { useLanguage } from "@/hooks/useT";
import { formatAt, formatDuration, formatUsd, formatWork, outcomeLabel, wording, type Wording } from "@/lib/delivery/deliveryFormat";
import { rowKey, rowName, rowPath } from "@/lib/delivery/deliveryRuns";
import { bucketLabel, bucketTone } from "./bucketPill";
import { DeliveryRowRuns } from "./DeliveryRowRuns";

// 2026-10-25-0099c: the period's tickets, latest activity first; a row opens the ticket's page.
// 2026-12-14-666cf: and the PoCs; a column head sorts (attempts, agent time, cost, last activity), a row opens its runs
// beneath it, and the id stays the link to the ticket or the PoC.

type SortKey = "attempts" | "agent" | "cost" | "last";

const SORTS: Readonly<Record<SortKey, (row: DeliveryTicket) => number>> = {
  attempts: (row) => row.attempts.length,
  agent: (row) => row.agentSeconds,
  cost: (row) => row.costUsd,
  last: (row) => Date.parse(row.lastActivityAt),
};

const COLUMNS = 10;

export function DeliveryTickets({ tickets }: { tickets: DeliveryTicket[] }) {
  const w = wording(useLanguage());
  const { t } = w;
  const [sort, setSort] = useState<{ key: SortKey; dir: 1 | -1 }>({ key: "last", dir: -1 });
  const [open, setOpen] = useState<string | null>(null);
  const sorted = [...tickets].sort((a, b) => (SORTS[sort.key](a) - SORTS[sort.key](b)) * sort.dir);
  const head = (key: SortKey, label: string) => (
    <th className="num" aria-sort={sort.key === key ? (sort.dir < 0 ? "descending" : "ascending") : undefined}>
      <button type="button" className="sortb" data-testid={`delivery-sort-${key}`}
        onClick={() => setSort({ key, dir: sort.key === key ? (-sort.dir as 1 | -1) : -1 })}>
        {label} {sort.key === key ? (sort.dir < 0 ? "↓" : "↑") : ""}
      </button>
    </th>
  );
  return (
    <section className="panel" aria-labelledby="delivery-tk" data-testid="delivery-tickets">
      <div className="panel-head">
        <h2 id="delivery-tk">{t("delivery.col.tickets")}</h2>
        <span className="sub">{t("delivery.tickets.sub")}</span>
      </div>
      <div className="tbl-scroll">
        <table>
          <thead>
            <tr>
              <th>{t("delivery.col.ticket")}</th><th>{t("delivery.col.project")}</th><th>{t("delivery.col.kind")}</th>
              <th>{t("delivery.col.outcome")}</th><th>{t("delivery.col.work")}</th>
              {head("attempts", t("delivery.col.attempts"))}<th className="num">{t("delivery.col.specs")}</th>
              {head("agent", t("delivery.col.agentTime"))}{head("cost", t("delivery.col.cost"))}{head("last", t("delivery.col.lastActivity"))}
            </tr>
          </thead>
          <tbody>
            {sorted.length === 0 && <tr><td colSpan={COLUMNS} className="sub">{t("delivery.tickets.empty")}</td></tr>}
            {sorted.map((row) => {
              const key = rowKey(row);
              const isOpen = open === key;
              return (
                <Fragment key={key}>
                  <Row row={row} w={w} isOpen={isOpen} onToggle={() => setOpen(isOpen ? null : key)} />
                  {isOpen && (
                    <tr className="runs-row"><td colSpan={COLUMNS}><DeliveryRowRuns row={row} /></td></tr>
                  )}
                </Fragment>
              );
            })}
          </tbody>
        </table>
      </div>
    </section>
  );
}

function Row({ row, w, isOpen, onToggle }: { row: DeliveryTicket; w: Wording; isOpen: boolean; onToggle: () => void }) {
  const { t } = w;
  return (
    <tr className="row" data-testid={`delivery-ticket-${row.ticketId}`} aria-expanded={isOpen} onClick={onToggle}>
      <td>
        <button type="button" className="caret" aria-expanded={isOpen} data-testid={`delivery-expand-${row.ticketId}`}
          aria-label={t("delivery.tickets.expand", { row: rowName(t, row) })} onClick={(e) => { e.stopPropagation(); onToggle(); }}>
          {isOpen ? "▾" : "▸"}
        </button>{" "}
        <Link href={rowPath(row)} onClick={(e) => e.stopPropagation()}><b>{rowName(t, row)}</b> {row.title}</Link>
      </td>
      <td className="mono">{row.pocId === null ? row.project : ""}</td>
      <td>{t(`delivery.kind.${row.kind}`)}</td>
      <td><Standing row={row} w={w} /></td>
      <td className="did">{formatWork(t, row.specTitles, row.repos)}</td>
      <td className="num">{row.attempts.length}</td>
      <td className="num">{row.specsDone}/{row.specsTotal}</td>
      <td className="num">{formatDuration(w, row.agentSeconds)}</td>
      <td className="num">{formatUsd(w, row.costUsd)}</td>
      <td className="mono nowrap">{formatAt(row.lastActivityAt)}</td>
    </tr>
  );
}

/** A ticket's bucket as the Tickets page names it; a PoC's deploy, else its newest attempt's outcome. */
function Standing({ row, w }: { row: DeliveryTicket; w: Wording }) {
  if (row.pocId === null) return <span className={`pill ${bucketTone(row.bucket)}`}>{bucketLabel(w.t, row.bucket)}</span>;
  if (row.mergedAt) return <span className="pill ok">{w.t("delivery.tickets.deployed")}</span>;
  const newest = row.attempts.at(-1);
  return <span className="pill plain">{newest ? outcomeLabel(w.t, newest.outcome) : "-"}</span>;
}
