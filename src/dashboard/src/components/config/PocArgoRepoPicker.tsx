"use client";

import { useMemo, useState } from "react";
import { cn } from "@/lib/utils";
import type { PocTargetSetting, StudioEntity } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { DiscoveryStatus } from "./DiscoveryStatus";
import { InfoTip } from "./InfoTip";
import { DiscoveryNotice } from "./RepoPicker";
import { useConnectionDiscovery } from "./useConnectionDiscovery";

// 2026-12-10-110b: argo.repo_url picked, not typed. The rows are the discovery of the GitOps repository's connection
// (gitops_repo, else source_repo) — the snapshot every repo picker in the studio reads — each with the clone URL its host
// reports, so the address Argo CD gets is the host's own, '.git' and all. The GitOps repo itself is marked by name. A
// GitOps repo from the repos catalog is on no connection: there is nothing to list, and the address is typed instead.

const WINDOW = 25;

export interface PocGitOpsConnection {
  connection: string;
  /** The GitOps repo's name on that connection. */
  name: string;
}

/** The connection the target's GitOps repository is on, or null for a catalog repo or no repo at all. */
export function pocGitOpsConnection(target: PocTargetSetting, connections: StudioEntity[], repos: StudioEntity[]): PocGitOpsConnection | null {
  const ref = (target.gitopsRepo ?? "").trim() || target.sourceRepo.trim();
  if (!ref || repos.some((r) => r.id === ref)) return null;
  const slash = ref.indexOf("/");
  if (slash <= 0) return null;
  const connection = ref.slice(0, slash);
  return connections.some((c) => c.id === connection) ? { connection, name: ref.slice(slash + 1) } : null;
}

export function PocArgoRepoPicker({ connection, value, testId, onPick }: {
  connection: PocGitOpsConnection | null; value: string; testId: string; onPick: (url: string) => void;
}) {
  const t = useT();
  const { discovered, error, loading, refreshing, refreshError, refresh } = useConnectionDiscovery(connection?.connection ?? "");
  const [filter, setFilter] = useState("");
  const [shown, setShown] = useState(WINDOW);
  const rows = useMemo(() => {
    const own = connection?.name.toLowerCase();
    return [...(discovered?.repos ?? [])]
      .filter((r) => (r.url ?? "") !== "")
      .sort((a, b) => Number(b.name.toLowerCase() === own) - Number(a.name.toLowerCase() === own) || a.name.localeCompare(b.name));
  }, [discovered, connection]);
  const query = filter.trim().toLowerCase();
  const matches = rows.filter((r) => query === "" || r.name.toLowerCase().includes(query) || (r.url ?? "").toLowerCase().includes(query));
  const visible = matches.slice(0, shown);
  const typed = value !== "" && !rows.some((r) => r.url === value);
  const label = t("config.pocs.argo.repo.label");

  if (!connection) {
    return (
      <div className="field" data-testid={testId}>
        <label>{label}<InfoTip text={t("config.pocs.argo.repoUrl.info")} label={label} /></label>
        <span className="help" data-testid={`${testId}-no-connection`}>{t("config.pocs.argo.repo.noConnection")}</span>
      </div>
    );
  }
  return (
    <div className="field" data-testid={testId}>
      <label>
        {label}
        <InfoTip text={t("config.pocs.argo.repoUrl.info")} label={label} />
        <span className="help">{t("config.pocs.argo.repo.help", { connection: connection.connection })}</span>
      </label>
      {!loading && !error && (
        <DiscoveryStatus testId={testId} discovered={discovered} refreshing={refreshing} refreshError={refreshError} onRefresh={refresh} />
      )}
      {rows.length === 0 && <DiscoveryNotice testId={testId} loading={loading} error={error} discovered={discovered} />}
      {rows.length > WINDOW && (
        <input type="search" className="mono" value={filter} aria-label={t("config.pocs.argo.repo.filter")}
          placeholder={t("config.pocs.argo.repo.filter")} data-testid={`${testId}-filter`}
          onChange={(e) => { setFilter(e.target.value); setShown(WINDOW); }} />
      )}
      {typed && <span className="help mono" data-testid={`${testId}-typed`}>{t("config.pocs.argo.repo.typed", { url: value })}</span>}
      {rows.length > 0 && (
        <div className="pset-repos" role="radiogroup" aria-label={label} data-testid={`${testId}-rows`}>
          <label className={cn("pset-repo", value === "" && "on")}>
            <input type="radio" name={`${testId}-url`} checked={value === ""} onChange={() => onPick("")} data-testid={`${testId}-default`} />
            <span className="pset-repo-url">{t("config.pocs.argo.repo.default")}</span>
          </label>
          {visible.map((r) => (
            <label key={r.name} className={cn("pset-repo", value === r.url && "on")} data-testid={`${testId}-row-${r.name}`}>
              <input type="radio" name={`${testId}-url`} checked={value === r.url} onChange={() => onPick(r.url ?? "")}
                data-testid={`${testId}-pick-${r.name}`} />
              <span className="pset-repo-url mono">{r.url}</span>
              {r.name.toLowerCase() === connection.name.toLowerCase() && (
                <span className="pset-repo-note" data-testid={`${testId}-gitops-mark`}>{t("config.pocs.argo.repo.gitops")}</span>
              )}
            </label>
          ))}
        </div>
      )}
      {matches.length > visible.length && (
        <button type="button" className="pset-btn" data-testid={`${testId}-more`} onClick={() => setShown(shown + WINDOW)}>
          {t("config.repoPicker.more", { count: Math.min(WINDOW, matches.length - visible.length) })}
        </button>
      )}
    </div>
  );
}
