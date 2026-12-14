import { getJson } from "@/lib/apiResponse";
import type { TicketServerBucket } from "@/types/tickets";

// 2026-10-25-0099c: GET /api/delivery (DeliveryView and the records under it in AgentSmith.Server/Models, camelCase)
// — a day, week or month of ticket work in the caller's projects. A figure over nothing is null, never 0.
// 2026-12-14-666cf: filtered by search, kind, outcome, project, starter and a date range; PoC rows, the chips' counts
// and where the time went.

export type DeliveryPeriod = "day" | "week" | "month";

/** The period the answer covers: one of the periods, or a from/to range. */
export type DeliveryAnswerPeriod = DeliveryPeriod | "range";

export type DeliveryKind = "code" | "spec" | "poc";

export type DeliveryOutcome = "running" | "queued" | "waiting" | "delivered" | "shortfall" | "cancelled" | "failed";

export interface DeliveryFigures {
  ticketsWorked: number;
  attempts: number;
  merged: number;
  mergeRate: number | null;
  medianTimeToMergeSeconds: number | null;
  reworkPerTicket: number | null;
  spendUsd: number;
  costPerMergedUsd: number | null;
  agentSeconds: number;
}

/** 2026-12-14-666cf: where a run's (or a row's, or the span's) time went, in seconds. */
export interface DeliveryTimeSplit {
  llmSeconds: number;
  sandboxSeconds: number;
  waitingSeconds: number;
  ciDeploySeconds: number;
  otherSeconds: number;
  totalSeconds: number;
  /** The largest part: llm, sandbox, waiting, ciDeploy or other; null when nothing was counted. */
  largest: DeliveryTimePart | null;
}

export type DeliveryTimePart = "llm" | "sandbox" | "waiting" | "ciDeploy" | "other";

export interface DeliveryAttempt {
  runId: string;
  startedAt: string;
  finishedAt: string | null;
  seconds: number;
  outcome: DeliveryOutcome;
  /** The run's EndKind, else its status word; null while it has not ended. */
  cause: string | null;
  rework: boolean;
  costUsd: number;
  specsDone: number;
  specsTotal: number;
  /** code, poc-deploy or poc-publish. */
  pipeline: string;
  kind: DeliveryKind;
  /** The person who started it, else the trigger that did. */
  startedBy: string;
  split: DeliveryTimeSplit;
}

/** 2026-12-14-666cf: a run that adds cost and time to its row without being an attempt (spec-derive, poc-build). */
export interface DeliveryContribution {
  runId: string;
  pipeline: string;
  kind: DeliveryKind;
  startedAt: string;
  finishedAt: string | null;
  seconds: number;
  costUsd: number;
  startedBy: string;
  split: DeliveryTimeSplit;
}

export interface DeliveryTicket {
  project: string;
  ticketId: string;
  title: string | null;
  /** The bucket the ticket list shows it in; null when the list did not reach it. */
  bucket: TicketServerBucket | null;
  mergedAt: string | null;
  attempts: DeliveryAttempt[];
  specsDone: number;
  specsTotal: number;
  specTitles: string[];
  repos: string[];
  agentSeconds: number;
  wallSeconds: number;
  costUsd: number;
  lastActivityAt: string;
  /** code, spec (a ticket with spec derivations only) or poc; a poc row's ticketId is 'poc:<id>'. */
  kind: DeliveryKind;
  contributing: DeliveryContribution[];
  split: DeliveryTimeSplit;
  pocId: number | null;
}

export interface DeliveryProject {
  project: string;
  tickets: number;
  merged: number;
  mergeRate: number | null;
  costPerMergedUsd: number | null;
  medianAttemptSeconds: number | null;
}

export interface DeliveryEndCause {
  cause: string;
  count: number;
}

export interface DeliveryChip {
  value: string;
  count: number;
}

/** The chips with their counts, each dimension counted under the others' selections. */
export interface DeliveryFacets {
  kinds: DeliveryChip[];
  outcomes: DeliveryChip[];
  projects: DeliveryChip[];
  startedBy: DeliveryChip[];
}

/** The filter the answer applied, as the server echoes it. */
export interface DeliveryAppliedFilter {
  q: string | null;
  kinds: string[];
  outcomes: string[];
  projects: string[];
  startedBy: string[];
  from: string | null;
  to: string | null;
}

export interface DeliveryView {
  period: DeliveryAnswerPeriod;
  from: string;
  to: string;
  /** The projects the caller may read — the chips. */
  projects: string[];
  current: DeliveryFigures;
  previous: DeliveryFigures;
  slots: DeliveryFigures[];
  endCauses: DeliveryEndCause[];
  byProject: DeliveryProject[];
  tickets: DeliveryTicket[];
  truncated: boolean;
  filter: DeliveryAppliedFilter;
  facets: DeliveryFacets;
  time: DeliveryTimeSplit;
}

/** 2026-12-14-666cf: what the page asks for — its period, the filters and an optional from/to range (UTC dates). */
export interface DeliveryRequest {
  period: DeliveryPeriod;
  offset: number;
  q: string;
  kinds: readonly string[];
  outcomes: readonly string[];
  projects: readonly string[];
  startedBy: readonly string[];
  from: string | null;
  to: string | null;
}

/** 2026-11-12-aeddb: offset is whole periods back from the current one; 0 is not sent. 2026-12-14-666cf: and every
 * filter, an empty one not sent; a from/to range wins over the period on the server. */
export function deliveryPath(request: DeliveryRequest): string {
  const query = new URLSearchParams({ period: request.period });
  if (request.offset > 0) query.set("offset", String(request.offset));
  for (const project of request.projects) query.append("project", project);
  if (request.q.trim() !== "") query.set("q", request.q.trim());
  for (const kind of request.kinds) query.append("kind", kind);
  for (const outcome of request.outcomes) query.append("outcome", outcome);
  for (const by of request.startedBy) query.append("startedBy", by);
  if (request.from && request.to) {
    query.set("from", request.from);
    query.set("to", request.to);
  }
  return `/api/delivery?${query.toString()}`;
}

export async function fetchDelivery(request: DeliveryRequest, signal?: AbortSignal): Promise<DeliveryView> {
  return getJson<DeliveryView>(deliveryPath(request), signal);
}
