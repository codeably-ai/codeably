import type { PocsSetting, PocTargetSetting, StudioProject } from "@/lib/configApi";
import type { ConfigOverviewView, PocInstanceFact } from "@/lib/configOverviewApi";
import type { ConfigCatalog } from "../../useConfigCatalog";

// 2026-12-06-6e96b: one small configuration for the overview's tests — two projects on one agent and tracker, a
// connection with discovered repositories, a standalone repository, one PoC target with two PoCs. Neutral names only.

export function project(over: Partial<StudioProject> & { id: string }): StudioProject {
  return {
    agent: "alpha-agent", tracker: "alpha-tracker", repos: [], pipeline: "fix-bug", pipelines: ["fix-bug"], resolution: null,
    ...over,
  };
}

export function catalog(over: Partial<ConfigCatalog> = {}): ConfigCatalog {
  return {
    agents: [{
      id: "alpha-agent", provider: "anthropic", keySecret: "agent-key",
      catalog: { main: { model: "model-large" }, plan: { model: "model-small" } },
      models: { primary: "main", planning: "plan" },
      maxConcurrentRuns: 4,
      rateLimit: { requestsPerMinute: null, inputTokensPerMinute: 400000 },
      pricing: { models: { "model-large": { inputPerMillion: 15, outputPerMillion: 75 } } },
    }],
    trackers: [{ id: "alpha-tracker", type: "github", authSecret: "tracker-key", triggerStatuses: ["Ready"], polling: { enabled: true, intervalSeconds: 60 } }],
    connections: [{ id: "gh", type: "github", authSecret: "conn-key", organization: "example-org" }],
    repos: [{ id: "web-app", name: "web-app", branch: "main" }],
    projects: [
      project({ id: "alpha", repos: ["gh/api", "web-app"], pipelines: ["fix-bug", "add-feature"], review: "each" }),
      project({ id: "beta", repos: ["gh/api"] }),
    ],
    "mcp-servers": [{ id: "db-tools", transport: "http", url: "http://localhost:1", authSecret: "db-key" }],
    "design-sources": [],
    secrets: [{ id: "agent-key" }, { id: "tracker-key" }, { id: "conn-key" }, { id: "db-key" }],
    ...over,
  };
}

export function target(over: Partial<PocTargetSetting> = {}): PocTargetSetting {
  return {
    name: "dev-cluster", sourceRepo: "gh/poc-templates", gitopsRepo: "gh/poc-gitops", root: "pocs", deployRoot: "", templatePath: "poc-template",
    domainPattern: null, lifetimeDays: 90, reminderDays: [7, 1], perPersonLimit: 3,
    registry: { loginServer: "registry.example", repository: "pocs" }, argo: null,
    ...over,
  };
}

export function pocs(over: Partial<PocsSetting> = {}): PocsSetting {
  return {
    enabled: true, projectAgent: "alpha-agent", projectTracker: "alpha-tracker", targets: [target()],
    scan: { osvImage: "osv", timeoutSeconds: 60, unfixedCriticalBlock: true, secretMinConfidence: 5 },
    lifetime: { intervalSeconds: 86400, extendDays: 30, maxOwnerExtensions: 2 },
    ...over,
  } as PocsSetting;
}

export function poc(over: Partial<PocInstanceFact> & { id: number; name: string }): PocInstanceFact {
  return {
    target: "dev-cluster", project: null, state: "ready", rollout: "healthy", daysLeft: 40, expired: false, scanBlocked: false, scanBlocks: 0,
    ...over,
  };
}

export function view(over: Partial<ConfigOverviewView> = {}): ConfigOverviewView {
  return {
    references: [
      { fromType: "project", fromId: "alpha", toType: "agent", toId: "alpha-agent" },
      { fromType: "project", fromId: "alpha", toType: "connection", toId: "gh" },
    ],
    discovery: [{ connection: "gh", reposFound: 24, discoveredAt: null, lastAttemptAt: null, lastError: null }],
    activity: [{ project: "alpha", needsYou: 2, running: 1, openPullRequests: 3, openTickets: 5 }],
    runsInUse: [{ agent: "alpha-agent", inUse: 2, limit: 4 }],
    webhooks: [],
    pocs: [poc({ id: 1, name: "shop-demo" }), poc({ id: 2, name: "crm-demo", daysLeft: 20 })],
    secrets: ["agent-key", "tracker-key", "conn-key", "db-key"].map((name) => ({ name, set: true, setAt: null })),
    ...over,
  };
}
