// 2026-11-23-933dc: the dashboard's address of one PoC revision — the page that shows its scan verdict.

export function pocRevisionPagePath(pocId: number, revision: number): string {
  return `/pocs/${encodeURIComponent(String(pocId))}/revisions/${encodeURIComponent(String(revision))}`;
}

/** 2026-11-23-c81ec: the dashboard's address of one PoC rollout — the steps of the run that deployed it. */
export function pocRolloutPagePath(pocId: number, runId: string): string {
  return `/pocs/${encodeURIComponent(String(pocId))}/rollouts/${encodeURIComponent(runId)}`;
}

/** 2026-11-23-c81ed: the dashboard's address of one PoC — its detail page with the lifecycle acts. */
export function pocDetailPagePath(pocId: number): string {
  return `/pocs/${encodeURIComponent(String(pocId))}`;
}

/** 2026-12-07-77d3g: the Chat a PoC workspace — a PoC's own conversation, or a new one without a PoC. */
export function pocChatPagePath(pocId?: number | null): string {
  return pocId ? `${pocDetailPagePath(pocId)}/chat` : "/pocs/chat";
}

/** 2026-12-10-8f86: the workspace on a conversation that has no PoC yet, by its dialog id (?dialog=). */
export function pocChatResumePath(dialogId: string): string {
  return `${pocChatPagePath()}?dialog=${encodeURIComponent(dialogId)}`;
}

/** 2026-12-02-29a3a: the sections of a PoC's page in the order its section nav lists them, each with its own address
 *  (765fd's four tabs before). */
export type PocSection = "overview" | "deployments" | "general" | "variables" | "readiness" | "people" | "danger";

export const POC_SECTIONS: readonly PocSection[] = ["overview", "deployments", "general", "variables", "readiness", "people", "danger"];

/** 2026-12-02-29a3a: the address of one section of a PoC's page; Overview is the PoC's own address. */
export function pocSectionPath(pocId: number, section: PocSection): string {
  return section === "overview" ? pocDetailPagePath(pocId) : `${pocDetailPagePath(pocId)}/${section}`;
}

/** 2026-12-02-29a3a: the section an address of a PoC's page names; any other address is Overview. */
export function pocSectionOf(pathname: string | null | undefined): PocSection {
  const last = (pathname ?? "").replace(/\/+$/, "").split("/").pop();
  return last !== "overview" && POC_SECTIONS.includes(last as PocSection) ? (last as PocSection) : "overview";
}

/** 2026-12-01-7adea: the import page bound to one PoC — the ZIP becomes its next revision. */
export function pocNewVersionPath(pocId: number): string {
  return `/pocs/import?poc=${encodeURIComponent(String(pocId))}`;
}

/** The pipelines that take a revision its way: poc-deploy for an uploaded ZIP and, 2026-12-07-77d3c, poc-publish for a
 *  commit on the PoC's branch; every other PoC pipeline is an act's (stop, start, apply, a delete). */
export const REVISION_PIPELINES: readonly string[] = ["poc-deploy", "poc-publish"];

export function isRevisionPipeline(pipeline: string | null | undefined): boolean {
  return !!pipeline && REVISION_PIPELINES.includes(pipeline);
}
