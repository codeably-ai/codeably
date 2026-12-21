"use client";

import { useCallback, useEffect, useState } from "react";
import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { refusalIn } from "@/lib/apiResponse";
import { runPath } from "@/lib/runPath";
import { RefusalSurface } from "@/components/shell/RefusalSurface";
import { useDateLocale, useT } from "@/hooks/useT";
import {
  ACCESS_LOG_FILTER_KEYS,
  fetchAccessLog,
  type AccessLogEntry,
  type AccessLogFilters,
} from "@/lib/accessLogApi";
import { AccessLogFilterBar } from "./AccessLogFilterBar";

// 2026-12-20-7534f: the access log — every read of a connection, by a run's agent or a PoC app's person, answered or refused,
// newest first. The filter bar starts from the address (a run or a PoC page links here pre-filtered); "Older" reads the
// next page. Rows in the Changes view's card style: what was read as the name, who and when below, the outcome as the badge.

function filtersFrom(params: URLSearchParams | null): AccessLogFilters {
  const filters: AccessLogFilters = {};
  for (const key of ACCESS_LOG_FILTER_KEYS) {
    const value = params?.get(key);
    if (value) filters[key] = value;
  }
  return filters;
}

export function AccessLogPage() {
  const t = useT();
  const params = useSearchParams();
  const [filters, setFilters] = useState<AccessLogFilters>(() => filtersFrom(params));
  const [entries, setEntries] = useState<AccessLogEntry[]>([]);
  const [next, setNext] = useState<number | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<Error | null>(null);

  const load = useCallback(async (applied: AccessLogFilters, cursor: number | null, signal?: AbortSignal) => {
    setLoading(true);
    setError(null);
    try {
      const page = await fetchAccessLog(applied, cursor, signal);
      setEntries((shown) => (cursor ? [...shown, ...page.entries] : page.entries));
      setNext(page.next);
    } catch (err) {
      if ((err as Error).name !== "AbortError") setError(err as Error);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    void load(filters, null, controller.signal);
    return () => controller.abort();
  }, [filters, load]);

  const refusal = refusalIn(error);
  return (
    <div className="mock-shell mock-config" data-testid="access-log">
      <main className="main">
        <div className="m-head">
          <div className="mt">
            <h1>{t("accessLog.title")}</h1>
            <div className="msub">{t("accessLog.sub")}</div>
          </div>
        </div>
        <AccessLogFilterBar value={filters} onApply={setFilters} />
        {refusal ? <RefusalSurface refusal={refusal} surface={t("accessLog.surface")} />
          : error ? <div className="empty" data-testid="access-log-error" style={{ color: "var(--bad)" }}>{error.message}</div>
          : <AccessLogRows entries={entries} loading={loading} />}
        {next !== null && !loading && (
          <button type="button" className="btn sm" data-testid="access-log-older" onClick={() => void load(filters, next)}>
            {t("accessLog.older")}
          </button>
        )}
      </main>
    </div>
  );
}

function AccessLogRows({ entries, loading }: { entries: AccessLogEntry[]; loading: boolean }) {
  const t = useT();
  if (loading && entries.length === 0) return <div className="empty">{t("accessLog.loading")}</div>;
  if (entries.length === 0) {
    return <div className="empty" data-testid="access-log-empty"><div className="ei">◔</div>{t("accessLog.empty")}</div>;
  }
  return <div className="list" data-testid="access-log-rows">{entries.map((e) => <AccessLogRow key={e.id} entry={e} />)}</div>;
}

function AccessLogRow({ entry: e }: { entry: AccessLogEntry }) {
  const t = useT();
  const locale = useDateLocale();
  const who = e.callerKind === "app" ? e.personName ?? e.principal ?? "?" : e.agentId ?? t("accessLog.agent");
  return (
    <div className="ecard" style={{ cursor: "default" }} data-testid={`access-log-entry-${e.id}`}>
      <div className="ec-top">
        <div className="ec-ic">{e.outcome === "refused" ? "✕" : "⇄"}</div>
        <div>
          <div className="ec-name sans">
            {e.connection}{e.environment ? ` · ${e.environment}` : ""} · {e.action}
            {e.rowCount !== null && ` · ${t("accessLog.rows", { count: e.rowCount })}`}
          </div>
          {e.query && <div className="ec-sub mono" data-testid={`access-log-query-${e.id}`}>{e.query}</div>}
          {e.refusal && <div className="ec-sub" style={{ color: "var(--bad)" }} data-testid={`access-log-refusal-${e.id}`}>{e.refusal}</div>}
          <div className="ec-sub">
            {t("accessLog.by")} <b>{who}</b>
            {e.runId && <> · <Link href={runPath(e.runId)}>{e.runId}</Link></>}
            {e.pocId !== null && <> · <Link href={`/pocs/${e.pocId}`}>{t("accessLog.poc", { id: e.pocId })}</Link></>}
            {e.project && <> · {e.project}</>}
            {" · "}{new Date(e.at).toLocaleString(locale)} · {e.durationMs} ms
          </div>
        </div>
        <div className="ec-right">
          <span className="tybadge" data-testid={`access-log-outcome-${e.id}`}>{t(e.outcome === "refused" ? "accessLog.refused" : "accessLog.answered")}</span>
        </div>
      </div>
    </div>
  );
}
