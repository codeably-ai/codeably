import { act, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { ApiResponseError } from "@/lib/apiResponse";
import type { PocDetail } from "@/lib/pocsApi";
import type { SpecDialogView } from "@/types/spec-dialog";
import { PocChatWorkspace } from "../PocChatWorkspace";
import { HEARTBEAT_MS, WAKING_POLL_MS, statusOf, shownAddress } from "../PreviewFrame";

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
  replace: vi.fn(),
}));

vi.mock("@/lib/pocChatApi", async (original) => ({
  ...(await original<typeof import("@/lib/pocChatApi")>()),
  openPocChat: api.openPocChat, readPocChat: api.readPocChat, sendPocChat: api.sendPocChat,
  wakePocPreview: api.wakePocPreview, touchPocPreview: api.touchPocPreview, getPocPreviewUrl: api.getPocPreviewUrl,
  publishPoc: api.publishPoc,
}));
vi.mock("@/lib/pocsApi", async (original) => ({
  ...(await original<typeof import("@/lib/pocsApi")>()),
  getPocDetail: api.getPocDetail,
}));
vi.mock("next/navigation", async (original) => ({
  ...(await original<typeof import("next/navigation")>()),
  useRouter: () => ({ replace: api.replace, push: vi.fn(), refresh: vi.fn(), back: vi.fn(), forward: vi.fn(), prefetch: vi.fn() }),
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

beforeEach(() => {
  for (const mock of Object.values(api)) mock.mockReset();
  api.openPocChat.mockResolvedValue({ dialogId: "poc-chat-1", sessionId: "s-1", project: "poc-ann", pocId: 7 });
  api.readPocChat.mockResolvedValue(view());
  api.touchPocPreview.mockResolvedValue(undefined);
  api.getPocPreviewUrl.mockResolvedValue({ url: PREVIEW_URL, expiresAt: "2026-12-07T10:05:00Z" });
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

    expect(await screen.findByTestId("poc-preview-waking")).toHaveTextContent("Waking the preview");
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

  it("PocChatWorkspace_ARefusedWake_ShowsTheServersSentence", async () => {
    const sentence = "4 previews are awake on this installation, which is pocs.preview.max_awake (4).";
    api.getPocDetail.mockResolvedValue(detail({ previewState: "asleep" }));
    api.wakePocPreview.mockRejectedValue(new ApiResponseError("/api/pocs/7/preview/wake", 409, "HTTP 409", sentence));

    render(<PocChatWorkspace pocId={7} />);

    expect(await screen.findByTestId("poc-preview-refused")).toHaveTextContent(`The preview did not wake: ${sentence}`);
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

  it("shownAddress_DropsTheViewToken", () => {
    expect(shownAddress(PREVIEW_URL)).toBe("field-visits-preview.poc.example");
    expect(shownAddress(null)).toBeNull();
  });
});
