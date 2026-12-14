import type {
  DeliveryAttempt, DeliveryContribution, DeliveryFigures, DeliveryTicket, DeliveryTimeSplit, DeliveryView,
} from "@/lib/deliveryApi";

// 2026-10-25-0099c: a Delivery answer as GET /api/delivery serves it, with sample projects only.
// 2026-12-14-666cf: with the filter echo, the chips' counts, the time split and a PoC row's shape.

export function split(over: Partial<DeliveryTimeSplit> = {}): DeliveryTimeSplit {
  const parts = { llmSeconds: 1200, sandboxSeconds: 600, waitingSeconds: 0, ciDeploySeconds: 0, otherSeconds: 1800, ...over };
  const total = parts.llmSeconds + parts.sandboxSeconds + parts.waitingSeconds + parts.ciDeploySeconds + parts.otherSeconds;
  return { totalSeconds: total, largest: total > 0 ? "other" : null, ...parts, ...over };
}

export function figures(over: Partial<DeliveryFigures> = {}): DeliveryFigures {
  return {
    ticketsWorked: 2, attempts: 3, merged: 1, mergeRate: 0.5, medianTimeToMergeSeconds: 7200,
    reworkPerTicket: 0.5, spendUsd: 12.4, costPerMergedUsd: 12.4, agentSeconds: 5400, ...over,
  };
}

export function attempt(runId: string, over: Partial<DeliveryAttempt> = {}): DeliveryAttempt {
  return {
    runId, startedAt: "2026-10-24T10:00:00Z", finishedAt: "2026-10-24T11:00:00Z", seconds: 3600,
    outcome: "delivered", cause: "success", rework: false, costUsd: 4.2, specsDone: 2, specsTotal: 2,
    pipeline: "code", kind: "code", startedBy: "lena", split: split(), ...over,
  };
}

export function contribution(runId: string, over: Partial<DeliveryContribution> = {}): DeliveryContribution {
  return {
    runId, pipeline: "spec-derive", kind: "spec", startedAt: "2026-10-24T09:00:00Z", finishedAt: "2026-10-24T09:10:00Z",
    seconds: 600, costUsd: 0.4, startedBy: "pickup", split: split({ otherSeconds: 0 }), ...over,
  };
}

export function ticket(ticketId: string, over: Partial<DeliveryTicket> = {}): DeliveryTicket {
  return {
    project: "web-shop", ticketId, title: "Paginate customer search", bucket: "done", mergedAt: "2026-10-24T12:00:00Z",
    attempts: [attempt(`${ticketId}-r1`)], specsDone: 2, specsTotal: 2, specTitles: ["Search pages by cursor", "Client reads pages"],
    repos: ["api"], agentSeconds: 3600, wallSeconds: 7200, costUsd: 4.2, lastActivityAt: "2026-10-24T12:00:00Z",
    kind: "code", contributing: [], split: split(), pocId: null, ...over,
  };
}

export function delivery(over: Partial<DeliveryView> = {}): DeliveryView {
  return {
    period: "week", from: "2026-10-18T18:00:00Z", to: "2026-10-25T18:00:00Z", projects: ["billing-service", "web-shop"],
    current: figures(), previous: figures({ ticketsWorked: 1, merged: 0, mergeRate: 0, medianTimeToMergeSeconds: null }),
    slots: Array.from({ length: 7 }, (_, i) => figures({ ticketsWorked: i })),
    endCauses: [{ cause: "success", count: 2 }, { cause: "preflight", count: 1 }],
    byProject: [{ project: "web-shop", tickets: 2, merged: 1, mergeRate: 0.5, costPerMergedUsd: 12.4, medianAttemptSeconds: 3600 }],
    tickets: [
      ticket("GH-101", { costUsd: 9.1, agentSeconds: 1800, lastActivityAt: "2026-10-23T12:00:00Z", contributing: [contribution("GH-101-d1")] }),
      ticket("GH-102", {
        bucket: "failed", mergedAt: null, title: "Retry invoice export", costUsd: 2.5, agentSeconds: 7200,
        attempts: [attempt("GH-102-r1", { outcome: "failed", cause: "preflight" }), attempt("GH-102-r2", { outcome: "running", cause: null, finishedAt: null, rework: true })],
      }),
    ],
    truncated: false,
    filter: { q: null, kinds: [], outcomes: [], projects: [], startedBy: [], from: null, to: null },
    facets: {
      kinds: [{ value: "code", count: 3 }, { value: "spec", count: 1 }, { value: "poc", count: 0 }],
      outcomes: [{ value: "delivered", count: 1 }, { value: "failed", count: 1 }, { value: "running", count: 1 }],
      projects: [{ value: "billing-service", count: 0 }, { value: "web-shop", count: 4 }],
      startedBy: [{ value: "lena", count: 3 }, { value: "pickup", count: 1 }],
    },
    time: split({ waitingSeconds: 600 }),
    ...over,
  };
}

/** A PoC row as the server keys it. */
export function pocRow(pocId: number, over: Partial<DeliveryTicket> = {}): DeliveryTicket {
  return ticket(`poc:${pocId}`, {
    project: "poc-lena", title: "Stock board", bucket: null, kind: "poc", pocId, specsDone: 0, specsTotal: 0, specTitles: [], repos: [],
    attempts: [attempt(`poc-${pocId}-r1`, { pipeline: "poc-deploy", kind: "poc", startedBy: "Lena" })],
    contributing: [contribution(`poc-${pocId}-b1`, { pipeline: "poc-build", kind: "poc", startedBy: "Lena" })], ...over,
  });
}
