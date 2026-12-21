// 2026-12-20-7534f: the access log of every data-layer read and every connection call in a run. GET /api/data/access-log
// answers { entries, next }: newest first, one page, `next` the cursor of the following page or null. The server narrows a
// maker to the PoCs they act on.

import { getJson } from "@/lib/apiResponse";

export const ACCESS_LOG_PATH = "/config/access-log";

export interface AccessLogEntry {
  id: number;
  at: string;
  connection: string;
  environment: string | null;
  callerKind: "agent" | "app";
  principal: string | null;
  personName: string | null;
  runId: string | null;
  pocId: number | null;
  project: string | null;
  agentId: string | null;
  /** 2026-12-21-09b1a: test is a technical mail connection's scope Test read. */
  action: "describe" | "query" | "call" | "test";
  query: string | null;
  rowCount: number | null;
  outcome: "answered" | "refused";
  refusal: string | null;
  durationMs: number;
}

export interface AccessLogFilters {
  connection?: string;
  person?: string;
  poc?: string;
  project?: string;
  run?: string;
  outcome?: string;
  from?: string;
  to?: string;
}

export const ACCESS_LOG_FILTER_KEYS = ["connection", "person", "poc", "project", "run", "outcome", "from", "to"] as const;

export interface AccessLogPage {
  entries: AccessLogEntry[];
  next: number | null;
}

/** The route's query string: the filters set, then the cursor. */
export function accessLogQuery(filters: AccessLogFilters, cursor?: number | null): string {
  const params = new URLSearchParams();
  for (const key of ACCESS_LOG_FILTER_KEYS) {
    const value = filters[key]?.trim();
    if (value) params.set(key, value);
  }
  if (cursor) params.set("cursor", String(cursor));
  const text = params.toString();
  return text ? `?${text}` : "";
}

export function fetchAccessLog(filters: AccessLogFilters, cursor?: number | null, signal?: AbortSignal): Promise<AccessLogPage> {
  return getJson<AccessLogPage>(`/api/data/access-log${accessLogQuery(filters, cursor)}`, signal);
}

/** The dashboard page pre-filtered, for links from a run or a PoC. */
export function accessLogHref(filters: AccessLogFilters): string {
  return `${ACCESS_LOG_PATH}${accessLogQuery(filters)}`;
}
