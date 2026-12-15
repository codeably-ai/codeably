"use client";

import { useState } from "react";
import { useDateLocale, useT } from "@/hooks/useT";
import type { PocScanFinding } from "@/lib/pocsApi";
import { scanStatusWords, type PocScanFact } from "@/lib/pocScans";
import { cn } from "@/lib/utils";
import { tookWords } from "../story/chainWords";
import { BlockingFinding } from "./BlockingFinding";
import { ScanNotes } from "./ScanNotes";

// 2026-12-02-765fe: one scan of a revision — the code scan or the image scan — with its status, when it ran and how long,
// what it found: the blocking findings first, then its notes by severity. The image scan runs inside the build pipeline,
// so its time is the pipeline's and the section links it.

const SEVERITY = ["critical", "high", "medium", "moderate", "low", "note", "info"];

function bySeverity(notes: PocScanFinding[]): PocScanFinding[] {
  const rank = (note: PocScanFinding) => {
    const at = SEVERITY.findIndex((word) => `${note.title} ${note.kind} ${note.ruleId}`.toLowerCase().includes(word));
    return at < 0 ? SEVERITY.length : at;
  };
  return [...notes].sort((a, b) => rank(a) - rank(b));
}

// 2026-12-15-1de8a: blocking findings of one rule are grouped — one line with the count, its findings drawn only once
// opened — so a verdict of thousands of findings (a minified bundle) stays a readable page. A rule with one finding
// shows it as before.
function byRule(blocks: PocScanFinding[]): PocScanFinding[][] {
  const groups = new Map<string, PocScanFinding[]>();
  for (const finding of blocks) groups.set(finding.ruleId, [...(groups.get(finding.ruleId) ?? []), finding]);
  return [...groups.values()];
}

function BlockGroup({ findings }: { findings: PocScanFinding[] }) {
  const t = useT();
  const [open, setOpen] = useState(false);
  const first = findings[0];
  return (
    <details className="poc-find-group" data-testid={`poc-finding-group-${first.ruleId}`}
      onToggle={(event) => setOpen((event.currentTarget as HTMLDetailsElement).open)}>
      <summary>
        <span className="poc-sev">{t("pocs.revision.blocks")}</span> {first.title}{" "}
        <span className="poc-meta">{t("pocs.revision.groupCount", { count: findings.length, rule: first.ruleId })}</span>
      </summary>
      {open && findings.map((finding) => <BlockingFinding key={finding.id} finding={finding} />)}
    </details>
  );
}

export function ScanSection({ stage, fact, blocks, notes, pipelineUrl }: {
  stage: "code" | "image" | "live"; fact: PocScanFact; blocks: PocScanFinding[]; notes: PocScanFinding[]; pipelineUrl?: string | null;
}) {
  const t = useT();
  const locale = useDateLocale();
  const tone = fact.status === "blocked" || fact.status === "failed" ? "bad" : fact.status === "passed" || fact.status === "overruled" ? "ok" : "run";
  const id = `poc-scan-${stage}`;
  return (
    <section className="poc-box poc-scan" id={id} data-testid={id} data-status={fact.status}>
      <h2>
        {t(stage === "code" ? "pocs.scan.code" : stage === "image" ? "pocs.scan.image" : "pocs.scan.live")}{" "}
        <span className={cn("poc-badge", tone)} data-testid={`${id}-status`}><span className="poc-badge-dot" aria-hidden="true" />{scanStatusWords(t, fact)}</span>
      </h2>
      <p className="poc-meta" data-testid={`${id}-when`}>
        {fact.at && t("pocs.scan.ranAt", { at: new Date(fact.at).toLocaleString(locale, { dateStyle: "medium", timeStyle: "short" }) })}
        {fact.at && fact.seconds !== null && <> · {t("pocs.scan.took", { took: tookWords(t, fact.seconds) })}</>}
        {fact.status === "not-run" && stage !== "live" && t("pocs.scan.notRun.why")}
        {stage === "live" && <> {t("pocs.scan.live.why")}</>}
        {fact.status === "no-report" && t("pocs.scan.noReport.why")}
        {stage === "image" && fact.status !== "not-run" && <> {t("pocs.scan.inPipeline")}</>}
        {stage === "image" && pipelineUrl && <> <a href={pipelineUrl} target="_blank" rel="noreferrer">{t("pocs.scan.pipelineLink")} ↗</a></>}
      </p>
      {byRule(blocks).map((group) => group.length === 1
        ? <BlockingFinding key={group[0].id} finding={group[0]} />
        : <BlockGroup key={group[0].ruleId} findings={group} />)}
      {fact.status === "passed" && blocks.length === 0 && notes.length === 0 && (
        <p className="poc-meta" data-testid={`${id}-nothing`}>{t("pocs.scan.nothing")}</p>
      )}
      <ScanNotes notes={bySeverity(notes)} open={blocks.length === 0} testId={`${id}-notes`} />
    </section>
  );
}
