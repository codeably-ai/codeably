"use client";

import { useState } from "react";
import { useT } from "@/hooks/useT";
import type { SpecDialogMock } from "@/types/spec-dialog";
import type { SketchDoor } from "./sketchDoor";
import { SketchFrame } from "./SketchFrame";
import { SketchShareLinks } from "./SketchShareLinks";
import { sketchKeys, type SketchRef } from "./sketchKeys";

// 2026-12-14-666ca: the sketch in the right-side slot, one at a time with Details — the spec choice (only with sketches
// of more than one spec), the versions v1..vN, Use as template (the existing ratification, gone on the ratified version
// and once filed, as on the proposal's strip) and close.
// 2026-12-14-666cc: the panel reads and accepts through the door it is handed; in a PoC conversation (onBuild) its action
// is Build it like this — accept the shown version, then hand it on — offered on every version, since a PoC may be built
// from the same sketch again.
// 2026-12-14-666cb: Share opens the shown version's share links, when the door offers them.

interface Props {
  door: SketchDoor;
  mocks: ReadonlyArray<SpecDialogMock>;
  shown: SketchRef;
  onShow: (ref: SketchRef) => void;
  /** spec id -> the ratified version. */
  ratified: Record<string, number> | null;
  filed: boolean;
  onRatified?: () => Promise<void>;
  onClose: () => void;
  /** Opened by the person (the chip or a card): focus moves into the panel. A version that opened itself leaves it. */
  focusOnOpen?: boolean;
  /** 2026-12-14-666cc: a PoC conversation's Build it like this, after the version was accepted; absent is Use as template. */
  onBuild?: (ref: SketchRef) => void;
  /** 2026-12-14-666cc: the action waits (a turn runs). */
  busy?: boolean;
}

export function SketchPanel({
  door, mocks, shown, onShow, ratified, filed, onRatified, onClose, focusOnOpen = false, onBuild, busy: waiting = false,
}: Props) {
  const t = useT();
  const [accepting, setBusy] = useState(false);
  const busy = accepting || waiting;
  const [refusal, setRefusal] = useState<string | null>(null);
  const [sharing, setSharing] = useState(false);
  const keys = sketchKeys(mocks);
  const key = keys.find((held) => held.specId === shown.specId);
  const ascending = [...(key?.versions ?? [])].reverse();
  const isRatified = ratified?.[shown.specId] === shown.version;

  const show = (ref: SketchRef) => {
    setRefusal(null);
    onShow(ref);
  };

  const ratify = async () => {
    setBusy(true);
    setRefusal(null);
    try {
      await door.accept(shown.specId, shown.version);
      if (onBuild) onBuild(shown);
      else await onRatified?.();
    } catch (err) {
      setRefusal(err instanceof Error ? err.message : String(err));
    } finally {
      setBusy(false);
    }
  };

  return (
    <aside
      className="dl-sketch"
      aria-label={t("dialog.sketch.word")}
      data-testid="sketch-panel"
      onKeyDown={(event) => {
        if (event.key !== "Escape" || event.defaultPrevented) return;
        event.preventDefault();
        onClose();
      }}
    >
      <div className="dl-sketch-head">
        <span className="dl-sketch-word">{t("dialog.sketch.word")}</span>
        {keys.length > 1 ? (
          <select
            className="dl-sketch-key"
            aria-label={t("dialog.sketch.keyChoice")}
            value={shown.specId}
            onChange={(event) => {
              const next = keys.find((held) => held.specId === event.target.value);
              if (next) show({ specId: next.specId, version: next.versions[0].version });
            }}
            data-testid="sketch-key"
          >
            {keys.map((held) => (
              <option key={held.specId} value={held.specId}>{held.specId}</option>
            ))}
          </select>
        ) : (
          <span className="dl-sketch-spec mono">{shown.specId}</span>
        )}
        <div className="dl-sketch-versions" role="group" aria-label={t("dialog.sketch.versions")}>
          {ascending.map((mock) => (
            <button
              key={mock.version}
              type="button"
              aria-pressed={mock.version === shown.version}
              aria-label={ratified?.[shown.specId] === mock.version ? t("dialog.sketch.versionTemplate", { version: mock.version }) : undefined}
              onClick={() => show({ specId: shown.specId, version: mock.version })}
              data-testid={`sketch-version-${mock.version}`}
            >
              {`v${mock.version}`}
            </button>
          ))}
        </div>
        {onBuild ? (
          <button type="button" className="btn primary" disabled={busy} onClick={() => void ratify()} data-testid="sketch-build">
            {t("pocs.chat.sketch.build")}
          </button>
        ) : !isRatified && !filed && (
          <button type="button" className="btn" disabled={busy} onClick={() => void ratify()} data-testid="sketch-use">
            {t("dialog.mock.ratify")}
          </button>
        )}
        {isRatified && !onBuild && <span className="dl-sketch-used" data-testid="sketch-used">{t("dialog.mock.ratified")}</span>}
        {door.share && (
          <button type="button" className="btn" aria-expanded={sharing} onClick={() => setSharing((open) => !open)}
            data-testid="sketch-share-toggle">
            {t("dialog.sketch.share.word")}
          </button>
        )}
        <button type="button" className="dl-sketch-close" aria-label={t("dialog.sketch.close")} onClick={onClose} autoFocus={focusOnOpen}
          data-testid="sketch-close">
          ×
        </button>
      </div>
      {sharing && door.share && <SketchShareLinks key={door.path(shown.specId, 1, "html")} routes={door.share} sketchKey={shown.specId} version={shown.version} />}
      {refusal && <p className="dl-sketch-note bad" role="alert" data-testid="sketch-refused">{refusal}</p>}
      <SketchFrame htmlPath={door.path(shown.specId, shown.version, "html")} specId={shown.specId} version={shown.version} />
    </aside>
  );
}
