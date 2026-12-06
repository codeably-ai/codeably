import { getJson } from "@/lib/apiResponse";

// 2026-12-06-6e96b: GET /api/config/overview (2026-12-06-6e96a) — what the catalog the config layout already loads
// lacks for the settings overview: the stored references and the runtime facts. A section the caller may not read is
// null, and the page then shows nothing of it.

/** A stored config reference; the types are the server's config doc type keys (agent, tracker, connection, repo,
 *  project, design_source, secret, …). */
export interface ConfigReference {
  fromType: string;
  fromId: string;
  toType: string;
  toId: string;
}

export interface ConnectionDiscoveryFact {
  connection: string;
  reposFound: number | null;
  discoveredAt: string | null;
  lastAttemptAt: string | null;
  lastError: string | null;
}

export interface ProjectActivityFact {
  project: string;
  needsYou: number;
  running: number;
  openPullRequests: number;
  openTickets: number;
}

export interface AgentRunsInUseFact {
  agent: string;
  inUse: number;
  /** Null is no limit. */
  limit: number | null;
}

export interface WebhookFact {
  platform: string;
  secretConfigured: boolean;
  lastReceivedAt: string | null;
}

export interface PocInstanceFact {
  id: number;
  name: string;
  target: string;
  project: string | null;
  state: string;
  rollout: string | null;
  daysLeft: number | null;
  expired: boolean;
  scanBlocked: boolean | null;
  scanBlocks: number | null;
}

export interface SecretStateFact {
  name: string;
  set: boolean;
  setAt: string | null;
}

export interface ConfigOverviewView {
  references: ConfigReference[];
  discovery: ConnectionDiscoveryFact[];
  activity: ProjectActivityFact[] | null;
  runsInUse: AgentRunsInUseFact[] | null;
  webhooks: WebhookFact[] | null;
  pocs: PocInstanceFact[] | null;
  secrets: SecretStateFact[] | null;
}

export const CONFIG_OVERVIEW_PATH = "/api/config/overview";

/** The overview's facts (config.read; each runtime section needs its own grant). */
export function fetchConfigOverview(signal?: AbortSignal): Promise<ConfigOverviewView> {
  return getJson<ConfigOverviewView>(CONFIG_OVERVIEW_PATH, signal);
}
