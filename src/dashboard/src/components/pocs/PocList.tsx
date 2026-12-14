"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { useT } from "@/hooks/useT";
import { useShellScope } from "@/hooks/useShellScope";
import type { PocList as PocListAnswer } from "@/lib/pocsApi";
import { cn } from "@/lib/utils";
import { PocCard } from "./PocCard";
import { PocChatCard } from "./PocChatCard";
import { PocEmpty } from "./PocEmpty";
import { PocStateLabel } from "./PocStateLabel";
import { PocTargetStrip } from "./PocTargetStrip";
import { PocTemplateDownload } from "./PocTemplateDownload";
import { pocDot, statesPresent } from "./pocStates";
import { pocChatPagePath, pocChatResumePath } from "@/lib/pocRevisionPath";
import { useOpenPocChats } from "./useOpenPocChats";

// 2026-11-23-933da: the PoCs a caller may see, as cards, with a pill per state present to narrow them, and the target
// strip below. Import ZIP is shown to whoever may import and opens the import page (2026-11-23-933db).
// 2026-12-02-7754: after Delete PoC the PoC page sends the reader here, and the list says which PoC was deleted.
// 2026-12-07-77d3a: Download template app beside Import ZIP, for every reader; the target strip names its version.
// 2026-12-07-77d3g: Chat a PoC is the primary action, for whoever may import; Import ZIP sits beside it as a plain button.
// 2026-12-10-8f86: the caller's chats that have no PoC yet are cards before the PoCs (on the unfiltered list), and Chat a
// PoC resumes the newest of them; the workspace offers a new one.
// 2026-12-14-666cm: a draft PoC and a chat without one are discarded from their card, which leaves the list at once.

const ALL = "";

export const POCS_IMPORT_PATH = "/pocs/import";

export function PocList({ list, showSettings, deleted }: { list: PocListAnswer; showSettings: boolean; deleted?: string | null }) {
  const t = useT();
  const scope = useShellScope();
  const [state, setState] = useState(ALL);
  const { chats: open, reload } = useOpenPocChats(list.mayImport);
  // 2026-12-14-666cm: a discarded card leaves at once; the open chats are read again, the PoCs on the next load.
  const [gone, setGone] = useState<ReadonlySet<string>>(new Set());
  const drop = (key: string) => setGone((held) => new Set(held).add(key));
  useEffect(() => setGone(new Set()), [list]); // a fresh list says what is left, a draft whose removal failed included
  const chats = open.filter((chat) => !gone.has(`chat-${chat.dialogId}`));
  const pocs = list.pocs.filter((poc) => !gone.has(`poc-${poc.id}`));
  const openChats = state === ALL ? chats : [];
  const states = statesPresent(pocs.map((poc) => poc.state));
  const shown = state === ALL ? pocs : pocs.filter((poc) => poc.state === state);
  const count = (s: string) => pocs.filter((poc) => poc.state === s).length;
  return (
    <>
      <div className="m-head">
        <div>
          <h1>{t("pocs.title")}</h1>
          <div className="msub">{t("pocs.sub")}</div>
        </div>
        <PocTemplateDownload version={list.templateVersion} installation={list.installationTemplate} />
        {list.mayImport && (
          <Link className="btn poc-import" href={POCS_IMPORT_PATH} data-testid="pocs-import">
            {t("pocs.import")}
          </Link>
        )}
        {list.mayImport && (
          <Link className="btn primary poc-chat-start" href={chats[0] ? pocChatResumePath(chats[0].dialogId) : pocChatPagePath()}
            data-testid="pocs-chat-start">
            {t("pocs.chat.start")}
          </Link>
        )}
      </div>
      {deleted && <div className="poc-acted" role="status" data-testid="pocs-deleted">{t("pocs.deleted", { name: deleted })}</div>}
      {pocs.length > 0 && (
        <div className="poc-pills" role="group" aria-label={t("pocs.filter.label")} data-testid="pocs-pills">
          <Pill on={state === ALL} onClick={() => setState(ALL)} testId="pocs-pill-all">
            {t("pocs.filter.all")} <b>{pocs.length}</b>
          </Pill>
          {states.map((s) => (
            <Pill key={s} on={state === s} onClick={() => setState(s)} testId={`pocs-pill-${s}`}>
              <span className={`poc-dot ${pocDot(s)}`} aria-hidden="true" /><PocStateLabel state={s} /> <b>{count(s)}</b>
            </Pill>
          ))}
        </div>
      )}
      {pocs.length === 0 && chats.length === 0 && <PocEmpty />}
      {pocs.length > 0 && shown.length === 0 && <div className="poc-empty">{t("pocs.filtered.empty")}</div>}
      {shown.length + openChats.length > 0 && (
        <div className="poc-grid" data-testid="pocs-grid">
          {openChats.map((chat) => (
            <PocChatCard key={chat.dialogId} chat={chat} onDiscarded={() => { drop(`chat-${chat.dialogId}`); reload(); }} />
          ))}
          {shown.map((poc) => <PocCard key={poc.id} poc={poc} onDiscarded={() => drop(`poc-${poc.id}`)} />)}
        </div>
      )}
      {/* 2026-12-01-82f2: the target's repositories and folders are operator detail; a PoC maker never sees them. */}
      {scope !== "pocs" && <PocTargetStrip targets={list.targets} showSettings={showSettings} templateVersion={list.templateVersion} />}
    </>
  );
}

function Pill({ on, onClick, testId, children }: { on: boolean; onClick: () => void; testId: string; children: React.ReactNode }) {
  return (
    <button type="button" className={cn("poc-pill", on && "on")} aria-pressed={on} onClick={onClick} data-testid={testId}>
      {children}
    </button>
  );
}
