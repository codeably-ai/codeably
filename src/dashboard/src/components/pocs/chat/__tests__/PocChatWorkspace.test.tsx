import { act, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { ApiResponseError } from "@/lib/apiResponse";
import type { PocDetail } from "@/lib/pocsApi";
import type { SpecDialogView } from "@/types/spec-dialog";
import { PocChatWorkspace } from "../PocChatWorkspace";
import { HEARTBEAT_MS, SYNC_STEP, WAKING_POLL_MS, statusOf, shownAddress, waitWord } from "../PreviewFrame";
import { SPLIT_KEY } from "../PocChatWorkspace";
import type { RunStepRow } from "@/lib/runStepsApi";

// 2026-12-07-77d3g: the Chat a PoC workspace — the iframe from preview/url, an asleep preview woken on open and followed
// until it is up, the heartbeat only while the page is visible, a ZIP PoC's line, a new conversation before its PoC, the
// writer claim's read-along and a refused wake's sentence.

const api = vi.hoisted(() => ({
  openPocChat: vi.fn(),
  readPocChat: vi.fn(),
  sendPocChat: vi.fn(),
  wakePocPreview: vi.fn(),
  touchPocPreview: vi.fn(),
  getPocPreviewUrl: vi.fn(),
  publishPoc: vi.fn(),
  getPocDetail: vi.fn(),
  getPocVariables: vi.fn(),
  putPocVariables: vi.fn(),
  replace: vi.fn(),
  uploadPocChatImage: vi.fn(),
  uploadPocChatReferences: vi.fn(),
  deletePocChatImage: vi.fn(),
  fetchRunSteps: vi.fn(),
  fetchBlob: vi.fn(),
  push: vi.fn(),
  deletePocChat: vi.fn(),
  discardPocDraft: vi.fn(),
  acceptPocSketch: vi.fn(),
}));

vi.mock("@/lib/pocChatApi", async (original) => ({
  ...(await original<typeof import("@/lib/pocChatApi")>()),
  openPocChat: api.openPocChat, readPocChat: api.readPocChat, sendPocChat: api.sendPocChat,
  wakePocPreview: api.wakePocPreview, touchPocPreview: api.touchPocPreview, getPocPreviewUrl: api.getPocPreviewUrl,
  publishPoc: api.publishPoc, uploadPocChatImage: api.uploadPocChatImage, uploadPocChatReferences: api.uploadPocChatReferences,
  deletePocChatImage: api.deletePocChatImage, deletePocChat: api.deletePocChat, acceptPocSketch: api.acceptPocSketch,
}));
vi.mock("@/lib/referenceFilesApi", async (original) => ({
  ...(await original<typeof import("@/lib/referenceFilesApi")>()),
  fetchBlob: api.fetchBlob,
}));
vi.mock("@/lib/runStepsApi", async (original) => ({
  ...(await original<typeof import("@/lib/runStepsApi")>()),
  fetchRunSteps: api.fetchRunSteps,
}));
vi.mock("@/lib/pocsApi", async (original) => ({
  ...(await original<typeof import("@/lib/pocsApi")>()),
  getPocDetail: api.getPocDetail, getPocVariables: api.getPocVariables, putPocVariables: api.putPocVariables,
  discardPocDraft: api.discardPocDraft,
}));
vi.mock("next/navigation", async (original) => ({
  ...(await original<typeof import("next/navigation")>()),
  useRouter: () => ({ replace: api.replace, push: api.push, refresh: vi.fn(), back: vi.fn(), forward: vi.fn(), prefetch: vi.fn() }),
}));

const PREVIEW_URL = "https://field-visits-preview.poc.example/?codeably_view=token";

function detail(over: Partial<PocDetail> = {}): PocDetail {
  return {
    id: 7, name: "7-field-visits", title: "Field visits", address: "field-visits", project: "poc-ann", target: "main",
    host: "field-visits.poc.example", url: null, state: "drafting", ownerName: "Ann", lastRunId: null,
    desired: { replicas: 1, revision: null, imageDigest: null, readinessPath: null }, deletePending: false, mayAct: true,
    acts: { stop: false, start: false, rollback: false, apply: false, delete: false, remove: false },
    readinessPathMaxChars: 200, audit: [], liveRunId: null, latestRevision: null, previewState: "awake", fromZip: false,
    ...over,
  };
}

function view(over: Partial<SpecDialogView> = {}): SpecDialogView {
  return {
    dialogId: "poc-chat-1",
    session: {
      sessionId: "s-1", scope: { name: "poc-ann", repos: [] } as never, transcript: [], lastActivityAt: "2026-12-07T10:00:00Z",
      subject: null, proposal: null, filing: null, proposalTurn: null, images: [], ticket: null, pocId: 7,
    },
    projects: [], question: null, turn: { computing: false, elapsedSeconds: 0, steps: [], turnStartedAt: null },
    ...over,
  };
}

let visibility: DocumentVisibilityState = "visible";
// This jsdom build ships no localStorage; a Map stands in for it, as in DialogDecisionWords.test.
const stored = new Map<string, string>();

beforeEach(() => {
  for (const mock of Object.values(api)) mock.mockReset();
  api.openPocChat.mockResolvedValue({ dialogId: "poc-chat-1", sessionId: "s-1", project: "poc-ann", pocId: 7 });
  api.readPocChat.mockResolvedValue(view());
  api.touchPocPreview.mockResolvedValue(undefined);
  api.getPocPreviewUrl.mockResolvedValue({ url: PREVIEW_URL, expiresAt: "2026-12-07T10:05:00Z" });
  api.fetchRunSteps.mockResolvedValue([]);
  api.fetchBlob.mockResolvedValue(new Blob(["png"]));
  stored.clear();
  Object.defineProperty(window, "localStorage", {
    configurable: true,
    value: {
      getItem: (k: string) => stored.get(k) ?? null,
      setItem: (k: string, v: string) => void stored.set(k, v),
      removeItem: (k: string) => void stored.delete(k),
    },
  });
  visibility = "visible";
  Object.defineProperty(document, "visibilityState", { configurable: true, get: () => visibility });
});

afterEach(() => {
  vi.useRealTimers();
});

describe("PocChatWorkspace", () => {
  it("PocChatWorkspace_AnUpPreview_ShowsTheIframeFromPreviewUrl_AndItsAddressWithoutTheToken", async () => {
    api.getPocDetail.mockResolvedValue(detail());
    api.wakePocPreview.mockResolvedValue({ pocId: 7, state: "awake", runId: null });

    render(<PocChatWorkspace pocId={7} />);

    expect(await screen.findByTestId("poc-preview-frame")).toHaveAttribute("src", PREVIEW_URL);
    expect(screen.getByTestId("poc-chat-address")).toHaveTextContent("field-visits-preview.poc.example");
    expect(screen.getByTestId("poc-chat-open-tab")).toHaveAttribute("href", PREVIEW_URL);
    expect(screen.getByTestId("poc-chat-sandbox")).toHaveTextContent("Sandbox up");
    expect(screen.getByTestId("poc-chat-title")).toHaveTextContent("Field visits");
    expect(api.openPocChat).toHaveBeenCalledWith(7, undefined, expect.anything());
  });

  it("PocChatWorkspace_AnAsleepPreview_IsWokenOnOpen_AndShownOnceItIsUp", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    api.getPocDetail.mockResolvedValueOnce(detail({ previewState: "asleep" })).mockResolvedValue(detail({ previewState: "awake" }));
    api.wakePocPreview.mockResolvedValue({ pocId: 7, state: "waking", runId: "r-wake" });

    render(<PocChatWorkspace pocId={7} />);

    expect(await screen.findByTestId("poc-preview-waking")).toHaveTextContent("Starting the preview");
    await waitFor(() => expect(screen.getByTestId("poc-chat-address")).toHaveTextContent("Starting the preview"));
    await waitFor(() => expect(api.wakePocPreview).toHaveBeenCalledTimes(1));
    await waitFor(() => expect(screen.getByTestId("poc-chat-sandbox")).toHaveTextContent("Sandbox waking"));
    await act(async () => { await vi.advanceTimersByTimeAsync(WAKING_POLL_MS); });
    expect(await screen.findByTestId("poc-preview-frame")).toHaveAttribute("src", PREVIEW_URL);
  });

  it("PocChatWorkspace_Heartbeat_TouchesEachMinute_OnlyWhileThePageIsVisible", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    api.getPocDetail.mockResolvedValue(detail());
    api.wakePocPreview.mockResolvedValue({ pocId: 7, state: "awake", runId: null });
    render(<PocChatWorkspace pocId={7} />);
    await screen.findByTestId("poc-preview-frame");

    await act(async () => { await vi.advanceTimersByTimeAsync(HEARTBEAT_MS); });
    expect(api.touchPocPreview).toHaveBeenCalledTimes(1);

    visibility = "hidden";
    await act(async () => { await vi.advanceTimersByTimeAsync(HEARTBEAT_MS * 2); });
    expect(api.touchPocPreview).toHaveBeenCalledTimes(1);

    // Back on the page, the preview is woken again: it may have slept meanwhile.
    visibility = "visible";
    act(() => { document.dispatchEvent(new Event("visibilitychange")); });
    await waitFor(() => expect(api.wakePocPreview).toHaveBeenCalledTimes(2));
  });

  it("PocChatWorkspace_AZipPoc_SaysChangesShowAfterPublish_AndWakesNothing", async () => {
    api.getPocDetail.mockResolvedValue(detail({ fromZip: true, latestRevision: 4, state: "ready", previewState: null }));

    render(<PocChatWorkspace pocId={7} />);

    expect(await screen.findByTestId("poc-preview-zip")).toHaveTextContent("Changes show at its address after Publish");
    expect(screen.getByTestId("poc-chat-zip")).toHaveTextContent("From ZIP · revision 4");
    expect(screen.queryByTestId("poc-chat-sandbox")).not.toBeInTheDocument();
    expect(api.wakePocPreview).not.toHaveBeenCalled();
  });

  it("PocChatWorkspace_ARefusedWake_SaysOnePlainSentence_NeverTheServersReason", async () => {
    const sentence = "4 previews are awake on this installation, which is pocs.preview.max_awake (4).";
    api.getPocDetail.mockResolvedValue(detail({ previewState: "asleep" }));
    api.wakePocPreview.mockRejectedValue(new ApiResponseError("/api/pocs/7/preview/wake", 409, "HTTP 409", sentence));

    render(<PocChatWorkspace pocId={7} />);

    const refused = await screen.findByTestId("poc-preview-refused");
    expect(refused).toHaveTextContent("The preview cannot start right now.");
    expect(refused).not.toHaveTextContent("max_awake");
    expect(screen.getByTestId("poc-preview-wake")).toHaveTextContent("Try again");
  });

  it("PocChatWorkspace_AFailedWake_SaysOnePlainSentence_WithTryAgain", async () => {
    api.getPocDetail.mockResolvedValue(detail({ previewState: "failed" }));
    api.wakePocPreview.mockResolvedValue({ pocId: 7, state: "failed", runId: null });

    render(<PocChatWorkspace pocId={7} />);

    expect(await screen.findByTestId("poc-preview-failed")).toHaveTextContent("The preview did not start this time.");
  });

  // 2026-12-10-1df7: a PoC whose chat has not written its first version yet waits with the spinner, never "asleep",
  // and a failed preview is re-read, so the wake the chat's next turn starts is followed until it is up.
  it("PocChatWorkspace_APocNeverWoken_WaitsWithTheSpinner_UntilItsSeedWakesIt", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    api.getPocDetail.mockResolvedValueOnce(detail({ previewState: null })).mockResolvedValueOnce(detail({ previewState: null }))
      .mockResolvedValue(detail({ previewState: "awake" }));
    api.wakePocPreview.mockResolvedValue({ pocId: 7, state: null, runId: null });

    render(<PocChatWorkspace pocId={7} />);

    expect(await screen.findByTestId("poc-preview-waking")).toHaveTextContent("Starting the preview");
    await act(async () => { await vi.advanceTimersByTimeAsync(WAKING_POLL_MS); });
    expect(screen.queryByTestId("poc-preview-wake")).toBeNull();
    await act(async () => { await vi.advanceTimersByTimeAsync(WAKING_POLL_MS); });
    expect(await screen.findByTestId("poc-preview-frame")).toHaveAttribute("src", PREVIEW_URL);
  });

  it("PocChatWorkspace_AFailedPreview_IsReRead_AndShownOnceALaterWakeBringsItUp", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    api.getPocDetail.mockResolvedValueOnce(detail({ previewState: "failed" })).mockResolvedValue(detail({ previewState: "awake" }));
    api.wakePocPreview.mockResolvedValue({ pocId: 7, state: "failed", runId: null });

    render(<PocChatWorkspace pocId={7} />);

    expect(await screen.findByTestId("poc-preview-failed")).toBeInTheDocument();
    await act(async () => { await vi.advanceTimersByTimeAsync(WAKING_POLL_MS); });
    await act(async () => { await vi.advanceTimersByTimeAsync(WAKING_POLL_MS); });
    expect(await screen.findByTestId("poc-preview-frame")).toHaveAttribute("src", PREVIEW_URL);
  });

  it("PocChatWorkspace_WhileWaking_ShowsASpinnerAndTheWakesStep_FromItsRunSteps", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    api.getPocDetail.mockResolvedValue(detail({ previewState: "syncing" }));
    api.wakePocPreview.mockResolvedValue({ pocId: 7, state: "waking", runId: "r-wake" });
    api.fetchRunSteps.mockResolvedValue([step(SYNC_STEP, "running")]);

    render(<PocChatWorkspace pocId={7} />);
    expect(await screen.findByTestId("poc-preview-stage")).toHaveTextContent("Starting the preview");
    // The poll restarts once the wake's run id arrives, which may land after the stage first shows: advance a poll per
    // try instead of once, or a slow runner spends the one advance on the interval the run id replaces.
    for (let poll = 0; poll < 3 && !screen.getByTestId("poc-preview-stage").textContent?.includes("Transferring"); poll++)
      await act(async () => { await vi.advanceTimersByTimeAsync(WAKING_POLL_MS); });

    expect(screen.getByTestId("poc-preview-stage")).toHaveTextContent("Transferring your files");
    expect(api.fetchRunSteps).toHaveBeenCalledWith("r-wake", undefined, 7);
    expect(screen.getByTestId("poc-preview-waking").querySelector(".pcw-spinner")).not.toBeNull();
  });

  it("PocChatWorkspace_TheDivider_StoresItsWidthUnderItsOwnKey_AndStartsAtHalf", async () => {
    api.getPocDetail.mockResolvedValue(detail());
    api.wakePocPreview.mockResolvedValue({ pocId: 7, state: "awake", runId: null });
    render(<PocChatWorkspace pocId={7} />);
    const handle = await screen.findByTestId("dialog-pane-handle");
    const body = handle.parentElement!;
    expect(body.style.getPropertyValue("--dl-pane-w")).toBe("");

    fireEvent.keyDown(handle, { key: "ArrowLeft" });

    expect(Number(window.localStorage.getItem(SPLIT_KEY))).toBeGreaterThan(0);
    expect(window.localStorage.getItem("codeably.dialog-pane-width")).toBeNull();
    expect(body.style.getPropertyValue("--dl-pane-w")).toMatch(/px$/);
  });

  it("PocChatWorkspace_TheComposer_OffersAttachments_AndPostsAScreenshotToThePocRoute", async () => {
    api.getPocDetail.mockResolvedValue(detail());
    api.wakePocPreview.mockResolvedValue({ pocId: 7, state: "awake", runId: null });
    api.uploadPocChatImage.mockResolvedValue({ id: 31, mediaType: "image/png", at: "2026-12-10T08:00:00Z", length: 4 });
    render(<PocChatWorkspace pocId={7} />);
    await waitFor(() => expect(api.readPocChat).toHaveBeenCalled());

    const input = await waitFor(() => {
      const found = document.querySelector<HTMLInputElement>("input[type=file][accept^='image']");
      expect(found).not.toBeNull();
      return found!;
    });
    const shot = new File([new Uint8Array([1, 2, 3, 4])], "shot.png", { type: "image/png" });
    fireEvent.change(input, { target: { files: [shot] } });

    await waitFor(() => expect(api.uploadPocChatImage).toHaveBeenCalledWith("poc-chat-1", shot));
  });

  // 2026-12-11-4f08: an attached image stands among the turns, read from the PoC route, opens full size, and is removed by
  // the PoC route after the page's question; the read that follows takes it out.
  it("PocChatWorkspace_AnAttachedImage_IsShown_OpensFullSize_AndIsRemovedByThePocRoute", async () => {
    URL.createObjectURL = vi.fn(() => "blob:image-31");
    URL.revokeObjectURL = vi.fn();
    api.getPocDetail.mockResolvedValue(detail());
    api.wakePocPreview.mockResolvedValue({ pocId: 7, state: "awake", runId: null });
    api.deletePocChatImage.mockResolvedValue(undefined);
    const shot = { id: 31, mediaType: "image/png", at: "2026-12-07T09:30:00Z" };
    api.readPocChat.mockResolvedValue(view({ session: { ...view().session!, images: [shot] } }));
    render(<PocChatWorkspace pocId={7} />);

    await waitFor(() => expect(screen.getByTestId("dialog-image-31")).toHaveAttribute("src", "blob:image-31"));
    expect(api.fetchBlob).toHaveBeenCalledWith("/api/pocs/chat/poc-chat-1/images/31");
    fireEvent.click(screen.getByTestId("dialog-image-31-open"));
    expect(await screen.findByTestId("dialog-image-view")).toBeInTheDocument();
    fireEvent.click(screen.getByTestId("dialog-image-view-close"));
    expect(screen.queryByTestId("dialog-image-view")).not.toBeInTheDocument();

    fireEvent.click(screen.getByTestId("dialog-image-remove-31"));
    api.readPocChat.mockResolvedValue(view());
    fireEvent.click(await screen.findByTestId("confirm-dialog-confirm"));

    await waitFor(() => expect(api.deletePocChatImage).toHaveBeenCalledWith("poc-chat-1", 31));
    await waitFor(() => expect(screen.queryByTestId("dialog-turn-image")).not.toBeInTheDocument());
  });

  it("PocChatWorkspace_ARefusedImageRemoval_SaysWhyAtTheComposer", async () => {
    api.getPocDetail.mockResolvedValue(detail());
    api.wakePocPreview.mockResolvedValue({ pocId: 7, state: "awake", runId: null });
    api.deletePocChatImage.mockRejectedValue(new ApiResponseError("/api/pocs/chat/poc-chat-1/images/31", 409, "HTTP 409", "a turn is running"));
    api.readPocChat.mockResolvedValue(view({ session: { ...view().session!, images: [{ id: 31, mediaType: "image/png", at: "2026-12-07T09:30:00Z" }] } }));
    render(<PocChatWorkspace pocId={7} />);

    fireEvent.click(await screen.findByTestId("dialog-image-remove-31"));
    fireEvent.click(await screen.findByTestId("confirm-dialog-confirm"));

    expect((await screen.findByTestId("dialog-composer-upload-note")).textContent).toBe("a turn is running");
  });

  it("PocChatWorkspace_ANewConversation_HasNoPocYet_AndItsFirstMessageOpensIt", async () => {
    api.openPocChat.mockResolvedValue({ dialogId: "poc-chat-new", sessionId: "s-2", project: "poc-ann", pocId: null });
    api.readPocChat.mockResolvedValue(view({ session: { ...view().session!, pocId: null } }));

    render(<PocChatWorkspace />);

    expect(screen.getByTestId("poc-preview-none")).toHaveTextContent("once its first version is built");
    expect(screen.getByTestId("poc-chat-greeting")).toHaveTextContent("Describe what the app should do");
    expect(screen.getByTestId("poc-chat-title")).toHaveTextContent("New PoC");
    fireEvent.change(screen.getByTestId("dialog-composer-text"), { target: { value: "A log of site visits" } });
    fireEvent.click(screen.getByTestId("dialog-composer-send"));

    await waitFor(() => expect(api.openPocChat).toHaveBeenCalledWith(null, "A log of site visits"));
    expect(api.replace).toHaveBeenCalledWith("/pocs/chat?dialog=poc-chat-new");
    expect(api.getPocDetail).not.toHaveBeenCalled();
    expect(api.wakePocPreview).not.toHaveBeenCalled();
  });

  it("PocChatWorkspace_AConversationThatShapedItsPoc_MovesToThePocsOwnAddress", async () => {
    render(<PocChatWorkspace dialogId="poc-chat-1" />);

    await waitFor(() => expect(api.replace).toHaveBeenCalledWith("/pocs/7/chat"));
  });

  it("PocChatWorkspace_SomeoneElseWrites_ReadsAlongNamingThem", async () => {
    const held = "ann-person is writing in this PoC's conversation; read along, and write once they have been idle for pocs.chat.claim_idle_seconds.";
    api.getPocDetail.mockResolvedValue(detail());
    api.wakePocPreview.mockResolvedValue({ pocId: 7, state: "awake", runId: null });
    api.sendPocChat.mockRejectedValue(new ApiResponseError("/api/pocs/chat/poc-chat-1", 409, "HTTP 409", held));
    render(<PocChatWorkspace pocId={7} />);
    await waitFor(() => expect(screen.getByTestId("dialog-composer-send")).not.toBeDisabled());

    fireEvent.change(screen.getByTestId("dialog-composer-text"), { target: { value: "make the header blue" } });
    fireEvent.click(screen.getByTestId("dialog-composer-send"));

    expect(await screen.findByTestId("poc-chat-read-along")).toHaveTextContent(held);
    expect(api.sendPocChat).toHaveBeenCalledWith("poc-chat-1", "make the header blue");
    expect(screen.queryByTestId("dialog-composer-text")).not.toBeInTheDocument();
    fireEvent.click(screen.getByTestId("poc-chat-write-again"));
    expect(screen.getByTestId("dialog-composer-text")).toBeInTheDocument();
  });

  // 2026-12-10-8f86: the Publish popover closes when the person sends a message.
  it("PocChatWorkspace_SendingAMessage_ClosesThePublishPopover", async () => {
    api.getPocDetail.mockResolvedValue(detail());
    api.wakePocPreview.mockResolvedValue({ pocId: 7, state: "awake", runId: null });
    api.sendPocChat.mockResolvedValue(undefined);
    render(<PocChatWorkspace pocId={7} />);
    await waitFor(() => expect(screen.getByTestId("dialog-composer-send")).not.toBeDisabled());
    fireEvent.click(screen.getByTestId("poc-publish-open"));
    expect(screen.getByTestId("poc-publish")).toBeInTheDocument();

    fireEvent.change(screen.getByTestId("dialog-composer-text"), { target: { value: "make the header blue" } });
    fireEvent.click(screen.getByTestId("dialog-composer-send"));

    expect(screen.queryByTestId("poc-publish")).not.toBeInTheDocument();
    await waitFor(() => expect(api.sendPocChat).toHaveBeenCalledWith("poc-chat-1", "make the header blue"));
  });

  // 2026-12-10-8f86: a resumed conversation without a PoC offers a fresh one; a PoC's own conversation does not.
  it("PocChatWorkspace_AConversationWithoutAPoc_StartANewChat_LeavesItForAFreshOne", async () => {
    api.readPocChat.mockResolvedValue(view({
      session: { ...view().session!, pocId: null, transcript: [{ role: "user", text: "A log of site visits", at: "2026-12-07T10:00:00Z" }] as never },
    }));
    render(<PocChatWorkspace dialogId="poc-chat-old" />);
    await waitFor(() => expect(api.readPocChat).toHaveBeenCalledWith("poc-chat-old"));

    fireEvent.click(screen.getByTestId("poc-chat-start-new"));

    expect(api.replace).toHaveBeenCalledWith("/pocs/chat");
    expect(screen.queryByTestId("poc-chat-start-new")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-chat-greeting")).toHaveTextContent("Describe what the app should do");
    api.openPocChat.mockResolvedValue({ dialogId: "poc-chat-fresh", sessionId: "s-3", project: "poc-ann", pocId: null });
    fireEvent.change(screen.getByTestId("dialog-composer-text"), { target: { value: "A tool library" } });
    fireEvent.click(screen.getByTestId("dialog-composer-send"));
    await waitFor(() => expect(api.openPocChat).toHaveBeenCalledWith(null, "A tool library"));
  });

  it("PocChatWorkspace_APocsOwnConversation_OffersNoNewChat", async () => {
    api.getPocDetail.mockResolvedValue(detail());
    api.wakePocPreview.mockResolvedValue({ pocId: 7, state: "awake", runId: null });
    render(<PocChatWorkspace pocId={7} />);
    await waitFor(() => expect(api.readPocChat).toHaveBeenCalled());

    expect(screen.queryByTestId("poc-chat-start-new")).not.toBeInTheDocument();
  });

  it("PocChatWorkspace_AQuestionBatch_IsAskedWithItsOptions_AndAnsweredInOneMessage", async () => {
    api.getPocDetail.mockResolvedValue(detail());
    api.wakePocPreview.mockResolvedValue({ pocId: 7, state: "awake", runId: null });
    api.sendPocChat.mockResolvedValue(undefined);
    api.readPocChat.mockResolvedValue(view({
      question: {
        dialogId: "poc-chat-1", questionId: "q-1", kind: "choice", text: "Before I start, two things.", choices: [],
        batch: [
          { text: "Where does it keep its data?", choices: [{ label: "Database" }, { label: "Only in the browser" }], recommendedIndex: 0 },
          { text: "Do people have to sign in?", choices: [{ label: "Company sign-in" }, { label: "No sign-in" }], recommendedIndex: 1 },
        ],
      } as never,
    }));
    render(<PocChatWorkspace pocId={7} />);

    fireEvent.click(await screen.findByTestId("question-batch-send"));

    await waitFor(() => expect(api.sendPocChat).toHaveBeenCalledWith("poc-chat-1", expect.stringContaining("Database")));
    expect(api.sendPocChat.mock.calls[0][1]).toContain("No sign-in");
  });

  // 2026-12-14-666cd: Variables and secrets — the plus's menu entry and the hint's link open the panel over the preview;
  // a conversation without a PoC offers neither.
  it("PocChatWorkspace_TheMenuEntryAndTheHintLink_OpenTheVariablesPanel", async () => {
    api.getPocDetail.mockResolvedValue(detail());
    api.wakePocPreview.mockResolvedValue({ pocId: 7, state: "awake", runId: null });
    api.getPocVariables.mockResolvedValue({ variables: [{ name: "MAPS_API_KEY", kind: "secret", setBy: "ann", setAt: "2026-12-14T10:00:00Z", value: null }] });
    render(<PocChatWorkspace pocId={7} />);
    await waitFor(() => expect(api.readPocChat).toHaveBeenCalled());

    fireEvent.click(await screen.findByTestId("dialog-composer-attach"));
    fireEvent.click(screen.getByTestId("dialog-composer-attach-variables"));
    expect(await screen.findByTestId("poc-chat-variables")).toBeInTheDocument();
    await waitFor(() => expect(api.getPocVariables).toHaveBeenCalledWith(7, expect.anything()));
    fireEvent.click(screen.getByTestId("poc-chat-variables-close"));
    expect(screen.queryByTestId("poc-chat-variables")).not.toBeInTheDocument();

    expect(screen.getByTestId("poc-chat-secret-hint")).toHaveTextContent("No passwords or API keys in the chat.");
    fireEvent.click(screen.getByTestId("poc-chat-secret-hint-open"));
    expect(await screen.findByTestId("poc-chat-variables")).toBeInTheDocument();
  });

  it("PocChatWorkspace_AConversationWithoutAPoc_OffersNoVariables", async () => {
    api.openPocChat.mockResolvedValue({ dialogId: "poc-chat-new", sessionId: "s-2", project: "poc-ann", pocId: null });
    api.readPocChat.mockResolvedValue(view({ session: { ...view().session!, pocId: null } }));
    render(<PocChatWorkspace dialogId="poc-chat-new" />);
    await waitFor(() => expect(api.readPocChat).toHaveBeenCalled());

    fireEvent.click(await screen.findByTestId("dialog-composer-attach"));
    expect(screen.queryByTestId("dialog-composer-attach-variables")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-chat-secret-hint")).toHaveTextContent("No passwords or API keys in the chat.");
    expect(screen.queryByTestId("poc-chat-secret-hint-open")).not.toBeInTheDocument();
  });

  // 2026-12-14-666cm: the header offers Discard for a chat without a PoC (its delete route, 7fb3) and for a draft the caller manages
  // (its remove-draft run); after one confirm the page goes to the PoCs list.
  it("PocChatWorkspace_AChatWithoutAPoc_IsDiscarded_ThenThePageGoesToThePocs", async () => {
    api.openPocChat.mockResolvedValue({ dialogId: "poc-chat-new", sessionId: "s-2", project: "poc-ann", pocId: null });
    api.readPocChat.mockResolvedValue(view({ session: { ...view().session!, pocId: null } }));
    api.deletePocChat.mockResolvedValue("deleted");
    render(<PocChatWorkspace dialogId="poc-chat-new" />);

    fireEvent.click(await screen.findByTestId("poc-chat-discard"));
    fireEvent.click(screen.getByTestId("confirm-dialog-confirm"));

    await waitFor(() => expect(api.push).toHaveBeenCalledWith("/pocs"));
    expect(api.deletePocChat).toHaveBeenCalledWith("poc-chat-new");
  });

  it("PocChatWorkspace_ADraftItsCallerManages_IsDiscardedByItsRun_AReadyPocOffersNone", async () => {
    const makers = { ownerName: "Ann", coMakers: [], mayManage: true, mayChangeOwner: false, youOwn: true };
    api.getPocDetail.mockResolvedValue(detail({ makers }));
    api.wakePocPreview.mockResolvedValue({ pocId: 7, state: "awake", runId: null });
    api.discardPocDraft.mockResolvedValue({ runId: "r-discard" });
    const { unmount } = render(<PocChatWorkspace pocId={7} />);

    fireEvent.click(await screen.findByTestId("poc-chat-discard"));
    fireEvent.click(screen.getByTestId("confirm-dialog-confirm"));
    await waitFor(() => expect(api.discardPocDraft).toHaveBeenCalledWith(7));
    unmount();

    api.getPocDetail.mockResolvedValue(detail({ state: "ready", makers }));
    render(<PocChatWorkspace pocId={7} />);
    await waitFor(() => expect(screen.getByTestId("poc-chat-title")).toHaveTextContent("Field visits"));
    expect(screen.queryByTestId("poc-chat-discard")).not.toBeInTheDocument();
  });

  it("PocChatWorkspace_AVariableRequest_IsStoredOnItsCard_ThenAnsweredWithSet", async () => {
    api.getPocDetail.mockResolvedValue(detail());
    api.wakePocPreview.mockResolvedValue({ pocId: 7, state: "awake", runId: null });
    api.sendPocChat.mockResolvedValue(undefined);
    api.putPocVariables.mockResolvedValue({ runId: "r-vars", line: "set", applyRunId: null, applyNote: null });
    api.readPocChat.mockResolvedValue(view({
      question: {
        dialogId: "poc-chat-1", questionId: "q-var", kind: "freetext", text: "The map needs a key.", choices: [], at: "2026-12-14T10:00:00Z",
        expiresAt: null, pocVariable: { name: "MAPS_API_KEY", secret: true },
      },
    }));
    render(<PocChatWorkspace pocId={7} />);

    const input = await screen.findByTestId("secret-answer-input");
    expect(input).toHaveAttribute("type", "password");
    fireEvent.change(input, { target: { value: "maps-value-1" } });
    fireEvent.click(screen.getByTestId("secret-answer-store"));

    await waitFor(() => expect(api.sendPocChat).toHaveBeenCalledWith("poc-chat-1", "set"));
    expect(api.putPocVariables).toHaveBeenCalledWith(7, { set: [{ name: "MAPS_API_KEY", secret: true, value: "maps-value-1" }], delete: [] });
  });

  it("PocChatWorkspace_ATypedAnswerWhileAVariableWaits_ShowsTheRefusal_NotReadAlong", async () => {
    const notYet = "MAPS_API_KEY is not stored for this question yet.";
    api.getPocDetail.mockResolvedValue(detail());
    api.wakePocPreview.mockResolvedValue({ pocId: 7, state: "awake", runId: null });
    api.sendPocChat.mockRejectedValue(new ApiResponseError("/api/pocs/chat/poc-chat-1", 409, "HTTP 409", notYet));
    api.readPocChat.mockResolvedValue(view({
      question: {
        dialogId: "poc-chat-1", questionId: "q-var", kind: "freetext", text: "The map needs a key.", choices: [], at: "2026-12-14T10:00:00Z",
        expiresAt: null, pocVariable: { name: "MAPS_API_KEY", secret: true },
      },
    }));
    render(<PocChatWorkspace pocId={7} />);
    await screen.findByTestId("secret-answer-input");

    fireEvent.change(screen.getByTestId("dialog-composer-text"), { target: { value: "abc123" } });
    fireEvent.click(screen.getByTestId("dialog-composer-send"));

    expect(await screen.findByTestId("poc-chat-failed")).toHaveTextContent(notYet);
    expect(screen.queryByTestId("poc-chat-read-along")).not.toBeInTheDocument();
    expect(screen.getByTestId("secret-answer-input")).toBeInTheDocument();
  });
});

function step(commandName: string, status: string): RunStepRow {
  return {
    stepIndex: 5, stepName: commandName, displayName: null, commandName, status, durationSeconds: null, resultMessage: null,
    llmCalls: null, costUsd: null, sandboxCommands: null, subAgents: null,
  };
}

// 2026-12-14-666cc: the builder's sketches — the Sketch | Preview switch over the right pane, the PoC sketch routes, a new
// version selecting Sketch, and Build it like this.
describe("PocChatWorkspace sketches", () => {
  const sketch = (version: number) =>
    ({ specId: "start-page", version, name: `start-page-mock-v${version}`, at: `2026-12-14T10:0${version}:00Z`, hasShot: true });
  const withSketches = (...versions: number[]) => view({ session: { ...view().session!, mocks: versions.map(sketch) } });

  beforeEach(() => {
    api.getPocDetail.mockResolvedValue(detail());
    api.wakePocPreview.mockResolvedValue({ pocId: 7, state: "awake", runId: null });
    api.fetchBlob.mockImplementation(async (path: string) => new Blob([path.endsWith("/html") ? `<h1>${path}</h1>` : "jpeg"]));
  });

  it("NoSketch_NoSwitch_ThePreviewAlone", async () => {
    render(<PocChatWorkspace pocId={7} />);
    expect(await screen.findByTestId("poc-preview-frame")).toBeInTheDocument();
    await waitFor(() => expect(api.readPocChat).toHaveBeenCalled());
    expect(screen.queryByTestId("poc-chat-pane-switch")).not.toBeInTheDocument();
  });

  it("ASketch_HeadsThePaneWithTheSwitch_SketchShowsThePanelOnThePocRoutes", async () => {
    api.readPocChat.mockResolvedValue(withSketches(1));
    render(<PocChatWorkspace pocId={7} />);

    expect(await screen.findByTestId("poc-chat-pane-switch")).toBeInTheDocument();
    expect(screen.getByTestId("poc-chat-pane-preview")).toHaveAttribute("aria-pressed", "true");
    expect(await screen.findByTestId("dialog-mock-start-page-v1")).toBeInTheDocument();
    await waitFor(() => expect(api.fetchBlob).toHaveBeenCalledWith("/api/pocs/sketches/s-1/start-page/1/shot"));
    fireEvent.click(screen.getByTestId("poc-chat-pane-sketch"));

    expect(await screen.findByTestId("sketch-panel")).toBeInTheDocument();
    expect(screen.getByTestId("poc-chat-pane-preview-body")).not.toBeVisible();
    expect(await screen.findByTestId("sketch-frame")).toHaveAttribute("srcdoc", "<h1>/api/pocs/sketches/s-1/start-page/1/html</h1>");
    fireEvent.click(screen.getByTestId("poc-chat-pane-preview"));
    expect(screen.queryByTestId("sketch-panel")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-preview-frame")).toBeVisible();
  });

  it("ANewVersion_SelectsSketch", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    api.readPocChat.mockResolvedValueOnce(withSketches(1)).mockResolvedValue(withSketches(1, 2));
    render(<PocChatWorkspace pocId={7} />);
    expect(await screen.findByTestId("poc-chat-pane-switch")).toBeInTheDocument();
    expect(screen.queryByTestId("sketch-panel")).not.toBeInTheDocument();

    await act(async () => {
      await vi.advanceTimersByTimeAsync(10_000);
    });

    expect(await screen.findByTestId("sketch-panel")).toBeInTheDocument();
    expect(screen.getByTestId("sketch-version-2")).toHaveAttribute("aria-pressed", "true");
    expect(screen.getByTestId("poc-chat-pane-sketch")).toHaveAttribute("aria-pressed", "true");
  });

  it("BuildItLikeThis_AcceptsTheShownVersion_SendsTheMessage_AndSelectsPreview", async () => {
    api.readPocChat.mockResolvedValue(withSketches(1));
    api.acceptPocSketch.mockResolvedValue(undefined);
    api.sendPocChat.mockResolvedValue(undefined);
    render(<PocChatWorkspace pocId={7} />);
    fireEvent.click(await screen.findByTestId("poc-chat-pane-sketch"));

    fireEvent.click(await screen.findByTestId("sketch-build"));

    await waitFor(() => expect(api.sendPocChat).toHaveBeenCalledWith("poc-chat-1", "Build it like this: start-page v1"));
    expect(api.acceptPocSketch).toHaveBeenCalledWith("s-1", "start-page", 1);
    expect(screen.queryByTestId("sketch-panel")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-chat-pane-preview")).toHaveAttribute("aria-pressed", "true");
  });

  it("TheVariablesPanel_LiesOverTheSketch", async () => {
    api.readPocChat.mockResolvedValue(withSketches(1));
    api.getPocVariables.mockResolvedValue({ variables: [] });
    render(<PocChatWorkspace pocId={7} />);
    fireEvent.click(await screen.findByTestId("poc-chat-pane-sketch"));
    fireEvent.click(await screen.findByTestId("poc-chat-secret-hint-open"));

    expect(await screen.findByTestId("poc-chat-variables")).toBeInTheDocument();
    expect(screen.getByTestId("sketch-panel")).toBeInTheDocument();
  });
});

describe("PreviewFrame helpers", () => {
  it("statusOf_ReadsUpWakingFailedAndAsleep", () => {
    expect(statusOf("awake")).toBe("up");
    expect(statusOf("unsynced")).toBe("up");
    expect(statusOf("waking")).toBe("waking");
    expect(statusOf("syncing")).toBe("waking");
    expect(statusOf("failed")).toBe("failed");
    expect(statusOf(null)).toBe("asleep");
  });

  it("waitWord_NamesTheStepTheWakeIsAt", () => {
    expect(waitWord("waking", null)).toBe("pocs.preview.stage.starting");
    expect(waitWord("syncing", [])).toBe("pocs.preview.stage.building");
    expect(waitWord("syncing", [step(SYNC_STEP, "running")])).toBe("pocs.preview.stage.transferring");
    expect(waitWord("syncing", [step(SYNC_STEP, "success")])).toBe("pocs.preview.stage.building");
    expect(waitWord("unknown-state", [step(SYNC_STEP, "running")])).toBe("pocs.preview.stage.starting");
  });

  it("shownAddress_DropsTheViewToken", () => {
    expect(shownAddress(PREVIEW_URL)).toBe("field-visits-preview.poc.example");
    expect(shownAddress(null)).toBeNull();
  });
});
