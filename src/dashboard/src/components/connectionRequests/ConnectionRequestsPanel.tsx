"use client";

import { useCallback, useEffect, useState } from "react";
import { answerConnectionRequest, fetchConnectionRequests, type ConnectionAccessRequest } from "@/lib/connectionRequestsApi";
import { CopyableSteps } from "@/components/config/CopyableSteps";
import { useDateLocale, useT } from "@/hooks/useT";

// 2026-12-21-09b1b: Settings → Connections → Requests (connections.write). Mailbox rights codeably cannot grant, each with
// the exact PowerShell an admin runs outside codeably; open ones first. Done sets the state only, Decline closes the request;
// either may carry a note the requester reads on Your connections.

export function ConnectionRequestsPanel() {
  const t = useT();
  const [requests, setRequests] = useState<ConnectionAccessRequest[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const load = useCallback(async (signal?: AbortSignal) => {
    try {
      setRequests((await fetchConnectionRequests(signal)).requests);
    } catch (err) {
      if (!signal?.aborted) setError(reason(err));
    }
  }, []);
  useEffect(() => {
    const abort = new AbortController();
    void load(abort.signal);
    return () => abort.abort();
  }, [load]);
  const answer = async (id: number, kind: "done" | "decline", note: string) => {
    setError(null);
    try {
      await answerConnectionRequest(id, kind, note.trim() || null);
      await load();
    } catch (err) {
      setError(reason(err));
    }
  };
  return (
    <div className="mock-shell mock-config" data-testid="connection-requests">
      <main className="main">
        <div className="m-head">
          <div className="mt">
            <h1>{t("connectionRequests.title")}</h1>
            <div className="msub">{t("connectionRequests.sub")}</div>
          </div>
        </div>
        {error && <div className="empty" role="alert" data-testid="connection-requests-error" style={{ color: "var(--bad)" }}>{error}</div>}
        {requests === null ? <div className="empty">{t("connectionRequests.loading")}</div>
          : requests.length === 0 ? <div className="empty" data-testid="connection-requests-empty">{t("connectionRequests.empty")}</div>
          : <div className="list">{requests.map((r) => <RequestCard key={r.id} request={r} onAnswer={answer} />)}</div>}
      </main>
    </div>
  );
}

function RequestCard({ request: r, onAnswer }: {
  request: ConnectionAccessRequest;
  onAnswer: (id: number, kind: "done" | "decline", note: string) => Promise<void>;
}) {
  const t = useT();
  const locale = useDateLocale();
  const [note, setNote] = useState("");
  return (
    <div className="ecard" style={{ cursor: "default" }} data-testid={`connection-request-${r.id}`} data-state={r.state}>
      <div className="ec-top">
        <strong>{t("connectionRequests.asked", { requester: r.requester, mailbox: r.mailbox, connection: r.connection, poc: r.pocId })}</strong>
        <span className="help"> {new Date(r.at).toLocaleString(locale)} · {t(`connectionRequests.state.${r.state}`)}</span>
      </div>
      <CopyableSteps steps={r.steps} testId={`connection-request-steps-${r.id}`} />
      {r.state === "open" ? (
        <div className="flex gap-2">
          <input className="input" value={note} placeholder={t("connectionRequests.note")} aria-label={t("connectionRequests.note")}
            data-testid={`connection-request-note-${r.id}`} onChange={(e) => setNote(e.target.value)} />
          <button type="button" className="btn primary" data-testid={`connection-request-done-${r.id}`}
            onClick={() => void onAnswer(r.id, "done", note)}>{t("connectionRequests.done")}</button>
          <button type="button" className="btn" data-testid={`connection-request-decline-${r.id}`}
            onClick={() => void onAnswer(r.id, "decline", note)}>{t("connectionRequests.decline")}</button>
        </div>
      ) : r.note && <p className="help" data-testid={`connection-request-answer-${r.id}`}>{r.note}</p>}
    </div>
  );
}

function reason(err: unknown): string {
  const stated = (err as { reason?: string | null }).reason;
  return stated ?? (err instanceof Error ? err.message : String(err));
}
