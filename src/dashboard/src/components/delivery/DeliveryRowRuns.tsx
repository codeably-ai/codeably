import Link from "next/link";
import type { DeliveryAttempt, DeliveryContribution, DeliveryTicket } from "@/lib/deliveryApi";
import { useLanguage } from "@/hooks/useT";
import { runPath } from "@/lib/runPath";
import { causeHelp, causeLabel, formatAt, formatUsd, outcomeLabel, wording, type Wording } from "@/lib/delivery/deliveryFormat";
import { formatSplit, rowName, rowPath, starterLabel } from "@/lib/delivery/deliveryRuns";

// 2026-12-14-666cf: one row's runs, oldest first — each attempt with its outcome, the reason in plain words, its
// pipeline, who started it, when, where its time went, its cost and a link to the run; and the runs that only added
// cost and time (spec derivations, PoC build turns).

const TONE: Readonly<Record<string, string>> = { delivered: "ok", shortfall: "ok", failed: "bad", running: "run", queued: "run", waiting: "person" };

export function DeliveryRowRuns({ row }: { row: DeliveryTicket }) {
  const w = wording(useLanguage());
  const { t } = w;
  return (
    <div className="runs" data-testid={`delivery-runs-${row.ticketId}`}>
      <div className="runs-head">
        <b>{rowName(t, row)} {row.title} · {t("delivery.tickets.runs", { count: row.attempts.length + row.contributing.length })}</b>
        <Link href={rowPath(row)}>{row.pocId === null ? t("delivery.tickets.openTicket") : t("delivery.tickets.openPoc")} →</Link>
      </div>
      {row.attempts.map((a, i) => <AttemptLine key={a.runId} attempt={a} index={i + 1} w={w} />)}
      {row.contributing.map((c) => <ContributionLine key={c.runId} run={c} w={w} />)}
    </div>
  );
}

function AttemptLine({ attempt, index, w }: { attempt: DeliveryAttempt; index: number; w: Wording }) {
  const { t } = w;
  const why = attempt.cause ? causeHelp(t, attempt.cause) ?? causeLabel(t, attempt.cause) : null;
  return (
    <div className="run" data-testid={`delivery-run-${attempt.runId}`}>
      <span className="mono n">#{index}</span>
      <span><span className={`pill ${TONE[attempt.outcome] ?? "plain"}`}>{outcomeLabel(t, attempt.outcome)}</span></span>
      <span className="why">
        {why ?? outcomeLabel(t, attempt.outcome)}
        <small>{attempt.pipeline}{attempt.rework ? ` · ${t("delivery.run.rework")}` : ""} · {t("delivery.run.startedBy", { who: starterLabel(t, attempt.startedBy) })} · {when(attempt.startedAt, attempt.finishedAt)}</small>
      </span>
      <span className="mono split">{formatSplit(w, attempt.split)}</span>
      <span className="num">{formatUsd(w, attempt.costUsd)}</span>
      <Link href={runPath(attempt.runId)}>{t("delivery.run.open")} →</Link>
    </div>
  );
}

function ContributionLine({ run, w }: { run: DeliveryContribution; w: Wording }) {
  const { t } = w;
  return (
    <div className="run" data-testid={`delivery-run-${run.runId}`}>
      <span className="mono n">+</span>
      <span><span className="pill plain">{run.pipeline}</span></span>
      <span className="why">
        {t("delivery.run.adds")}
        <small>{t("delivery.run.startedBy", { who: starterLabel(t, run.startedBy) })} · {when(run.startedAt, run.finishedAt)}</small>
      </span>
      <span className="mono split">{formatSplit(w, run.split)}</span>
      <span className="num">{formatUsd(w, run.costUsd)}</span>
      <Link href={runPath(run.runId)}>{t("delivery.run.open")} →</Link>
    </div>
  );
}

const when = (from: string, to: string | null) => `${formatAt(from)} → ${to ? formatAt(to) : "…"}`;
