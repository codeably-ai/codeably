"use client";

import { useEffect, useState } from "react";
import { fetchOwnConnectionRequests, type ConnectionAccessRequest } from "@/lib/connectionRequestsApi";
import { useT } from "@/hooks/useT";

/** 2026-12-21-09b1b: the mailbox access requests the signed-in person filed — their state and the admin's note. */
export function OwnConnectionRequests({ reload }: { reload: number }) {
  const t = useT();
  const [requests, setRequests] = useState<ConnectionAccessRequest[]>([]);
  useEffect(() => {
    const abort = new AbortController();
    fetchOwnConnectionRequests(abort.signal).then(setRequests, () => setRequests([]));
    return () => abort.abort();
  }, [reload]);
  if (requests.length === 0) return null;
  return (
    <div data-testid="identity-connection-requests">
      <h3 className="idn-head">{t("identity.connections.requests")}</h3>
      <ul>
        {requests.map((r) => (
          <li key={r.id} data-testid={`identity-connection-request-${r.id}`} data-state={r.state}>
            {t("identity.connections.requestLine", { connection: r.connection, mailbox: r.mailbox, state: t(`connectionRequests.state.${r.state}`) })}
            {r.note && <span className="idn-note"> {r.note}</span>}
          </li>
        ))}
      </ul>
    </div>
  );
}
