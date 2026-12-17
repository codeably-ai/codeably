"use client";

import Link from "next/link";
import { useT } from "@/hooks/useT";
import type { PocClusterAct, PocDetail } from "@/lib/pocsApi";
import { pocChatPagePath, pocNewVersionPath } from "@/lib/pocRevisionPath";
import { pocDot } from "../pocStates";
import { PocStateLabel } from "../PocStateLabel";
import { PocPicture } from "../PocPicture";

// 2026-11-23-c81ed: the PoC's name, its address, its state with its dot, a delete that has not settled yet and its owner.
// 2026-12-01-e317: Upload new version is the page's one primary button, at the header's right.
// 2026-12-02-765fd: the header every tab shares — picture, title, state with the running revision, address, owner and the
// days left; Open ↗ beside the primary. The edits (title, address, picture) moved to Settings, the technical name with
// them; the project to People; the last-run link to the Running tab's last act.
// 2026-12-10-8f86: without an address the header says why (not published yet while drafting, not deployed otherwise),
// and whoever may act gets the PoC's chat — Continue chat while drafting, as the primary; Chat about it otherwise.
// 2026-12-16-4915: while a delete or remove act runs the header reads Deleting… and offers neither import nor chat.

const POCS_LIST_PATH = "/pocs";

/** 2026-12-01-7adea: whether the page offers a new version — who may act on a PoC whose delete is not pending; the
 *  server's replace checks the same again. 2026-12-02-765fb: a PoC that is not deployed takes one too; 2026-12-15-1de8b:
 *  so does a refused one, a fixed ZIP. */
export function mayUploadVersion(poc: PocDetail): boolean {
  return poc.mayAct && !poc.deletePending;
}

/** 2026-12-01-e317: whether the page offers the PoC's edits (title, address, picture) — who may act on a PoC whose
 *  deployment is not being deleted. */
export function mayEditHeader(poc: PocDetail): boolean {
  return poc.mayAct && !poc.deletePending;
}

/** 2026-12-16-4915: whether the act under way takes the deployment or the PoC away. */
export function isDeleting(busyAct: PocClusterAct | null): boolean {
  return busyAct === "delete" || busyAct === "remove";
}

export function PocHeader({ poc, deleting = false }: { poc: PocDetail; deleting?: boolean }) {
  const t = useT();
  const days = poc.lifetime && !poc.lifetime.expired ? poc.lifetime.daysLeft : null;
  const drafting = poc.state === "drafting";
  return (
    <>
      <div className="poc-crumb"><Link href={POCS_LIST_PATH}>{t("pocs.title")}</Link> / {poc.title}</div>
      <div className="m-head poc-detail-head" data-testid="poc-detail-header">
        <div className="poc-detail-pic">
          <PocPicture pocId={poc.id} version={poc.imageVersion} name={poc.title} size={64} className="poc-pic" />
        </div>
        <div className="poc-detail-main">
          <h1 className="poc-rev-title">
            <span data-testid="poc-detail-title">{poc.title}</span>
            <span className="poc-detail-state" data-testid="poc-detail-state" data-state={deleting ? "deleting" : poc.state}>
              <span className={`poc-dot ${deleting ? "run" : pocDot(poc.state)}`} aria-hidden="true" />
              {deleting ? t("pocs.header.deleting") : <PocStateLabel state={poc.state} />}
              {!deleting && poc.state !== "undeployed" && poc.desired.revision !== null && (
                <span className="poc-meta" data-testid="poc-detail-state-revision">
                  {" · "}{t("pocs.rollout.revision", { revision: poc.desired.revision })}
                </span>
              )}
            </span>
            {poc.deletePending && (
              <span className="poc-badge run" data-testid="poc-detail-delete-pending">
                <span className="poc-badge-dot" aria-hidden="true" />{t("pocs.detail.deletePending")}
              </span>
            )}
          </h1>
          <div className="poc-meta poc-detail-host" data-testid="poc-detail-host">
            {poc.url
              ? <span className="mono">{poc.host ?? t("pocs.card.noHost")}</span>
              : <span data-testid="poc-detail-unpublished">{t(drafting ? "pocs.header.notPublished" : "pocs.header.notDeployed")}</span>}
            {" · "}{t("pocs.card.owner", { owner: poc.ownerName })}
            {days !== null && <>{" · "}<span data-testid="poc-detail-days-left">{t("pocs.detail.lifetime.daysLeft", { count: days })}</span></>}
          </div>
        </div>
        <div className="poc-detail-cta">
          {poc.url && (
            <a className="btn" href={poc.url} target="_blank" rel="noreferrer" data-testid="poc-detail-url">{t("pocs.header.open")} ↗</a>
          )}
          {poc.mayAct && !deleting && (
            <Link className={drafting ? "btn primary" : "btn"} href={pocChatPagePath(poc.id)} data-testid="poc-detail-chat">
              {t(drafting ? "pocs.card.continueChat" : "pocs.card.chatAbout")}
            </Link>
          )}
          {/* 2026-12-01-7adea: the next version of THIS PoC — the import flow bound to it; the primary unless it is drafting. */}
          {mayUploadVersion(poc) && !deleting && (
            <Link className={drafting ? "btn" : "btn primary"} href={pocNewVersionPath(poc.id)} data-testid="poc-detail-new-version">{t("pocs.detail.newVersion")}</Link>
          )}
        </div>
      </div>
    </>
  );
}
