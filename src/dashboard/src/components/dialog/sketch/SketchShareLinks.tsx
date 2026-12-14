"use client";

import { useEffect, useRef, useState } from "react";
import { useT } from "@/hooks/useT";
import { shareUrl, type ShareRoutes, type SketchShare } from "@/lib/sketchesApi";

// 2026-12-14-666cb: Share in the sketch panel — a link to the shown version that opens without sign-in, copied on
// creation; the version's links listed, each copied again or revoked. Whoever reaches the conversation may do all of it,
// on the panel's own door.

interface Props {
  routes: ShareRoutes;
  sketchKey: string;
  version: number;
}

export function SketchShareLinks({ routes, sketchKey, version }: Props) {
  const t = useT();
  const [links, setLinks] = useState<SketchShare[] | null>(null);
  const [busy, setBusy] = useState(false);
  const [note, setNote] = useState<{ text: string; bad: boolean } | null>(null);
  // A door may be made anew on every render of its surface; the links are read again only for another key.
  const door = useRef(routes);
  useEffect(() => { door.current = routes; }, [routes]);

  useEffect(() => {
    let live = true;
    setLinks(null);
    setNote(null);
    door.current.list(sketchKey)
      .then((read) => { if (live) setLinks(read); })
      .catch((err: unknown) => {
        if (!live) return;
        setLinks([]);
        setNote({ text: message(err), bad: true });
      });
    return () => { live = false; };
  }, [sketchKey]);

  const act = async (work: () => Promise<string>) => {
    setBusy(true);
    setNote(null);
    try {
      setNote({ text: await work(), bad: false });
    } catch (err) {
      setNote({ text: message(err), bad: true });
    } finally {
      setBusy(false);
    }
  };

  // A browser off a secure origin has no clipboard: the link is still listed, to be copied by hand.
  const copy = async (share: SketchShare) => {
    try {
      await navigator.clipboard.writeText(shareUrl(share));
      return t("dialog.sketch.share.copied");
    } catch {
      return t("dialog.sketch.share.notCopied");
    }
  };

  const create = () => act(async () => {
    const made = await door.current.create(sketchKey, version);
    setLinks((held) => [...(held ?? []), made]);
    return copy(made);
  });

  const revoke = (share: SketchShare) => act(async () => {
    await door.current.revoke(share.id);
    setLinks((held) => (held ?? []).filter((link) => link.id !== share.id));
    return t("dialog.sketch.share.revoked");
  });

  const shown = (links ?? []).filter((link) => link.version === version);
  return (
    <section className="dl-sketch-share" aria-label={t("dialog.sketch.share.label")} data-testid="sketch-share">
      <p className="dl-sketch-note">{t("dialog.sketch.share.explain")}</p>
      <button type="button" className="btn" disabled={busy || links === null} onClick={() => void create()} data-testid="sketch-share-create">
        {t("dialog.sketch.share.create", { version })}
      </button>
      {shown.length > 0 && (
        <ul className="dl-sketch-links">
          {shown.map((share) => (
            <li key={share.id} data-testid={`sketch-share-link-${share.id}`}>
              <span className="mono">{shareUrl(share)}</span>
              <button type="button" className="btn ghost" disabled={busy} onClick={() => void act(() => copy(share))}>
                {t("dialog.sketch.share.copy")}
              </button>
              <button type="button" className="btn ghost" disabled={busy} onClick={() => void revoke(share)}
                data-testid={`sketch-share-revoke-${share.id}`}>
                {t("dialog.sketch.share.revoke")}
              </button>
            </li>
          ))}
        </ul>
      )}
      {note && <p className={note.bad ? "dl-sketch-note bad" : "dl-sketch-note"} role={note.bad ? "alert" : "status"}
        data-testid="sketch-share-note">{note.text}</p>}
    </section>
  );
}

function message(err: unknown): string {
  return err instanceof Error ? err.message : String(err);
}
