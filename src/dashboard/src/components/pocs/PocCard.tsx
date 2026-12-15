"use client";

import Link from "next/link";
import { useT } from "@/hooks/useT";
import { pocChatPagePath, pocDetailPagePath, pocRevisionPagePath } from "@/lib/pocRevisionPath";
import type { PocRow } from "@/lib/pocsApi";
import { runPath } from "@/lib/runPath";
import { useShellScope } from "@/hooks/useShellScope";
import { PocPicture } from "./PocPicture";
import { pocDot } from "./pocStates";
import { PocStateLabel } from "./PocStateLabel";
import { discardPocDraft } from "@/lib/pocsApi";
import { PocDiscard } from "./PocDiscard";

// 2026-11-23-933da: one PoC as a card — its name, its address, its state with a dot, who owns it and its last run.
// 2026-11-23-c81ed: the name links to the PoC's detail page, where its lifecycle acts are.
// 2026-11-23-933dc: a blocked PoC links to its latest revision's page, which says why.
// 2026-11-23-c81ee: a badge while its reminder window is open ("Expires in N days") and once it expired.
// 2026-12-01-7cfbb: the last run links the generic run page only for a caller the whole shell is for.
// 2026-12-01-b518b: a failed last run was said with its sentence; 2026-12-02-5301 took that off the card — the state is
// enough on the list, and the PoC's own page says the sentence.
// 2026-12-01-b518c: its picture (the owner's, or the built-in app icon) in place of the grey placeholder block.
// 2026-12-01-9351b: 'Shared with you' when the caller works on it as a co-maker.
// 2026-12-07-77d3g: 'from ZIP' and 'preview running' beside the state; a PoC in chat says it is not published yet; Chat
// about it (Continue chat while it is in chat) opens its conversation for whoever may change it.
// 2026-12-14-666cm: a draft offers its owner or pocs.admin Discard (the remove-draft run); a PoC past drafting has none.
// 2026-12-15-3e37: the foot is one line — the chat link, the project (shortened first), the last run, Discard at the far
// end; a draft leaves out 'No run yet', its 'not published yet' says it.

export function PocCard({ poc, onDiscarded }: { poc: PocRow; onDiscarded?: () => void }) {
  const t = useT();
  const full = useShellScope() === "full";
  return (
    <article className="poc-card" data-testid={`poc-card-${poc.id}`} data-state={poc.state}>
      <PocPicture pocId={poc.id} version={poc.imageVersion} name={poc.title} size={56} className="poc-pic" />
      <div className="poc-body">
        <h2 className="poc-name">
          <Link href={pocDetailPagePath(poc.id)} data-testid={`poc-card-${poc.id}-detail`}>{poc.title}</Link>
        </h2>
        {/* 2026-12-01-7cfbc: the address opens the PoC once it is ready (the server's url). */}
        <div className="poc-host">
          {poc.url
            ? <a href={poc.url} target="_blank" rel="noreferrer" data-testid={`poc-card-${poc.id}-url`}>{poc.host ?? poc.url} ↗</a>
            : poc.state === "drafting" ? t("pocs.card.notPublished") : poc.host ?? t("pocs.card.noHost")}
        </div>
        <div className="poc-state">
          <span className={`poc-dot ${pocDot(poc.state)}`} aria-hidden="true" />
          <PocStateLabel state={poc.state} />
          {poc.fromZip && <span data-testid={`poc-card-${poc.id}-zip`}>· {t("pocs.card.fromZip")}</span>}
          {(poc.previewState === "awake" || poc.previewState === "unsynced") && (
            <span data-testid={`poc-card-${poc.id}-preview`}>· {t("pocs.card.previewRunning")}</span>
          )}
          <span className="poc-owner">{t("pocs.card.owner", { owner: poc.ownerName })}</span>
          {poc.sharedWithYou && (
            <span className="poc-badge ok poc-shared" data-testid={`poc-card-${poc.id}-shared`}>{t("pocs.card.shared")}</span>
          )}
          {poc.lifetime?.expired ? (
            <span className="poc-badge bad poc-life" data-testid={`poc-card-${poc.id}-lifetime`} data-lifetime="expired">
              {t("pocs.card.expired")}
            </span>
          ) : poc.lifetime?.windowOpen ? (
            <span className="poc-badge run poc-life" data-testid={`poc-card-${poc.id}-lifetime`} data-lifetime="expiring">
              {t("pocs.card.expiresIn", { count: poc.lifetime.daysLeft })}
            </span>
          ) : null}
        </div>
        {poc.state === "blocked" && poc.latestRevision != null && (
          <Link className="poc-why" href={pocRevisionPagePath(poc.id, poc.latestRevision)} data-testid={`poc-card-${poc.id}-why`}>
            {t("pocs.card.whyBlocked")} →
          </Link>
        )}
        {/* 2026-12-01-b518d: the technical key in small type beneath the address. */}
        <div className="poc-key mono" data-testid={`poc-card-${poc.id}-key`}>{poc.name}</div>
        <div className="poc-foot">
          {poc.mayChange && (
            <Link href={pocChatPagePath(poc.id)} className="poc-chat-link" data-testid={`poc-card-${poc.id}-chat`}>
              {t(poc.state === "drafting" ? "pocs.card.continueChat" : "pocs.card.chatAbout")}
            </Link>
          )}
          <span className="poc-project" title={poc.project}>{poc.project}</span>
          {poc.lastRunId && full
            ? <Link href={runPath(poc.lastRunId)} data-testid={`poc-card-${poc.id}-run`}>{t("pocs.card.lastRun")} →</Link>
            : !poc.lastRunId && poc.state !== "drafting" && <span data-testid={`poc-card-${poc.id}-no-run`}>{t("pocs.card.noRun")}</span>}
          {poc.state === "drafting" && poc.mayManage && onDiscarded && (
            <PocDiscard question={t("pocs.discard.askDraft")} discard={() => discardPocDraft(poc.id)} onGone={onDiscarded}
              testId={`poc-card-${poc.id}-discard`} className="poc-discard" />
          )}
        </div>
      </div>
    </article>
  );
}
