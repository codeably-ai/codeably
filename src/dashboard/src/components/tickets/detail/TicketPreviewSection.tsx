"use client";

import { useEffect, useMemo, useState } from "react";
import { useT } from "@/hooks/useT";
import { ApiResponseError } from "@/lib/apiResponse";
import { fetchRunSteps } from "@/lib/runStepsApi";
import { getTicketPreview, getTicketPreviewUrl, touchTicketPreview, wakeTicketPreview } from "@/lib/ticketPreviewApi";
import { useTicketDetail } from "@/lib/tickets/TicketPageStore";
import { PreviewFrame, usePreview, type PreviewApi } from "@/components/pocs/chat/PreviewFrame";
import "@/styles/pocs.css";

// 2026-12-20-7534j: the Preview section — the ticket's branch codeably/<ticket> running on its project's PoC target.
// Opening the section reads the preview (404: the project has none, and the pane says so), then wakes it; while the page
// is visible the heartbeat touches it, as the PoC workspace's does. Load latest wakes an up preview again at the branch
// head.

/** A ticket branch preview's routes. */
export function ticketPreviewApi(project: string, ticketId: string): PreviewApi {
  return {
    wake: (latest) => wakeTicketPreview(project, ticketId, latest),
    touch: () => touchTicketPreview(project, ticketId),
    url: () => getTicketPreviewUrl(project, ticketId),
    state: () => getTicketPreview(project, ticketId).then((answer) => answer.state),
    steps: (runId) => fetchRunSteps(runId),
  };
}

type Known = "reading" | "none" | "some";

export function TicketPreviewSection() {
  const t = useT();
  const { project, ticketId } = useTicketDetail();
  const [known, setKnown] = useState<Known>("reading");
  const [branch, setBranch] = useState<string | null>(null);
  useEffect(() => {
    let live = true;
    void getTicketPreview(project, ticketId)
      .then((answer) => {
        if (!live) return;
        setBranch(answer.branch);
        setKnown("some");
      })
      .catch((thrown: unknown) => {
        if (live) setKnown(thrown instanceof ApiResponseError && thrown.status === 404 ? "none" : "some");
      });
    return () => { live = false; };
  }, [project, ticketId]);
  const api = useMemo(() => ticketPreviewApi(project, ticketId), [project, ticketId]);
  const preview = usePreview(known === "some" ? api : null, known === "some");

  if (known !== "some")
    return (
      <p className="msub" data-testid={`ticket-preview-${known}`}>
        {t(known === "none" ? "tickets.preview.none" : "tickets.preview.reading")}
      </p>
    );
  return (
    <div className="pcw-preview" data-testid="ticket-preview">
      <div className="tk-heading">
        {branch && <span className="msub" data-testid="ticket-preview-branch">{t("tickets.preview.branch", { branch })}</span>}
        <button type="button" className="btn" onClick={preview.latest} disabled={preview.status !== "up"} data-testid="ticket-preview-latest">
          {t("tickets.preview.latest")}
        </button>
      </div>
      <PreviewFrame preview={preview} title={ticketId} hasPoc fromZip={false} />
    </div>
  );
}
