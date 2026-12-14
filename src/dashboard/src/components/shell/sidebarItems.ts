import type { CallerIdentity } from "@/lib/identityApi";
import { holdsInAnyProject } from "@/lib/projectPermissions";
import { isPocOnly, RUNS_READ } from "@/lib/pocAccess";
import type { ShellScope } from "@/lib/shellScope";
import type { PocsStatus } from "@/hooks/usePocsFeature";

// 2026-11-23-933da: which sidebar items a caller sees, in rail order. An unknown caller (no identity read, as on an
// installation without sign-in) sees everything as before — the server decides. A known caller loses what they
// cannot read: the work items and Insight without runs.read anywhere, Work it out without dialog.write anywhere. A
// PoC-only caller sees PoCs alone. PoCs shows only when GET /api/pocs answered 200.
//
// The order after Pull requests is Pull requests, Deployments (2026-11-23-8df6a), PoCs. Deployments is gated like
// Pull requests (runs.read anywhere). 2026-12-01-7cfba: a caller holding nothing yet sees no item at all.
// 2026-12-14-666cb: Sketches follows Work it out for a caller holding dialog.write anywhere, or pocs.write with PoCs on
// (a PoC maker's sketches come from their PoC conversations); a PoC-only caller sees PoCs, then Sketches.

export type SidebarItemId =
  | "new-work" | "work-it-out" | "sketches" | "series" | "your-move" | "tickets" | "runs" | "pull-requests" | "deployments" | "pocs"
  | "insight" | "overview" | "delivery" | "recent";

const DIALOG_WRITE = "dialog.write";
const POCS_WRITE = "pocs.write";
const WORK: SidebarItemId[] = ["series", "your-move", "tickets", "runs", "pull-requests", "deployments"];
const INSIGHT: SidebarItemId[] = ["insight", "overview", "delivery"];

export function sidebarItems(identity: CallerIdentity | null, pocs: PocsStatus, scope: ShellScope = "full"): SidebarItemId[] {
  const pocsItem: SidebarItemId[] = pocs === "on" ? ["pocs"] : [];
  const makesPocs = pocs === "on" && (identity === null || identity.permissions.includes(POCS_WRITE));
  if (scope === "pocs" || isPocOnly(identity)) return [...pocsItem, ...(makesPocs ? (["sketches"] as SidebarItemId[]) : [])];
  if (scope !== "full") return [];
  const reads = identity === null || holdsInAnyProject(identity, RUNS_READ);
  const designs = identity === null || holdsInAnyProject(identity, DIALOG_WRITE);
  return [
    "new-work",
    ...(designs ? (["work-it-out"] as SidebarItemId[]) : []),
    ...(designs || makesPocs ? (["sketches"] as SidebarItemId[]) : []),
    ...(reads ? WORK : []),
    ...pocsItem,
    ...(reads ? INSIGHT : []),
    "recent",
  ];
}
