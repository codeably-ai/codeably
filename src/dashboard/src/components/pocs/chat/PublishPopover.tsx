"use client";

import { useEffect, useState } from "react";
import { useT } from "@/hooks/useT";
import { ApiResponseError } from "@/lib/apiResponse";
import { publishPoc } from "@/lib/pocChatApi";
import { checkPocAddress, putPocAddress, type PocAddressCheck, type PocDetail } from "@/lib/pocsApi";

// 2026-12-07-77d3g: Publish, top right of the workspace — a popover with the address (checked as the import checks it,
// and fixed once the PoC was published), the three stages, how long the first time takes, and Publish revision N, which
// publishes the branch head. While a run of the PoC is under way the button waits and the stages follow that run's chain;
// the conversation stays usable beside it.
// 2026-12-10-8f86: the popover holds no progress — the address, the time hint and Publish <title>; the run's progress
// stays where the workspace and the PoC page show it. The workspace holds it open: it closes after a publish and when the
// person sends a message, and the button still waits while a run of the PoC is under way.

const CHECK_DELAY_MS = 400;

function reasonOf(thrown: unknown): string {
  return thrown instanceof ApiResponseError ? thrown.reason ?? thrown.message : thrown instanceof Error ? thrown.message : String(thrown);
}

export function PublishPopover({ poc, open, onOpenChange, onPublished }: {
  poc: PocDetail | null; open: boolean; onOpenChange: (open: boolean) => void; onPublished: () => void;
}) {
  const t = useT();
  const published = () => {
    onOpenChange(false);
    onPublished();
  };
  return (
    <div className="pcw-publish">
      <button type="button" className="btn primary" aria-expanded={open} aria-haspopup="dialog"
        onClick={() => onOpenChange(!open)} data-testid="poc-publish-open">
        {t("pocs.publish.open")}
      </button>
      {open && (
        <div role="dialog" aria-label={t("pocs.publish.title")} className="pcw-popover" data-testid="poc-publish">
          {poc ? <PublishBody poc={poc} onPublished={published} />
            : <p className="pcw-muted" data-testid="poc-publish-no-poc">{t("pocs.publish.noPoc")}</p>}
        </div>
      )}
    </div>
  );
}

function PublishBody({ poc, onPublished }: { poc: PocDetail; onPublished: () => void }) {
  const t = useT();
  const published = poc.latestRevision != null;
  const [address, setAddress] = useState(poc.address);
  const check = useAddressCheck(poc, address, !published);
  const [busy, setBusy] = useState(false);
  const [refusal, setRefusal] = useState<string | null>(null);
  const running = !!poc.liveRunId;
  const suffix = poc.host && poc.host.startsWith(`${poc.address}.`) ? poc.host.slice(poc.address.length) : "";
  const addressBlocked = !published && address.trim() !== poc.address && check?.available !== true;

  const go = async () => {
    setBusy(true);
    setRefusal(null);
    try {
      if (!published && address.trim() !== poc.address) await putPocAddress(poc.id, address.trim());
      await publishPoc(poc.id);
      onPublished();
    } catch (thrown) {
      setRefusal(reasonOf(thrown));
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
      <div className="pcw-pop-title">{t("pocs.publish.title")}</div>
      <p className="pcw-muted">{t("pocs.publish.body")}</p>
      <label className="pcw-field">
        {t("pocs.publish.address")}
        <span className="pcw-address">
          <input value={address} onChange={(event) => setAddress(event.target.value)} readOnly={published}
            aria-readonly={published} data-testid="poc-publish-address" />
          <span className="pcw-suffix">{suffix}</span>
        </span>
      </label>
      {published && <p className="pcw-note" data-testid="poc-publish-fixed">{t("pocs.publish.addressFixed")}</p>}
      {!published && address.trim() !== poc.address && (
        <p className="pcw-note" data-testid="poc-publish-check">
          {check === null ? t("pocs.publish.checking") : check.available ? t("pocs.publish.free") : check.reason}
        </p>
      )}
      <p className="pcw-note">{t(published ? "pocs.publish.later" : "pocs.publish.first")}</p>
      {refusal && <p className="pcw-refusal" role="alert" data-testid="poc-publish-refused">{t("pocs.publish.refused", { reason: refusal })}</p>}
      <button type="button" className="btn primary" disabled={busy || running || addressBlocked}
        onClick={() => void go()} data-testid="poc-publish-go">
        {busy ? t("pocs.publish.busy") : t("pocs.publish.named", { title: poc.title })}
      </button>
    </>
  );
}

/** The free check of a changed address, as the import asks it; null while it is asked. */
function useAddressCheck(poc: PocDetail, address: string, editable: boolean): PocAddressCheck | null {
  const [check, setCheck] = useState<PocAddressCheck | null>(null);
  useEffect(() => {
    setCheck(null);
    const wanted = address.trim();
    if (!editable || wanted === poc.address || wanted === "") return;
    const controller = new AbortController();
    const timer = setTimeout(() => {
      void checkPocAddress(poc.target, wanted, poc.id, controller.signal)
        .then(setCheck)
        .catch((thrown: unknown) => {
          if (!controller.signal.aborted) setCheck({ available: false, reason: reasonOf(thrown), host: null });
        });
    }, CHECK_DELAY_MS);
    return () => {
      clearTimeout(timer);
      controller.abort();
    };
  }, [poc.target, poc.id, poc.address, address, editable]);
  return check;
}
