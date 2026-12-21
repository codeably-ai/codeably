"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { useT } from "@/hooks/useT";
import { ApiResponseError } from "@/lib/apiResponse";
import type { TextKey } from "@/lib/i18n/translate";
import { getPocPreviewUrl, touchPocPreview, wakePocPreview } from "@/lib/pocChatApi";
import { getPocDetail } from "@/lib/pocsApi";
import { fetchRunSteps, type RunStepRow } from "@/lib/runStepsApi";

// 2026-12-07-77d3g: the live preview beside the conversation. Opening the workspace wakes the preview (an awake one is
// only marked active); while it wakes, the PoC is re-read until its preview is up, and then the iframe gets its short-lived
// address. While the page is visible a heartbeat touches the preview every minute, so the sleeper leaves it alone; coming
// back to the page wakes it again, since it may have slept meanwhile. A refused wake (max_awake, no dev image recorded)
// shows the server's sentence. A PoC from a ZIP, or no PoC yet, has no preview and says so.
// 2026-12-10-0bcec: waiting is a spinner and the step the wake is at — starting the preview, transferring the files,
// building the app — read from the preview's state and the wake run's steps. A refused or failed wake says one plain
// sentence; the server's reason stays in the run, never on this page.

export const HEARTBEAT_MS = 60_000;
export const WAKING_POLL_MS = 5_000;

export type PreviewStatus = "off" | "waking" | "up" | "asleep" | "failed" | "refused";

export interface PocPreview {
  status: PreviewStatus;
  /** The iframe's address while the preview is up. */
  url: string | null;
  /** The server's sentence for a refused wake; kept for the run, never rendered (2026-12-10-0bcec). */
  refusal: string | null;
  /** 2026-12-10-0bcec: while waking, what the wake is doing now. */
  stage: TextKey;
  /** Bumped by reload, so the iframe loads again. */
  generation: number;
  wake: () => void;
  /** 2026-12-20-7534j: wakes it again at the branch head, even while up (a ticket preview's Load latest). */
  latest: () => void;
  reload: () => void;
}

const UP = new Set(["awake", "unsynced"]);
/** 2026-12-10-0bcec: "syncing" (2026-12-10-0bcea) is a wake still at work — the app is not up before its files are built. */
const WAITING = new Set(["waking", "syncing"]);
export const SYNC_STEP = "PocPreviewSyncCommand";

/** The status a preview state reads as. */
export function statusOf(state: string | null | undefined): PreviewStatus {
  if (state && UP.has(state)) return "up";
  if (state && WAITING.has(state)) return "waking";
  if (state === "failed") return "failed";
  return "asleep";
}

/** 2026-12-10-0bcec: the word for what a waking preview does now — its state, and the wake run's sync step. */
export function waitWord(state: string | null | undefined, steps: readonly RunStepRow[] | null | undefined): TextKey {
  if (state !== "syncing") return "pocs.preview.stage.starting";
  return steps?.some((step) => step.commandName === SYNC_STEP && step.status === "running")
    ? "pocs.preview.stage.transferring"
    : "pocs.preview.stage.building";
}

/** 2026-12-20-7534j: one preview's routes — a PoC's (/api/pocs/{id}/preview) or a ticket branch's
 *  (/api/tickets/{project}/{ticketId}/preview); <see usePreview> wakes, follows and keeps alive either. */
export interface PreviewApi {
  wake: (latest: boolean) => Promise<{ state: string | null; runId: string | null }>;
  touch: () => Promise<void>;
  url: () => Promise<{ url: string }>;
  /** The state as it stands now, polled while waking; undefined when it could not be read. */
  state: () => Promise<string | null | undefined>;
  steps: (runId: string) => Promise<RunStepRow[]>;
}

/** A PoC's preview routes. */
export function pocPreviewApi(pocId: number): PreviewApi {
  return {
    wake: () => wakePocPreview(pocId),
    touch: () => touchPocPreview(pocId),
    url: () => getPocPreviewUrl(pocId),
    state: () => getPocDetail(pocId).then((detail) => (detail ? detail.previewState ?? null : undefined)),
    steps: (runId) => fetchRunSteps(runId, undefined, pocId),
  };
}

/** Wakes, follows and keeps alive the preview of `pocId`; off when there is none to show. */
export function usePocPreview(pocId: number | null, enabled: boolean): PocPreview {
  const api = useMemo(() => (pocId === null ? null : pocPreviewApi(pocId)), [pocId]);
  return usePreview(api, enabled);
}

/** Wakes, follows and keeps alive the preview `api` addresses; off when there is none to show. */
export function usePreview(api: PreviewApi | null, enabled: boolean): PocPreview {
  const [status, setStatus] = useState<PreviewStatus>("off");
  const [url, setUrl] = useState<string | null>(null);
  const [refusal, setRefusal] = useState<string | null>(null);
  const [generation, setGeneration] = useState(0);
  const [state, setState] = useState<string | null>(null);
  const [runId, setRunId] = useState<string | null>(null);
  const [steps, setSteps] = useState<RunStepRow[] | null>(null);
  const live = useRef(true);
  useEffect(() => {
    live.current = true;
    return () => { live.current = false; };
  }, []);

  const address = useCallback(async (to: PreviewApi) => {
    try {
      const answer = await to.url();
      if (!live.current) return;
      setUrl(answer.url);
      setStatus("up");
    } catch {
      // A preview that went down between the wake and this read answers 409; the next wake brings it back.
      if (live.current) setStatus("asleep");
    }
  }, []);

  const wakeAt = useCallback((latest: boolean) => {
    if (api === null || !enabled) return;
    setRefusal(null);
    if (latest) setStatus("waking");
    void api.wake(latest)
      .then((answer) => {
        if (!live.current) return;
        setState(answer.state);
        setRunId(answer.runId);
        setSteps(null);
        const next = statusOf(answer.state);
        if (next === "up" && !(latest && answer.runId)) void address(api);
        else setStatus(next === "asleep" || next === "up" ? "waking" : next); // 2026-12-10-1df7: no state yet reads as asleep, and waits
      })
      .catch((thrown: unknown) => {
        if (!live.current) return;
        setRefusal(thrown instanceof ApiResponseError ? thrown.reason ?? thrown.message : String(thrown));
        setStatus("refused");
      });
  }, [api, enabled, address]);
  const wake = useCallback(() => wakeAt(false), [wakeAt]);
  const latest = useCallback(() => wakeAt(true), [wakeAt]);

  // Opening the workspace wakes the preview.
  useEffect(() => {
    if (api === null || !enabled) {
      setStatus("off");
      setUrl(null);
      return;
    }
    wake();
  }, [api, enabled, wake]);

  // While it wakes, the state is re-read until the preview settles, and the wake run's steps say which step it is at.
  // 2026-12-10-1df7: a failed preview is re-read too, since the chat's next turn wakes it again; and a PoC never woken
  // (no state yet) stays waiting, since its chat's seed wakes it once its first version is written.
  useEffect(() => {
    if ((status !== "waking" && status !== "failed") || api === null) return;
    const timer = setInterval(() => {
      void api.state()
        .then((now) => {
          if (!live.current || now === undefined) return;
          setState(now);
          const next = statusOf(now);
          if (next === "up") void address(api);
          else if (now != null) setStatus(next);
        })
        .catch(() => {});
      if (runId)
        void api.steps(runId)
          .then((rows) => { if (live.current) setSteps(rows); })
          .catch(() => {});
    }, WAKING_POLL_MS);
    return () => clearInterval(timer);
  }, [status, api, runId, address]);

  // The heartbeat: a touch each minute while the page is visible; back on the page, a wake, since it may have slept.
  useEffect(() => {
    if (api === null || !enabled) return;
    const timer = setInterval(() => {
      if (document.visibilityState === "visible") void api.touch().catch(() => {});
    }, HEARTBEAT_MS);
    const back = () => {
      if (document.visibilityState === "visible") wake();
    };
    document.addEventListener("visibilitychange", back);
    return () => {
      clearInterval(timer);
      document.removeEventListener("visibilitychange", back);
    };
  }, [api, enabled, wake]);

  const reload = useCallback(() => {
    if (api === null || status !== "up") return;
    void address(api).then(() => setGeneration((n) => n + 1));
  }, [api, status, address]);

  return { status, url, refusal, stage: waitWord(state, steps), generation, wake, latest, reload };
}

/** The address bar's text: the preview's host and path, without its view token. */
export function shownAddress(url: string | null): string | null {
  if (!url) return null;
  try {
    const parsed = new URL(url);
    return `${parsed.host}${parsed.pathname === "/" ? "" : parsed.pathname}`;
  } catch {
    return url;
  }
}

export function PreviewFrame({ preview, title, hasPoc, fromZip }: {
  preview: PocPreview;
  title: string;
  /** False before the conversation shaped a PoC. */
  hasPoc: boolean;
  fromZip: boolean;
}) {
  const t = useT();
  if (!hasPoc) return <Quiet testId="poc-preview-none">{t("pocs.preview.none")}</Quiet>;
  if (fromZip) return <Quiet testId="poc-preview-zip">{t("pocs.preview.zip")}</Quiet>;
  if (preview.status === "asleep" || preview.status === "failed" || preview.status === "refused")
    return (
      <Quiet testId={`poc-preview-${preview.status}`} alert={preview.status === "refused"}>
        {t(preview.status === "asleep" ? "pocs.preview.asleep" : preview.status === "failed" ? "pocs.preview.failed" : "pocs.preview.refused")}{" "}
        <button type="button" className="btn" onClick={preview.wake} data-testid="poc-preview-wake">
          {t(preview.status === "asleep" ? "pocs.preview.wake" : "pocs.preview.retry")}
        </button>
      </Quiet>
    );
  if (preview.status === "up" && preview.url)
    return (
      <iframe
        key={preview.generation}
        className="pcw-frame"
        src={preview.url}
        title={t("pocs.preview.frame", { title })}
        data-testid="poc-preview-frame"
        sandbox="allow-scripts allow-forms allow-same-origin allow-popups allow-downloads allow-modals"
      />
    );
  return (
    <Quiet testId="poc-preview-waking" busy>
      <span className="pcw-spinner" aria-hidden="true" />
      <span className="pcw-stage" data-testid="poc-preview-stage">{t(preview.stage)}</span>
      <span className="pcw-stage-note">{t("pocs.preview.waking")}</span>
    </Quiet>
  );
}

function Quiet({ testId, alert, busy, children }: { testId: string; alert?: boolean; busy?: boolean; children: React.ReactNode }) {
  return (
    <div className={`pcw-quiet${busy ? " busy" : ""}`} data-testid={testId} role={alert ? "alert" : "status"} aria-busy={busy || undefined}>
      <p>{children}</p>
    </div>
  );
}
