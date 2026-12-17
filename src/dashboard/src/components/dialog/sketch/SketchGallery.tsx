"use client";

import { AuthedImage } from "@/components/dialog/AuthedImage";
import { ago } from "@/components/tickets/ticketFormat";
import { useT } from "@/hooks/useT";
import type { SpecDialogMock } from "@/types/spec-dialog";
import type { SketchDoor } from "./sketchDoor";
import { sketchKeys, type SketchRef } from "./sketchKeys";

// 2026-12-17-c4a2: every sketch of a conversation as a tile — its newest version's picture, its key, how many versions
// and how old — newest first. A tile opens that sketch's newest version in the slot. Pictures are remembered better
// than keys, so the gallery replaces the key choice once a conversation holds more than one sketch.

export function SketchGallery({ door, mocks, ratified, onShow }: {
  door: SketchDoor;
  mocks: ReadonlyArray<SpecDialogMock>;
  ratified: Record<string, number> | null;
  onShow: (ref: SketchRef) => void;
}) {
  const t = useT();
  const keys = sketchKeys(mocks);
  return (
    <div className="dl-sketch-gallery" data-testid="sketch-gallery">
      <h2 className="dl-sketch-gallery-head">{t("dialog.sketch.gallery", { count: keys.length })}</h2>
      <ul className="dl-sketch-tiles">
        {keys.map(({ specId, versions }) => {
          const newest = versions[0];
          const template = ratified?.[specId];
          return (
            <li key={specId}>
              <button type="button" className="dl-sketch-tile" onClick={() => onShow({ specId, version: newest.version })}
                aria-label={t("dialog.sketch.openKey", { spec: specId, version: newest.version })} data-testid={`sketch-tile-${specId}`}>
                <span className="dl-sketch-tile-shot">
                  {newest.hasShot
                    ? <AuthedImage path={door.path(specId, newest.version, "shot")} alt="" />
                    : <span className="dl-sketch-note">{t("sketches.noShot")}</span>}
                </span>
                <span className="dl-sketch-tile-name mono">{specId}</span>
                <span className="dl-sketch-tile-sub">
                  {[
                    versions.length > 1
                      ? t("dialog.sketch.tileVersions", { version: newest.version, count: versions.length })
                      : t("dialog.sketch.tileVersion", { version: newest.version }),
                    ago(t, newest.at),
                    template ? t("dialog.sketch.tileTemplate", { version: template }) : null,
                  ].filter(Boolean).join(" · ")}
                </span>
              </button>
            </li>
          );
        })}
      </ul>
    </div>
  );
}
