"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useEffect, useMemo, useState } from "react";
import { useT } from "@/hooks/useT";
import type { TextKey } from "@/lib/i18n/translate";
import { pocChatPagePath, pocChatResumePath } from "@/lib/pocRevisionPath";
import { discardPocDraft, getPocDetail, putPocVariables, type PocDetail } from "@/lib/pocsApi";
import { ConfirmDialog, useConfirmDialog } from "@/components/dialog/ConfirmDialog";
import { DialogComposer } from "@/components/dialog/DialogComposer";
import { removalQuestion } from "@/hooks/useDialogUploads";
import { DialogTranscript } from "@/components/dialog/DialogTranscript";
import { DialogWorking } from "@/components/dialog/DialogWorking";
import { QuestionBatchCard } from "@/components/dialog/QuestionBatchCard";
import { hasExpired } from "@/components/dialog/approvalDecision";
import { batchOf } from "@/components/dialog/questionBatch";
import { DialogPaneHandle, paneWidthStyle, usePaneWidth } from "@/components/dialog/DialogPaneHandle";
import { POCS_HOME } from "@/lib/pocAccess";
import { deletePocChat, pocChatImagePath } from "@/lib/pocChatApi";
import "@/styles/spec-dialog.css";
import { PreviewFrame, shownAddress, usePocPreview, type PreviewStatus } from "./PreviewFrame";
import { PublishPopover } from "./PublishPopover";
import { PocVariablesPanel } from "./PocVariablesPanel";
import type { QuestionVariableStore } from "@/components/dialog/QuestionBatchCard";
import type { ComposerSecretStore } from "@/components/dialog/SecretShapeNotice";
import { PocDiscard } from "@/components/pocs/PocDiscard";
import { usePocChat } from "./usePocChat";
import { useStickToBottom } from "./useStickToBottom";
import { SketchPanel } from "@/components/dialog/sketch/SketchPanel";
import { heldSlot, newestSketch, openingSlot, sketchKeys, type SketchRef, type SketchSlot } from "@/components/dialog/sketch/sketchKeys";
import { useSketch } from "@/components/dialog/sketch/useSketch";
import type { SpecDialogMock } from "@/types/spec-dialog";
import { pocSketchDoor } from "./pocSketchDoor";
import { PocSketchSwitch } from "./PocSketchSwitch";

// 2026-12-07-77d3g: Chat a PoC — the approved mock (2026-12-07) in the dashboard's own colours. The header: back, the
// PoC's title, a ZIP badge, the sandbox's state, the preview's address with reload and open-in-tab, and Publish. Left the
// conversation — Work it out's transcript, its option-list question card and its composer; right the live preview. A new
// conversation has no PoC until the agent shapes one; the page then moves to the PoC's own address. Someone else writing
// (the writer claim's 409) leaves the page reading along, naming them.
// 2026-12-10-0bcec: the conversation and the preview split the page at a handle the person drags — half and half at
// first, the width remembered in this browser under a key of its own — and the composer takes screenshots and files.
// 2026-12-10-8f86: the workspace holds the Publish popover open and closes it when the person sends a message; a
// conversation without a PoC offers Start a new chat, which leaves it (it stays on the PoC list) for a fresh one.
// 2026-12-11-4f08: an attached image carries Remove in the transcript — the PoC chat has no uploads panel — asked first in
// Work it out's words, since a removal cannot be undone.
// 2026-12-14-666cd: once the conversation has a PoC, the plus's menu offers Variables and secrets — a panel over the preview
// with the detail page's editor — and the agent's request for a variable is a card that stores it through the same route.
// A line under the composer keeps passwords and keys out of the chat and opens the panel.
// 2026-12-14-666cc: once the conversation holds a sketch, a Sketch | Preview switch heads the right pane; a version the
// builder writes while the page is open switches to Sketch (666ca's panel on the PoC's sketch routes), and Build it like
// this accepts the shown version, says so as the person's message — the turn starts at once — and switches to Preview.
// The variables panel lies over whichever side is shown.

export const DETAIL_POLL_MS = 10_000;
const NO_MOCKS: SpecDialogMock[] = [];
/** 2026-12-10-0bcec: where this browser keeps the preview's width. */
export const SPLIT_KEY = "codeably.poc-chat-split";
/** The handle's track: the shell has no conversations' bar beside the preview. */
const HANDLE_PX = 9;

const SANDBOX_WORDS: Partial<Record<PreviewStatus, TextKey>> = {
  waking: "pocs.chat.sandbox.waking", up: "pocs.chat.sandbox.up", asleep: "pocs.chat.sandbox.asleep",
  failed: "pocs.chat.sandbox.failed",
};
const SANDBOX_DOTS: Partial<Record<PreviewStatus, string>> = { waking: "run", up: "ok", asleep: "idle", failed: "bad" };

export function PocChatWorkspace({ pocId = null, dialogId = null }: { pocId?: number | null; dialogId?: string | null }) {
  const t = useT();
  const router = useRouter();
  const chat = usePocChat(pocId, dialogId, (opened) => router.replace(pocChatResumePath(opened)));
  const shaped = chat.view?.session?.pocId ?? null;
  // A new conversation that shaped its PoC moves to the PoC's own address, where the PoC routes serve it.
  useEffect(() => {
    if (pocId === null && shaped !== null) router.replace(pocChatPagePath(shaped));
  }, [pocId, shaped, router]);

  const detail = usePocDetail(pocId);
  const poc = detail.poc;
  const fromZip = poc?.fromZip ?? false;
  const preview = usePocPreview(pocId, pocId !== null && poc !== null && !fromZip);
  const title = poc?.title || chat.view?.session?.subject || t("pocs.chat.newTitle");
  const question = chat.view?.question ?? null;
  const asked = question && (batchOf(question).length > 0 || question.pocVariable) && !hasExpired(question) ? question : null;
  const [varsOpen, setVarsOpen] = useState(false);
  const closeVars = useCallback(() => setVarsOpen(false), []);
  const mayAct = poc?.mayAct ?? false;
  const variableStore: QuestionVariableStore | undefined = pocId === null ? undefined : {
    mayStore: mayAct,
    store: (variable, value) => putPocVariables(pocId, { set: [{ name: variable.name, secret: variable.secret, value }], delete: [] }),
    wording: (variable) => ({
      label: t(variable.secret ? "pocs.chat.variable.labelSecret" : "pocs.chat.variable.labelPlain", { name: variable.name }),
      note: t("pocs.chat.variable.note"),
      who: t("pocs.chat.variable.who"),
      placeholder: variable.secret ? undefined : t("pocs.chat.variable.placeholderPlain"),
    }),
  };
  // 2026-12-14-666ce: a caught secret in the chat is stored as one of the PoC's secrets, once the chat has a PoC.
  const secretStore: ComposerSecretStore | undefined = pocId === null ? undefined : {
    owner: poc?.title || title,
    mayStore: mayAct,
    who: t("pocs.chat.variable.who"),
    store: (name, value) => putPocVariables(pocId, { set: [{ name, secret: true, value }], delete: [] }),
  };
  const address = shownAddress(preview.url);
  const [split, setSplit] = usePaneWidth(SPLIT_KEY);
  const transcript = useStickToBottom<HTMLDivElement>();
  const dialog = chat.dialogId;
  const sandbox = pocId !== null && !fromZip ? SANDBOX_WORDS[preview.status] : undefined;
  const [publishOpen, setPublishOpen] = useState(false);
  const send = (text: string, accepted = false) => {
    setPublishOpen(false);
    void chat.send(text, accepted);
  };
  const session = chat.view?.session ?? null;
  const sessionId = session?.sessionId ?? null;
  const mocks = session?.mocks ?? NO_MOCKS;
  const sketch = useSketch(sessionId, mocks);
  const sketchDoor = useMemo(() => (sessionId ? pocSketchDoor(sessionId) : undefined), [sessionId]);
  const newest = newestSketch(mocks);
  const shownSketch = heldSlot(sketch.shown, mocks);
  const opening = openingSlot(mocks);
  const [sketchFocus, setSketchFocus] = useState(false);
  const showSketch = (ref: SketchSlot) => {
    setSketchFocus(true);
    sketch.show(ref);
  };
  // Closed by the person: a version that opens itself afterwards leaves focus where it is.
  const closeSketch = () => {
    setSketchFocus(false);
    sketch.close();
  };
  // Accepted already by the panel: the message starts the turn that builds it, and the pane shows the preview.
  const build = (ref: SketchRef) => {
    closeSketch();
    send(t("pocs.chat.sketch.message", { key: ref.specId, version: ref.version }), true);
  };
  const confirmation = useConfirmDialog();
  const removeImage = async (imageId: number) => {
    const image = chat.view?.session?.images?.find((held) => held.id === imageId);
    if (!image) return;
    const question = removalQuestion(t, { kind: "image", image });
    if (!(await confirmation.ask(question, { confirmLabel: t("dialog.uploads.confirmRemove"), cancelLabel: t("dialog.uploads.keep") }))) return;
    await chat.removeImage(imageId);
  };
  // 2026-12-14-666cm: a chat without a PoC is deleted by its route (2026-12-12-7fb3), a draft PoC by its remove-draft run
  // (owner or pocs.admin).
  const deleteChat = async (id: string) => {
    if ((await deletePocChat(id)) === "running") throw new Error(t("pocs.chat.deleteRunning"));
  };
  const discard = pocId === null
    ? dialog ? { question: "pocs.discard.askChat" as const, run: () => deleteChat(dialog) } : null
    : poc?.state === "drafting" && poc.makers?.mayManage ? { question: "pocs.discard.askDraft" as const, run: () => discardPocDraft(pocId) } : null;
  const startNew = () => {
    chat.startNew();
    router.replace(pocChatPagePath());
  };

  return (
    <div className="pcw mock-dialog" data-testid="poc-chat-workspace">
      <header className="pcw-head">
        <Link href={POCS_HOME} className="pcw-back" aria-label={t("pocs.chat.back")} data-testid="poc-chat-back">
          <svg aria-hidden="true" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"
            strokeLinecap="round" strokeLinejoin="round"><path d="M15 18l-6-6 6-6" /></svg>
        </Link>
        <span className="pcw-title" data-testid="poc-chat-title">{title}</span>
        {fromZip && (
          <span className="pcw-badge" data-testid="poc-chat-zip">
            {poc?.latestRevision ? t("pocs.chat.fromZip", { revision: poc.latestRevision }) : t("pocs.chat.fromZipBare")}
          </span>
        )}
        {sandbox && (
          <span className="pcw-sandbox" data-testid="poc-chat-sandbox" data-status={preview.status}>
            <span className={`pcw-dot ${SANDBOX_DOTS[preview.status] ?? "idle"}`} aria-hidden="true" /> {t(sandbox)}
          </span>
        )}
        <div className="pcw-bar-wrap">
          <div className="pcw-bar" aria-label={t("pocs.chat.address.label")} role="group">
            <svg aria-hidden="true" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"
              strokeLinecap="round" strokeLinejoin="round"><rect x="3" y="4" width="18" height="12" rx="2" /><path d="M8 20h8" /></svg>
            <span className="pcw-bar-text mono" data-testid="poc-chat-address">
              {address ?? t(preview.status === "waking" ? preview.stage : "pocs.chat.address.none")}
            </span>
            <button type="button" className="pcw-icon" aria-label={t("pocs.chat.reload")} title={t("pocs.chat.reload")}
              disabled={!preview.url} onClick={preview.reload} data-testid="poc-chat-reload">
              <svg aria-hidden="true" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"
                strokeLinecap="round" strokeLinejoin="round"><path d="M21 12a9 9 0 1 1-3-6.7L21 8" /><path d="M21 3v5h-5" /></svg>
            </button>
            {preview.url ? (
              <a className="pcw-icon" href={preview.url} target="_blank" rel="noreferrer" aria-label={t("pocs.chat.openTab")}
                title={t("pocs.chat.openTab")} data-testid="poc-chat-open-tab"><OpenGlyph /></a>
            ) : (
              <button type="button" className="pcw-icon" aria-label={t("pocs.chat.openTab")} disabled data-testid="poc-chat-open-tab">
                <OpenGlyph />
              </button>
            )}
          </div>
        </div>
        {pocId === null && dialog && (
          <button type="button" className="btn" onClick={startNew} data-testid="poc-chat-start-new">{t("pocs.chat.startNew")}</button>
        )}
        {discard && (
          <PocDiscard question={t(discard.question)} discard={discard.run} onGone={() => router.push(POCS_HOME)} testId="poc-chat-discard"
            disabled={chat.view?.turn?.computing ?? false} />
        )}
        <PublishPopover poc={poc} open={publishOpen} onOpenChange={setPublishOpen} onPublished={detail.refresh} />
      </header>
      <div className="pcw-body" style={paneWidthStyle(split)}>
        <section className="pcw-chat" aria-label={t("pocs.chat.conversation")}>
          <div className="pcw-transcript" ref={transcript} data-testid="poc-chat-transcript">
            {chat.gone ? <p className="pcw-muted" data-testid="poc-chat-gone">{t("pocs.chat.gone")}</p> : (
              <>
                {chat.entries.length === 0 && !chat.working && (
                  <p className="pcw-muted" data-testid="poc-chat-greeting">
                    {pocId !== null && !chat.dialogId && !chat.failure ? t("pocs.chat.loading") : t("pocs.chat.greeting")}
                  </p>
                )}
                <DialogTranscript entries={chat.entries}
                  sketchDoor={sketchDoor} onOpenSketch={sketchDoor ? showSketch : undefined}
                  imagePath={dialog ? (imageId) => pocChatImagePath(dialog, imageId) : undefined}
                  onRemoveImage={dialog ? (imageId) => void removeImage(imageId) : undefined} />
                {asked && !chat.readAlong && (
                  <QuestionBatchCard key={asked.questionId} question={asked} onSend={send} variable={variableStore} />
                )}
                {chat.working && (
                  <DialogWorking readings={[]} activity={chat.view?.turn?.steps ?? []} since={null} />
                )}
              </>
            )}
            {chat.failure && <p className="pcw-refusal" role="alert" data-testid="poc-chat-failed">{t("pocs.chat.failed", { message: chat.failure })}</p>}
          </div>
          {chat.readAlong ? (
            <div className="pcw-read-along" role="status" data-testid="poc-chat-read-along">
              <b>{t("pocs.chat.readAlong.title")}</b>
              <span>{chat.readAlong}</span>
              <button type="button" className="btn" onClick={chat.writeAgain} data-testid="poc-chat-write-again">
                {t("pocs.chat.readAlong.retry")}
              </button>
            </div>
          ) : !chat.gone && (
            <DialogComposer
              disabled={pocId !== null && !chat.dialogId}
              onSend={send}
              onAttach={dialog ? chat.attach : undefined}
              onAttachSite={dialog ? chat.attachSite : undefined}
              note={chat.uploadNote}
              placeholder={t(chat.entries.length === 0 ? "pocs.chat.placeholderFirst" : "pocs.chat.placeholder")}
              secretStore={secretStore}
              menuEntry={pocId !== null ? { key: "variables", label: t("pocs.chat.variables.title"), onPick: () => setVarsOpen(true) } : undefined}
            />
          )}
          {!chat.gone && !chat.readAlong && (
            <p className="pcw-hint" data-testid="poc-chat-secret-hint">
              <span>{t("pocs.chat.hint.noSecrets")}</span>
              {pocId !== null && (
                <button type="button" onClick={() => setVarsOpen(true)} data-testid="poc-chat-secret-hint-open">
                  {t("pocs.chat.hint.open")}
                </button>
              )}
            </p>
          )}
        </section>
        <DialogPaneHandle onResize={setSplit} beside={HANDLE_PX} />
        <section className="pcw-app" aria-label={t("pocs.chat.app")}>
          {newest && sketchDoor && (
            <PocSketchSwitch count={sketchKeys(mocks).length} onSketch={shownSketch !== null}
              onSketchPick={() => shownSketch ?? showSketch(opening ?? newest)}
              onPreviewPick={closeSketch} />
          )}
          <div className="pcw-pane" hidden={shownSketch !== null} data-testid="poc-chat-pane-preview-body">
            <PreviewFrame preview={preview} title={title} hasPoc={pocId !== null} fromZip={fromZip} />
          </div>
          {shownSketch && sketchDoor && (
            <SketchPanel
              door={sketchDoor}
              mocks={mocks}
              shown={shownSketch}
              onShow={sketch.show}
              ratified={session?.ratifiedMocks ?? null}
              filed={false}
              onClose={closeSketch}
              onBuild={build}
              busy={chat.working || chat.readAlong !== null || question !== null}
              focusOnOpen={sketchFocus}
            />
          )}
          {varsOpen && pocId !== null && <PocVariablesPanel pocId={pocId} mayAct={mayAct} onClose={closeVars} />}
        </section>
      </div>
      <ConfirmDialog {...confirmation.dialog} />
    </div>
  );
}

function OpenGlyph() {
  return (
    <svg aria-hidden="true" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"
      strokeLinecap="round" strokeLinejoin="round">
      <path d="M14 4h6v6" /><path d="M20 4l-9 9" /><path d="M18 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1h5" />
    </svg>
  );
}

/** The PoC, re-read every few seconds — its run under way, its revision, its preview state. */
function usePocDetail(pocId: number | null): { poc: PocDetail | null; refresh: () => void } {
  const [poc, setPoc] = useState<PocDetail | null>(null);
  const read = useCallback(() => {
    if (pocId === null) return;
    void getPocDetail(pocId).then((detail) => setPoc(detail)).catch(() => {});
  }, [pocId]);
  useEffect(() => {
    read();
    const timer = setInterval(read, DETAIL_POLL_MS);
    return () => clearInterval(timer);
  }, [read]);
  return { poc, refresh: read };
}
