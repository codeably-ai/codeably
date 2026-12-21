"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { useT } from "@/hooks/useT";
import { useCallerIdentity } from "@/hooks/useCallerIdentity";
import { getPocConnections, putPocConnections, type ConnectionChoice } from "@/lib/connectionsApi";
import { actRefusal } from "./actRefusal";
import { accessLogHref } from "@/lib/accessLogApi";

// 2026-12-20-7534b: the connections a PoC holds. Every choice the caller may see is a checkbox; one
// the caller may not add (owner rule) is shown checked while held and can be unchecked, not re-added.
// Save replaces the whole list. A caller the server refuses the read (403) or a PoC it does not know
// (404) sees no panel. Whoever reads the config gets a link to the connection list.

export const CONNECTIONS_LIST_HREF = "/config/mcp-servers";

export function ConnectionsPanel({ pocId }: { pocId: number }) {
  const t = useT();
  const { identity } = useCallerIdentity();
  const [choices, setChoices] = useState<ConnectionChoice[] | null>(null);
  const [chosen, setChosen] = useState<Set<string>>(new Set());
  const [busy, setBusy] = useState(false);
  const [refusal, setRefusal] = useState<string | null>(null);
  const [saved, setSaved] = useState(false);

  const show = (next: ConnectionChoice[]) => {
    setChoices(next);
    setChosen(new Set(next.filter((c) => c.assigned).map((c) => c.name)));
  };

  useEffect(() => {
    const controller = new AbortController();
    getPocConnections(pocId, controller.signal)
      .then((read) => (read.status === "ok" ? show(read.connections) : setChoices(null)))
      .catch((err: Error) => { if (err.name !== "AbortError") setRefusal(actRefusal(t, err)); });
    return () => controller.abort();
  }, [pocId, t]);

  if (!choices) {
    return refusal ? <p className="poc-meta" role="alert" data-testid="poc-connections-refusal">{refusal}</p> : null;
  }

  const toggle = (name: string) => {
    setSaved(false);
    setChosen((current) => {
      const next = new Set(current);
      if (next.has(name)) next.delete(name);
      else next.add(name);
      return next;
    });
  };

  const save = async () => {
    setBusy(true);
    setRefusal(null);
    setSaved(false);
    try {
      show(await putPocConnections(pocId, choices.filter((c) => chosen.has(c.name)).map((c) => c.name)));
      setSaved(true);
    } catch (err) {
      setRefusal(actRefusal(t, err));
    } finally {
      setBusy(false);
    }
  };

  const mayReadConfig = identity?.permissions.includes("config.read") ?? false;

  return (
    <section className="poc-box" data-testid="poc-detail-connections">
      <h2>{t("pocs.connections.title")}</h2>
      {choices.length === 0 && <p className="poc-meta" data-testid="poc-connections-none">{t("pocs.connections.none")}</p>}
      <ul className="poc-people-list">
        {choices.map((c) => {
          const on = chosen.has(c.name);
          // Not addable: a held one may be unchecked, and once unchecked not checked again.
          const locked = !c.assignable && !on;
          return (
            <li key={c.name} data-testid={`poc-connection-${c.name}`}>
              <label>
                <input
                  type="checkbox"
                  checked={on}
                  disabled={busy || locked}
                  data-testid={`poc-connection-check-${c.name}`}
                  onChange={() => toggle(c.name)}
                />{" "}
                <span className="mono">{c.name}</span>
                <span className="poc-meta">
                  {" "}{c.type}{c.environment ? ` · ${c.environment}` : ""}{c.owner ? ` · ${t("pocs.connections.owner", { owner: c.owner })}` : ""}
                </span>
                {c.mode === "delegated" && (
                  <span className="poc-meta" data-testid={`poc-connection-delegated-${c.name}`}>
                    {" — "}{t("config.connection.waitsForDelegated")}
                  </span>
                )}
              </label>
              {c.description && <p className="poc-meta">{c.description}</p>}
            </li>
          );
        })}
      </ul>
      <div className="flex items-center gap-2">
        <button type="button" className="btn sm" disabled={busy} data-testid="poc-connections-save" onClick={() => void save()}>
          {t("pocs.connections.save")}
        </button>
        {saved && <span className="poc-meta" data-testid="poc-connections-saved">{t("pocs.connections.saved")}</span>}
        <Link href={accessLogHref({ poc: String(pocId) })} className="poc-meta" data-testid="poc-connections-access-log">
          {t("accessLog.link")}
        </Link>
        {mayReadConfig && (
          <Link href={CONNECTIONS_LIST_HREF} className="poc-meta" data-testid="poc-connections-list-link">
            {t("pocs.connections.list")}
          </Link>
        )}
      </div>
      {refusal && <p className="poc-meta" role="alert" data-testid="poc-connections-refusal">{refusal}</p>}
    </section>
  );
}
