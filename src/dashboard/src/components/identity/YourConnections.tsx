"use client";

import { useCallback, useEffect, useState } from "react";
import type { DelegatedGrant } from "@/lib/delegatedConnectionsApi";
import { connectDelegated, fetchDelegatedGrants, revokeGrant, withdrawPoc } from "@/lib/delegatedConnectionsApi";
import { requestMailboxAccess } from "@/lib/connectionRequestsApi";
import { useDateLocale, useT } from "@/hooks/useT";
import { OwnConnectionRequests } from "./OwnConnectionRequests";

// 2026-12-20-7534d: Your connections — the delegated grants the signed-in person holds: what each reads, whether it still
// works, when it was last used and which PoCs they allowed to read it with their access. They connect again, withdraw a
// PoC, or revoke the grant, which removes its consents and its token with it. 2026-12-21-09b1b: a grant whose latest read
// Exchange refused offers Request access per PoC, and the person's own requests show their state and the admin's note.

export function YourConnections() {
  const t = useT();
  const [grants, setGrants] = useState<DelegatedGrant[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState<string | null>(null);
  const [asked, setAsked] = useState(0);

  const load = useCallback(async () => {
    try {
      setGrants(await fetchDelegatedGrants());
    } catch (err) {
      setError(reason(err));
    }
  }, []);
  useEffect(() => void load(), [load]);

  const act = async (key: string, run: () => Promise<void>) => {
    setBusy(key);
    setError(null);
    try {
      await run();
      await load();
      setAsked((n) => n + 1);
    } catch (err) {
      setError(reason(err));
    } finally {
      setBusy(null);
    }
  };

  return (
    <section className="idn-card idn-connections" data-testid="identity-connections">
      <h2 className="idn-head">{t("identity.connections.title")}</h2>
      <p className="idn-note">{t("identity.connections.sub")}</p>
      {error && <p className="idn-error" data-testid="identity-connections-error">{error}</p>}
      {grants === null ? (
        <p className="idn-note">{t("identity.connections.loading")}</p>
      ) : grants.length === 0 ? (
        <p className="idn-note" data-testid="identity-connections-none">{t("identity.connections.none")}</p>
      ) : (
        <GrantRows grants={grants} busy={busy} onAct={(key, run) => void act(key, run)} />
      )}
      <OwnConnectionRequests reload={asked} />
    </section>
  );
}

function GrantRows({ grants, busy, onAct }: {
  grants: DelegatedGrant[];
  busy: string | null;
  onAct: (key: string, run: () => Promise<void>) => void;
}) {
  const t = useT();
  const locale = useDateLocale();
  const when = (at: string | null) => (at ? new Date(at).toLocaleString(locale) : t("identity.connections.never"));
  return (
    <table className="idn-table w-full text-sm" data-testid="identity-connection-rows">
      <thead>
        <tr className="text-left text-[var(--color-ink-mid)]">
          <th>{t("identity.connections.col.connection")}</th>
          <th>{t("identity.connections.col.state")}</th>
          <th>{t("identity.connections.col.lastUsed")}</th>
          <th>{t("identity.connections.col.pocs")}</th>
          <th />
        </tr>
      </thead>
      <tbody>
        {grants.map((g) => (
          <tr key={g.id} data-testid={`connection-row-${g.id}`}>
            <td>
              {g.connection}
              <div className="idn-note">{g.mailbox ?? t("identity.connections.ownMailbox")}</div>
              {g.mailboxRefused && <div className="idn-note" data-testid={`connection-refused-${g.id}`}>{t("identity.connections.refused")}</div>}
            </td>
            <td><span className="idn-state" data-state={g.state}>{t(g.state === "live" ? "identity.connections.live" : "identity.connections.expired")}</span></td>
            <td>{when(g.lastUsed)}</td>
            <td>
              {g.pocs.length === 0 ? <span className="idn-empty">{t("identity.connections.noPocs")}</span> : (
                <span className="idn-chips">
                  {g.pocs.map((p) => (
                    <span key={p.pocId} className="idn-chip" data-testid={`connection-poc-${g.id}-${p.pocId}`}>
                      {p.title}
                      <button type="button" className="btn" disabled={busy !== null} data-testid={`connection-withdraw-${g.id}-${p.pocId}`}
                        aria-label={t("identity.connections.withdraw", { poc: p.title })}
                        onClick={() => onAct(`w-${g.id}-${p.pocId}`, () => withdrawPoc(g.connection, p.pocId))}>×</button>
                      {g.mailboxRefused && (
                        <button type="button" className="btn" disabled={busy !== null} data-testid={`connection-request-${g.id}-${p.pocId}`}
                          onClick={() => onAct(`q-${g.id}-${p.pocId}`, () => requestMailboxAccess(g.connection, p.pocId))}>
                          {t("identity.connections.request")}
                        </button>
                      )}
                    </span>
                  ))}
                </span>
              )}
            </td>
            <td>
              <span className="idn-acts">
                {g.state === "expired" && (
                  <button type="button" className="btn" disabled={busy !== null} data-testid={`connection-connect-${g.id}`}
                    onClick={() => onAct(`c-${g.id}`, () => connectDelegated(g.connection))}>{t("identity.connections.connect")}</button>
                )}
                <button type="button" className="btn" disabled={busy !== null} data-testid={`connection-revoke-${g.id}`}
                  onClick={() => onAct(`r-${g.id}`, () => revokeGrant(g.id))}>{t("identity.connections.revoke")}</button>
              </span>
            </td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}

function reason(err: unknown): string {
  const stated = (err as { reason?: string | null }).reason;
  return stated ?? (err instanceof Error ? err.message : String(err));
}
