"use client";

import { useEffect, useRef, useState } from "react";
import { useT } from "@/hooks/useT";
import { AuthedImage } from "./AuthedImage";

// 2026-12-11-4f08: an attached image, opened full size. The transcript's image and the uploads panel's thumbnail are
// both this button, so there is one overlay for both chats. The overlay is the native dialog opened with showModal, as
// ConfirmDialog is — the top layer and the painted backdrop — with the open attribute only as the fallback where
// showModal is missing (jsdom). A backdrop click targets the dialog itself; Escape has its own handler beside onCancel,
// since the test environment fires no cancel event. The bytes come through AuthedImage, so sign-in still applies.

export function ImageViewer({ path, alt, className, testId }: { path: string; alt: string; className?: string; testId?: string }) {
  const t = useT();
  const [open, setOpen] = useState(false);
  return (
    <>
      <button type="button" className="d-image-open" aria-label={t("dialog.image.openFull")}
        data-testid={testId ? `${testId}-open` : undefined} onClick={() => setOpen(true)}>
        <AuthedImage testId={testId} path={path} alt={alt} className={className} />
      </button>
      {open && <FullSize path={path} alt={alt} onClose={() => setOpen(false)} />}
    </>
  );
}

function FullSize({ path, alt, onClose }: { path: string; alt: string; onClose: () => void }) {
  const t = useT();
  const held = useRef<HTMLDialogElement | null>(null);
  useEffect(() => {
    const element = held.current;
    if (element === null) return;
    if (typeof element.showModal === "function") element.showModal();
    else element.setAttribute("open", "");
    return () => {
      if (typeof element.close === "function") element.close();
      else element.removeAttribute("open");
    };
  }, []);
  return (
    <dialog ref={held} role="dialog" aria-modal="true" aria-label={t("dialog.image.fullSize", { alt })}
      className="d-image-view" data-testid="dialog-image-view"
      onCancel={(event) => { event.preventDefault(); onClose(); }}
      onKeyDown={(event) => { if (event.key === "Escape") { event.preventDefault(); onClose(); } }}
      onClick={(event) => { if (event.target === held.current) onClose(); }}>
      <button type="button" className="btn d-image-close" data-testid="dialog-image-view-close" onClick={onClose}>
        {t("dialog.image.close")}
      </button>
      <AuthedImage path={path} alt={t("dialog.image.fullSize", { alt })} className="d-image-full" />
    </dialog>
  );
}
