import type { DeliveryTicket, DeliveryTimePart, DeliveryTimeSplit } from "@/lib/deliveryApi";
import type { T, TextKey } from "@/lib/i18n/translate";
import { ticketPath } from "@/lib/tickets/ticketAddress";
import { formatDuration, type Wording } from "./deliveryFormat";

// 2026-12-14-666cf: how the Delivery page words a row's runs — who started one, where its time went — and where a row
// leads: a ticket's page, or a PoC's.

export const TIME_PARTS: readonly DeliveryTimePart[] = ["llm", "sandbox", "waiting", "ciDeploy", "other"];

const PART_SECONDS: Readonly<Record<DeliveryTimePart, (s: DeliveryTimeSplit) => number>> = {
  llm: (s) => s.llmSeconds,
  sandbox: (s) => s.sandboxSeconds,
  waiting: (s) => s.waitingSeconds,
  ciDeploy: (s) => s.ciDeploySeconds,
  other: (s) => s.otherSeconds,
};

export const partSeconds = (split: DeliveryTimeSplit, part: DeliveryTimePart) => PART_SECONDS[part](split);

export const partLabel = (t: T, part: DeliveryTimePart) => t(`delivery.time.${part}`);

/** A run's split as one line, the parts that hold time only: "LLM thinking 12 min · Sandbox & tests 4 min". */
export function formatSplit(w: Wording, split: DeliveryTimeSplit): string {
  return TIME_PARTS.filter((p) => partSeconds(split, p) > 0)
    .map((p) => `${partLabel(w.t, p)} ${formatDuration(w, partSeconds(split, p))}`)
    .join(" · ");
}

const STARTERS = ["unknown", "pickup", "retrigger", "requested", "ticket_comment", "pull_request", "status_move", "series", "retry"] as const;

/** Who started a run: a known trigger in words, a person as the server named them. */
export function starterLabel(t: T, by: string): string {
  return (STARTERS as readonly string[]).includes(by) ? t(`delivery.starter.${by}` as TextKey) : by;
}

/** Where a row leads: its PoC's page, else its ticket's. */
export function rowPath(row: DeliveryTicket): string {
  return row.pocId !== null ? `/pocs/${row.pocId}` : ticketPath(row.project, row.ticketId);
}

/** What names a row before its title: the ticket id, or "PoC". */
export function rowName(t: T, row: DeliveryTicket): string {
  return row.pocId !== null ? t("delivery.kind.poc") : row.ticketId;
}

/** A row's unique key and test id stem. */
export const rowKey = (row: DeliveryTicket) => `${row.project}/${row.ticketId}`;
