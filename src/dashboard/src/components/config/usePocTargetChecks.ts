"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { ApiResponseError } from "@/lib/apiResponse";
import {
  checkPocArgoDraft, checkPocBuild, checkPocDatabaseDraft, checkPocTemplate, type DraftCheckReport, type PocTargetSetting,
  type PocTemplateCheckReport,
} from "@/lib/configApi";
import { pickPocArgo } from "./PocArgoFields";
import { newPocDatabase } from "./PocDatabaseFields";

// 2026-12-10-110b: the four existing checks of a PoC target — template, build, Argo CD, database — held at form level, so
// switching an area or a tab keeps their answers. An answer belongs to the draft it was asked for (checkKey): once the
// draft changes, it is gone, because it would describe a different target. The build check reads the SAVED target by
// name, so its key is the name alone, and it is only offered while the draft equals the saved target.

export type PocCheckKind = "template" | "build" | "argo" | "database";

export type PocCheckAnswer =
  | { status: "running" }
  | { status: "done"; ok: boolean; steps: DraftCheckReport | null; template: PocTemplateCheckReport | null }
  /** The request failed: no check result, nothing to mark. */
  | { status: "failed"; message: string }
  /** 401/403: this reader may not run checks; shown once, never as an area's state. */
  | { status: "refused"; message: string };

/** What an answer of <paramref name="kind"/> is valid for. */
export function checkKey(kind: PocCheckKind, target: PocTargetSetting): string {
  switch (kind) {
    case "template": return JSON.stringify(target);
    case "build": return target.name;
    case "argo": return JSON.stringify([target.name, target.argo ?? null]);
    case "database": return JSON.stringify([target.name, target.database ?? null]);
  }
}

/** Which checks Check everything runs: the template always; the build on a saved target with a name; Argo CD and the
 *  database once their block holds something. */
export function checksToRun(target: PocTargetSetting, saved: boolean): PocCheckKind[] {
  const kinds: PocCheckKind[] = ["template"];
  if (saved && target.name.trim()) kinds.push("build");
  if (target.argo) kinds.push("argo");
  if (target.database) kinds.push("database");
  return kinds;
}

type Entry = { key: string; answer: PocCheckAnswer };

export interface PocTargetChecks {
  /** The answer for this target's current draft, or null when none was asked for it. */
  answer: (kind: PocCheckKind, index: number, target: PocTargetSetting) => PocCheckAnswer | null;
  run: (kind: PocCheckKind, index: number, target: PocTargetSetting) => void;
  /** The first refusal among this target's current answers. */
  refusal: (index: number, target: PocTargetSetting) => string | null;
}

const KINDS: PocCheckKind[] = ["template", "build", "argo", "database"];

export function usePocTargetChecks(): PocTargetChecks {
  const [entries, setEntries] = useState<Record<string, Entry>>({});
  const inFlight = useRef<Record<string, AbortController>>({});
  useEffect(() => () => Object.values(inFlight.current).forEach((c) => c.abort()), []);

  const answer = useCallback((kind: PocCheckKind, index: number, target: PocTargetSetting) => {
    const entry = entries[`${index}:${kind}`];
    return entry && entry.key === checkKey(kind, target) ? entry.answer : null;
  }, [entries]);

  const run = useCallback((kind: PocCheckKind, index: number, target: PocTargetSetting) => {
    const slot = `${index}:${kind}`;
    const key = checkKey(kind, target);
    inFlight.current[slot]?.abort();
    const controller = new AbortController();
    inFlight.current[slot] = controller;
    // Only the latest request of a slot settles it: an aborted one that rejects late writes nothing.
    const settle = (next: PocCheckAnswer) => inFlight.current[slot] === controller && !controller.signal.aborted &&
      setEntries((all) => (all[slot]?.key === key ? { ...all, [slot]: { key, answer: next } } : all));
    setEntries((all) => ({ ...all, [slot]: { key, answer: { status: "running" } } }));
    ask(kind, target, controller.signal)
      .then(settle)
      .catch((err: unknown) => {
        if (err instanceof Error && err.name === "AbortError") return;
        const message = err instanceof ApiResponseError ? err.reason ?? err.message : err instanceof Error ? err.message : String(err);
        settle(err instanceof ApiResponseError && (err.status === 401 || err.status === 403)
          ? { status: "refused", message } : { status: "failed", message });
      });
  }, []);

  const refusal = useCallback((index: number, target: PocTargetSetting) => {
    for (const kind of KINDS) {
      const found = answer(kind, index, target);
      if (found?.status === "refused") return found.message;
    }
    return null;
  }, [answer]);

  return { answer, run, refusal };
}

async function ask(kind: PocCheckKind, target: PocTargetSetting, signal: AbortSignal): Promise<PocCheckAnswer> {
  if (kind === "template") {
    const report = await checkPocTemplate(target, signal);
    return { status: "done", ok: report.items.every((item) => item.ok), steps: null, template: report };
  }
  const report = kind === "build"
    ? await checkPocBuild(target.name, signal)
    : kind === "argo"
      ? await checkPocArgoDraft(target.name, pickPocArgo(target.argo), signal)
      : await checkPocDatabaseDraft(target.name, { ...newPocDatabase(), ...target.database }, signal);
  return { status: "done", ok: report.ok, steps: report, template: null };
}
