"use client";

import { useT } from "@/hooks/useT";
import type { TranscriptMock } from "@/hooks/useSpecDialog";
import { fetchBlob } from "@/lib/referenceFilesApi";
import { AuthedImage } from "./AuthedImage";
import { DialogMessage } from "./DialogTranscript";
import type { SketchRef } from "./sketch/sketchKeys";
import { workItOutDoor, type SketchDoor } from "./sketch/sketchDoor";

// 2026-10-13-8762r: a mock version the design partner wrote, shown where it was written — its desktop
// screenshot, or that it was not rendered, and the whole page to open. The page is never opened from
// this origin, where it would run as the dashboard: it is saved as a file, through the bearer token.
// 2026-12-14-666ca: the person calls it a sketch; where the surface can show it, the card and its Open button open the
// version beside the chat (in a sandboxed frame, SketchFrame). Open HTML stays the download.
// 2026-12-14-666cc: the routes are the door's — Work it out's by default, a PoC conversation's on the PoC page.

export function MockShot({ mock, onOpen, door: given }: { mock: TranscriptMock; onOpen?: (ref: SketchRef) => void; door?: SketchDoor }) {
  const t = useT();
  const door = given ?? workItOutDoor(mock.sessionId);
  const shotPath = door.path(mock.specId, mock.version, "shot");
  const id = `${mock.specId}-v${mock.version}`;
  const open = onOpen ? () => onOpen({ specId: mock.specId, version: mock.version }) : undefined;
  return (
    <DialogMessage who="agent" testId="dialog-turn-mock">
      <div data-testid={`dialog-mock-${id}`} className="ecard inert">
        <div className="flex flex-wrap items-center gap-2.5 px-3 py-2">
          <span className="ec-mark">{t("dialog.mock.mark")}</span>
          <span className="ec-name sans min-w-0 flex-1 given">{t("dialog.mock.title", { version: mock.version, spec: mock.specId })}</span>
          {open && (
            <button type="button" className="btn" data-testid={`dialog-mock-show-${id}`} onClick={open}
              aria-label={t("dialog.sketch.openVersion", { version: mock.version })}>
              {t("dialog.sketch.open")}
            </button>
          )}
          <button type="button" className="btn" data-testid={`dialog-mock-open-${id}`} onClick={() => void download(mock, door)}>
            {t("dialog.mock.openHtml")}
          </button>
        </div>
        <div className="px-3 pb-2">
          {mock.hasShot && open ? (
            <button type="button" className="dl-sketch-shot" onClick={open} aria-label={t("dialog.sketch.openVersion", { version: mock.version })}
              data-testid={`dialog-mock-shot-open-${id}`}>
              <AuthedImage
                testId={`dialog-mock-shot-${id}`}
                path={shotPath}
                alt={t("dialog.mock.alt", { version: mock.version, spec: mock.specId })}
                className="max-h-96 max-w-full"
              />
            </button>
          ) : mock.hasShot ? (
            <AuthedImage
              testId={`dialog-mock-shot-${id}`}
              path={shotPath}
              alt={t("dialog.mock.alt", { version: mock.version, spec: mock.specId })}
              className="max-h-96 max-w-full"
            />
          ) : (
            <span className="ec-sub" data-testid={`dialog-mock-unrendered-${id}`}>{t("dialog.mock.unrendered")}</span>
          )}
        </div>
      </div>
    </DialogMessage>
  );
}

/** Saves the page under its derived name, as an upload's file is saved. */
async function download(mock: TranscriptMock, door: SketchDoor) {
  const url = URL.createObjectURL(await fetchBlob(door.path(mock.specId, mock.version, "html")));
  const link = document.createElement("a");
  link.href = url;
  link.download = `${mock.name}.html`;
  link.click();
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
}
