import type { ChainLook, ChainStage, ChainStageId } from "@/lib/pocChain";

// 2026-12-07-77d3g: the Publish popover's three stages — scans, build, rollout — read from a revision's ten chain stages
// (pocChain). A group is bad when one of its stages is, done when all of them are finished, running once one of them
// started, and pending before.

export type PublishStageId = "scan" | "build" | "rollout";

export const PUBLISH_GROUPS: Readonly<Record<PublishStageId, readonly ChainStageId[]>> = {
  scan: ["upload", "codeScan", "sourceCommit"],
  build: ["build", "imageScan", "push"],
  rollout: ["seal", "gitops", "rollout", "live"],
};

const FINISHED = new Set<ChainLook>(["done", "note", "warn"]);

export interface PublishStage {
  id: PublishStageId;
  look: ChainLook;
}

/** The three stages; all pending without a chain (nothing published yet, or not read yet). */
export function publishStages(chain: ChainStage[] | null): PublishStage[] {
  return (Object.keys(PUBLISH_GROUPS) as PublishStageId[]).map((id) => {
    const looks = (chain ?? []).filter((stage) => PUBLISH_GROUPS[id].includes(stage.id)).map((stage) => stage.look);
    return { id, look: groupLook(looks) };
  });
}

function groupLook(looks: ChainLook[]): ChainLook {
  if (looks.length === 0) return "pending";
  if (looks.includes("bad")) return "bad";
  if (looks.every((look) => FINISHED.has(look))) return "done";
  if (looks.some((look) => look === "running" || FINISHED.has(look))) return "running";
  return "pending";
}
