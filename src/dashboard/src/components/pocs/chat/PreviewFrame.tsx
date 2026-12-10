"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { useT } from "@/hooks/useT";
import { ApiResponseError } from "@/lib/apiResponse";
import { getPocPreviewUrl, touchPocPreview, wakePocPreview } from "@/lib/pocChatApi";
import { getPocDetail } from "@/lib/pocsApi";

// 2026-12-07-77d3g: the live preview beside the conversation. Opening the workspace wakes the preview (an awake one is
// only marked active); while it wakes, the PoC is re-read until its preview is up, and then the iframe gets its short-lived
// address. While the page is visible a heartbeat touches the preview every minute, so the sleeper leaves it alone; coming
// back to the page wakes it again, since it may have slept meanwhile. A refused wake (max_awake, no dev image recorded)
// shows the server's sentence. A PoC from a ZIP, or no PoC yet, has no preview and says so.

export const HEARTBEAT_MS = 60_000;
export const WAKING_POLL_MS = 5_000;

export type PreviewStatus = "off" | "waking" | "up" | "asleep" | "failed" | "refused";

export interface PocPreview {
  status: PreviewStatus;
  /** The iframe's address while the preview is up. */
  url: string | null;
  /** The server's sentence for a refused wake. */
  refusal: string | null;
  /** Bumped by reload, so the iframe loads again. */
  generation: number;
  wake: () => void;
  reload: () => void;
}

const UP = new Set(["awake", "unsynced"]);

/** The status a preview state reads as. */
export function statusOf(state: string | null | undefined): PreviewStatus {
  if (state && UP.has(state)) return "up";
  // 2026-12-10-0bcea: syncing — the pods run and the wake pushes the folder; framed only once the app answers.
  if (state === "waking" || state === "syncing") return "waking";
  if (state === "failed") return "failed";
  return "asleep";
}

/** Wakes, follows and keeps alive the preview of `pocId`; off when there is none to show. */
export function usePocPreview(pocId: number | null, enabled: boolean): PocPreview {
  const [status, setStatus] = useState<PreviewStatus>("off");
  const [url, setUrl] = useState<string | null>(null);
  const [refusal, setRefusal] = useState<string | null>(null);
  const [generation, setGeneration] = useState(0);
  const live = useRef(true);
  useEffect(() => {
    live.current = true;
    return () => { live.current = false; };
  }, []);

  const address = useCallback(async (id: number) => {
    try {
      const answer = await getPocPreviewUrl(id);
      if (!live.current) return;
      setUrl(answer.url);
      setStatus("up");
    } catch {
      // A preview that went down between the wake and this read answers 409; the next wake brings it back.
      if (live.current) setStatus("asleep");
    }
  }, []);

  const wake = useCallback(() => {
    if (pocId === null || !enabled) return;
    setRefusal(null);
    void wakePocPreview(pocId)
      .then((answer) => {
        if (!live.current) return;
        const next = statusOf(answer.state);
        if (next === "up") void address(pocId);
        else setStatus(next === "asleep" ? "waking" : next);
      })
      .catch((thrown: unknown) => {
        if (!live.current) return;
        setRefusal(thrown instanceof ApiResponseError ? thrown.reason ?? thrown.message : String(thrown));
        setStatus("refused");
      });
  }, [pocId, enabled, address]);

  // Opening the workspace wakes the preview.
  useEffect(() => {
    if (pocId === null || !enabled) {
      setStatus("off");
      setUrl(null);
      return;
    }
    wake();
  }, [pocId, enabled, wake]);

  // While it wakes, the PoC is re-read until its preview settles.
  useEffect(() => {
    if (status !== "waking" || pocId === null) return;
    const timer = setInterval(() => {
      void getPocDetail(pocId)
        .then((detail) => {
          if (!live.current || !detail) return;
          const next = statusOf(detail.previewState);
          if (next === "up") void address(pocId);
          else if (next !== "waking") setStatus(next);
        })
        .catch(() => {});
    }, WAKING_POLL_MS);
    return () => clearInterval(timer);
  }, [status, pocId, address]);

  // The heartbeat: a touch each minute while the page is visible; back on the page, a wake, since it may have slept.
  useEffect(() => {
    if (pocId === null || !enabled) return;
    const timer = setInterval(() => {
      if (document.visibilityState === "visible") void touchPocPreview(pocId).catch(() => {});
    }, HEARTBEAT_MS);
    const back = () => {
      if (document.visibilityState === "visible") wake();
    };
    document.addEventListener("visibilitychange", back);
    return () => {
      clearInterval(timer);
      document.removeEventListener("visibilitychange", back);
    };
  }, [pocId, enabled, wake]);

  const reload = useCallback(() => {
    if (pocId === null || status !== "up") return;
    void address(pocId).then(() => setGeneration((n) => n + 1));
  }, [pocId, status, address]);

  return { status, url, refusal, generation, wake, reload };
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
  if (preview.status === "refused")
    return <Quiet testId="poc-preview-refused" alert>{t("pocs.preview.refused", { reason: preview.refusal ?? "" })}</Quiet>;
  if (preview.status === "asleep" || preview.status === "failed")
    return (
      <Quiet testId={`poc-preview-${preview.status}`}>
        {t(preview.status === "asleep" ? "pocs.preview.asleep" : "pocs.preview.failed")}{" "}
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
  return <Quiet testId="poc-preview-waking" busy>{t("pocs.preview.waking")}</Quiet>;
}

function Quiet({ testId, alert, busy, children }: { testId: string; alert?: boolean; busy?: boolean; children: React.ReactNode }) {
  return (
    <div className="pcw-quiet" data-testid={testId} role={alert ? "alert" : "status"} aria-busy={busy || undefined}>
      <p>{children}</p>
    </div>
  );
}
