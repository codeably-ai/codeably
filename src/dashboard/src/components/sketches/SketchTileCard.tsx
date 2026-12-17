"use client";

import Link from "next/link";
import { AuthedImage } from "@/components/dialog/AuthedImage";
import { conversationHref } from "@/components/dialog/conversationHref";
import { ago } from "@/components/tickets/ticketFormat";
import { useT } from "@/hooks/useT";
import { pocSketchPath } from "@/lib/pocChatApi";
import { pocChatPagePath, pocChatResumePath } from "@/lib/pocRevisionPath";
import { mockPath } from "@/lib/referenceFilesApi";
import { sketchPagePath, type SketchTile } from "@/lib/sketchesApi";

// 2026-12-14-666cb: one key's sketch — its newest version's picture through its door, the key, the conversation it came
// from, its tags, when and whose; the card opens the conversation.
// 2026-12-17-c4a2: the card opens the sketch's own page, which leads on to the conversation; it says how many versions.

/** The conversation a sketch came from: its PoC's chat, the open PoC conversation, or its Work it out conversation. */
export function sketchConversationHref(tile: SketchTile): string {
  if (tile.origin !== "poc") return conversationHref({ sessionId: tile.sessionId, openDialogId: tile.openDialogId });
  return tile.pocId ? pocChatPagePath(tile.pocId) : tile.openDialogId ? pocChatResumePath(tile.openDialogId) : pocChatPagePath();
}

export function SketchTileCard({ tile }: { tile: SketchTile }) {
  const t = useT();
  const isPoc = tile.origin === "poc";
  const shot = isPoc
    ? pocSketchPath(tile.sessionId, tile.key, tile.version, "shot")
    : mockPath(tile.sessionId, tile.key, tile.version, "shot");
  const href = sketchPagePath(tile.origin, tile.sessionId, tile.key, tile.version);
  const tags = [
    tile.ratified && !tile.builtAsPoc && { key: "template", label: t("sketches.tag.template") },
    tile.shared && { key: "shared", label: t("sketches.tag.shared") },
    tile.builtAsPoc && { key: "built", label: t("sketches.tag.builtAsPoc") },
  ].filter((tag): tag is { key: string; label: string } => Boolean(tag));
  return (
    <Link href={href} className="sk-card" data-testid={`sketch-tile-${tile.sessionId}-${tile.key}`}>
      <div className="sk-shot">
        {tile.hasShot
          ? <AuthedImage path={shot} alt={tile.key} />
          : <span className="sk-noshot">{t("sketches.noShot")}</span>}
      </div>
      <div className="sk-body">
        <div className="sk-title"><span>{tile.key}</span><span className="sk-v mono">{tile.version > 1 ? t("sketches.versions", { version: tile.version }) : `v${tile.version}`}</span></div>
        <div className="sk-from">
          {isPoc ? t("sketches.chip.poc") : t("sketches.chip.workItOut")}{tile.subject ? ` · ${tile.subject}` : ""}
        </div>
        {tags.length > 0 && (
          <div className="sk-tags">
            {tags.map((tag) => <span key={tag.key} className={`sk-tag ${tag.key}`} data-testid={`sketch-tag-${tag.key}`}>{tag.label}</span>)}
          </div>
        )}
        <div className="sk-when">{[ago(t, tile.at), tile.author].filter(Boolean).join(" · ")}</div>
      </div>
    </Link>
  );
}
