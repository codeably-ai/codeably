import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { PocLifetime, PocList as PocListAnswer, PocRow } from "@/lib/pocsApi";
import { PocList } from "../PocList";
import { PocCard } from "../PocCard";
import { ShellScopeContext } from "@/components/shell/ShellScopeProvider";
import { runPath } from "@/lib/runPath";

// 2026-12-07-77d3a: the template download goes through the API module, which the tests replace.
const downloadTemplateApp = vi.fn<(version: string | null | undefined) => Promise<void>>();
const downloadInstallationTemplate = vi.fn<(fileName: string) => Promise<void>>(); // 2026-12-09-06d8
vi.mock("@/lib/pocsApi", async (importOriginal) => ({
  ...(await importOriginal<typeof import("@/lib/pocsApi")>()),
  downloadTemplateApp: (version: string | null | undefined) => downloadTemplateApp(version),
  downloadInstallationTemplate: (fileName: string) => downloadInstallationTemplate(fileName),
  discardPocDraft: (pocId: number) => discardPocDraft(pocId),
}));
const discardPocDraft = vi.hoisted(() => vi.fn()); // 2026-12-14-666cm

// 2026-12-10-8f86: the caller's open chats without a PoC come from the PoC chat API; none unless a test says so.
const listOpenPocChats = vi.hoisted(() => vi.fn());
const deletePocChat = vi.hoisted(() => vi.fn()); // 2026-12-12-7fb3
vi.mock("@/lib/pocChatApi", async (importOriginal) => ({
  ...(await importOriginal<typeof import("@/lib/pocChatApi")>()),
  listOpenPocChats: () => listOpenPocChats(),
  deletePocChat: (dialogId: string) => deletePocChat(dialogId),
}));
beforeEach(() => {
  listOpenPocChats.mockReset().mockResolvedValue([]);
  deletePocChat.mockReset().mockResolvedValue("deleted");
  discardPocDraft.mockReset().mockResolvedValue({ runId: "r-discard" });
});

const OURS = { id: "v2", fileName: "acme-template.zip", bytes: 2048, at: "2026-12-09T10:00:00Z" };

// 2026-11-23-933da: the PoCs list — the empty state, the target strip with its settings link for config readers, the
// cards and the state pills that narrow them.

const TARGETS = [{ name: "main", sourceRepo: "github/poc-source", root: "pocs" }];

function poc(id: number, name: string, state: string, lastRunId: string | null = null, latestRevision: number | null = null): PocRow {
  return {
    id, name, title: name, address: name, project: "poc-ann", target: "main", host: `${name}.poc.example.internal`, state, ownerName: "Ann", lastRunId,
    latestRevision,
  };
}

function list(pocs: PocRow[], mayImport = true): PocListAnswer {
  return { pocs, mayImport, targets: TARGETS };
}

describe("PocList", () => {
  // 2026-12-07-77d3a: Download template app beside Import ZIP, for every reader of the list; the strip names its version.
  it("PocList_DownloadTemplateApp_IsOfferedToEveryReader_AndDownloadsTheListedVersion", async () => {
    downloadTemplateApp.mockReset().mockResolvedValue(undefined);
    render(<PocList list={{ ...list([], false), templateVersion: "1.0.0" }} showSettings />);

    fireEvent.click(screen.getByTestId("pocs-template-download"));

    expect(screen.getByTestId("pocs-template-download")).toHaveTextContent(/Download template app|Downloading/);
    await waitFor(() => expect(downloadTemplateApp).toHaveBeenCalledWith("1.0.0"));
    expect(screen.getByTestId("pocs-template-version")).toHaveTextContent("Template app 1.0.0");
  });

  it("PocList_DownloadTemplateApp_AFailedDownloadSaysWhy", async () => {
    downloadTemplateApp.mockReset().mockRejectedValue(new Error("GET /api/pocs/template-app answered 503"));
    render(<PocList list={list([])} showSettings />);

    fireEvent.click(screen.getByTestId("pocs-template-download"));

    expect(await screen.findByTestId("pocs-template-failed")).toHaveTextContent("The download failed: GET /api/pocs/template-app answered 503");
  });

  // 2026-12-09-06d8: codeably's template and the installation's on offer together are a menu; codeably's entry says
  // Chat a PoC works with it.
  it("PocList_TwoTemplatesOnOffer_AreAMenu_CodeablysNotesChatAPoc", async () => {
    downloadTemplateApp.mockReset().mockResolvedValue(undefined);
    downloadInstallationTemplate.mockReset().mockResolvedValue(undefined);
    render(<PocList list={{ ...list([]), templateVersion: "1.0.0", installationTemplate: OURS }} showSettings />);

    expect(screen.queryByTestId("pocs-template-menu")).not.toBeInTheDocument();
    fireEvent.click(screen.getByTestId("pocs-template-download"));
    expect(screen.getByTestId("pocs-template-codeably")).toHaveTextContent("codeably template 1.0.0");
    expect(screen.getByTestId("pocs-template-codeably")).toHaveTextContent("Chat a PoC works with this one");
    expect(screen.getByTestId("pocs-template-installation")).toHaveTextContent("acme-template.zip");

    fireEvent.click(screen.getByTestId("pocs-template-installation"));
    await waitFor(() => expect(downloadInstallationTemplate).toHaveBeenCalledWith("acme-template.zip"));
    expect(downloadTemplateApp).not.toHaveBeenCalled();
    expect(screen.queryByTestId("pocs-template-menu")).not.toBeInTheDocument();
  });

  // 2026-12-09-06d8: with codeably's template turned off only the installation's is offered, as a plain button.
  it("PocList_OnlyTheInstallationsTemplate_IsAButtonThatDownloadsIt", async () => {
    downloadInstallationTemplate.mockReset().mockResolvedValue(undefined);
    render(<PocList list={{ ...list([]), templateVersion: null, installationTemplate: OURS }} showSettings />);

    fireEvent.click(screen.getByTestId("pocs-template-download"));

    await waitFor(() => expect(downloadInstallationTemplate).toHaveBeenCalledWith("acme-template.zip"));
    expect(screen.queryByTestId("pocs-template-menu")).not.toBeInTheDocument();
  });

  // 2026-12-02-7754: the PoC page sends the list here once Delete PoC's run deleted the PoC.
  it("PocList_AfterDeletePoc_SaysWhichPocWasDeleted", () => {
    render(<PocList list={list([poc(1, "shift-planner", "ready")])} showSettings deleted="Todo" />);
    expect(screen.getByTestId("pocs-deleted")).toHaveTextContent("Todo was deleted.");
  });

  it("PocList_WithoutADelete_ShowsNoNotice", () => {
    render(<PocList list={list([])} showSettings />);
    expect(screen.queryByTestId("pocs-deleted")).not.toBeInTheDocument();
  });

  it("PocList_NoPocs_ShowsTheEmptyStateAndTheTargetStrip", () => {
    render(<PocList list={list([])} showSettings />);
    expect(screen.getByTestId("pocs-empty")).toHaveTextContent("No PoCs yet");
    expect(screen.getByTestId("pocs-target-main")).toHaveTextContent("github/poc-source");
    expect(screen.getByTestId("pocs-target-main")).toHaveTextContent("pocs/");
    expect(screen.getByTestId("pocs-target-settings")).toHaveAttribute("href", "/config/settings/pocs");
    expect(screen.queryByTestId("pocs-pills")).not.toBeInTheDocument();
  });

  it("PocList_WithoutConfigRead_HidesTargetSettings", () => {
    render(<PocList list={list([])} showSettings={false} />);
    expect(screen.getByTestId("pocs-targets")).toBeInTheDocument();
    expect(screen.queryByTestId("pocs-target-settings")).not.toBeInTheDocument();
  });

  // 2026-12-07-77d3g: Download template app, Import ZIP and Chat a PoC (primary) — the last two for whoever may import.
  it("PocList_ThreeActions_ChatAPocIsPrimary_AndOnlyForWhoMayImport", () => {
    const { unmount } = render(<PocList list={list([])} showSettings />);
    expect(screen.getByTestId("pocs-template-download")).toHaveTextContent("Download template app");
    expect(screen.getByTestId("pocs-import")).toHaveTextContent("Import ZIP");
    expect(screen.getByTestId("pocs-chat-start")).toHaveTextContent("Chat a PoC");
    expect(screen.getByTestId("pocs-chat-start")).toHaveAttribute("href", "/pocs/chat");
    expect(screen.getByTestId("pocs-chat-start")).toHaveClass("primary");
    expect(screen.getByTestId("pocs-import")).not.toHaveClass("primary");
    unmount();

    render(<PocList list={list([], false)} showSettings />);
    expect(screen.queryByTestId("pocs-chat-start")).not.toBeInTheDocument();
    expect(screen.getByTestId("pocs-template-download")).toBeInTheDocument();
  });

  // 2026-12-10-8f86: a chat left before its PoC exists is a card, and Chat a PoC resumes the newest one.
  it("PocList_AnOpenChatWithoutAPoc_IsACard_AndChatAPocResumesTheNewest", async () => {
    listOpenPocChats.mockResolvedValue([
      { dialogId: "poc-chat-b", firstMessage: "A board of site visits per region", startedAt: "2026-12-10T09:00:00Z" },
      { dialogId: "poc-chat-a", firstMessage: "A tool library", startedAt: "2026-12-09T09:00:00Z" },
    ]);
    render(<PocList list={list([poc(1, "todo", "ready")])} showSettings />);

    const card = await screen.findByTestId("poc-chat-card-poc-chat-b");
    expect(card).toHaveTextContent("Chat in progress");
    expect(screen.getByTestId("poc-chat-card-poc-chat-b-first")).toHaveTextContent("A board of site visits per region");
    expect(screen.getByTestId("poc-chat-card-poc-chat-b-continue")).toHaveTextContent("Continue chat");
    expect(screen.getByTestId("poc-chat-card-poc-chat-b-continue")).toHaveAttribute("href", "/pocs/chat?dialog=poc-chat-b");
    expect(screen.getByTestId("poc-chat-card-poc-chat-a")).toBeInTheDocument();
    expect(screen.getByTestId("pocs-chat-start")).toHaveAttribute("href", "/pocs/chat?dialog=poc-chat-b");
    // A state pill narrows to PoCs; the chats have no state.
    fireEvent.click(screen.getByTestId("pocs-pill-ready"));
    expect(screen.queryByTestId("poc-chat-card-poc-chat-b")).not.toBeInTheDocument();
  });

  // 2026-12-12-7fb3: Delete asks once; confirmed, the card goes and Chat a PoC resumes the next chat; Cancel keeps it.
  it("PocChatCard_Delete_AsksOnce_ThenDropsTheCard_CancelKeepsIt", async () => {
    listOpenPocChats.mockResolvedValue([
      { dialogId: "poc-chat-b", firstMessage: "A board", startedAt: "2026-12-10T09:00:00Z" },
      { dialogId: "poc-chat-a", firstMessage: "A tool library", startedAt: "2026-12-09T09:00:00Z" },
    ]);
    render(<PocList list={list([])} showSettings />);

    fireEvent.click(await screen.findByTestId("poc-chat-card-poc-chat-b-delete"));
    expect(screen.getByTestId("poc-chat-card-poc-chat-b")).toHaveTextContent("Delete this chat? What was said is gone.");
    fireEvent.click(screen.getByTestId("poc-chat-card-poc-chat-b-cancel"));
    expect(deletePocChat).not.toHaveBeenCalled();
    expect(screen.getByTestId("poc-chat-card-poc-chat-b-continue")).toBeInTheDocument();

    fireEvent.click(screen.getByTestId("poc-chat-card-poc-chat-b-delete"));
    fireEvent.click(screen.getByTestId("poc-chat-card-poc-chat-b-confirm"));

    await waitFor(() => expect(screen.queryByTestId("poc-chat-card-poc-chat-b")).not.toBeInTheDocument());
    expect(deletePocChat).toHaveBeenCalledWith("poc-chat-b");
    expect(screen.getByTestId("pocs-chat-start")).toHaveAttribute("href", "/pocs/chat?dialog=poc-chat-a");
  });

  it("PocChatCard_Delete_WhileATurnRuns_SaysSoAndKeepsTheCard", async () => {
    listOpenPocChats.mockResolvedValue([{ dialogId: "poc-chat-a", firstMessage: "A tool library", startedAt: "2026-12-09T09:00:00Z" }]);
    deletePocChat.mockResolvedValue("running");
    render(<PocList list={list([])} showSettings />);

    fireEvent.click(await screen.findByTestId("poc-chat-card-poc-chat-a-delete"));
    fireEvent.click(screen.getByTestId("poc-chat-card-poc-chat-a-confirm"));

    expect(await screen.findByTestId("poc-chat-card-poc-chat-a-said")).toHaveTextContent("working on a reply");
    expect(screen.getByTestId("poc-chat-card-poc-chat-a")).toBeInTheDocument();
  });

  it("PocList_OnlyOpenChats_ShowTheirCardsInPlaceOfTheEmptyState", async () => {
    listOpenPocChats.mockResolvedValue([{ dialogId: "poc-chat-a", firstMessage: "A tool library", startedAt: "2026-12-09T09:00:00Z" }]);
    render(<PocList list={list([])} showSettings />);

    expect(await screen.findByTestId("poc-chat-card-poc-chat-a")).toBeInTheDocument();
    expect(screen.queryByTestId("pocs-empty")).not.toBeInTheDocument();
  });

  it("PocList_WhoMayNotImport_ReadsNoChats", () => {
    render(<PocList list={list([], false)} showSettings />);

    expect(listOpenPocChats).not.toHaveBeenCalled();
  });

  it("PocCard_ChatAboutIt_OnlyWhereTheCallerMayChangeThePoc_ContinueChatWhileInChat", () => {
    render(<PocList list={list([
      { ...poc(1, "mine", "ready"), mayChange: true, fromZip: true },
      { ...poc(2, "theirs", "ready"), mayChange: false },
      { ...poc(3, "drafted", "drafting"), mayChange: true, previewState: "awake" },
    ])} showSettings />);

    expect(screen.getByTestId("poc-card-1-chat")).toHaveTextContent("Chat about it");
    expect(screen.getByTestId("poc-card-1-chat")).toHaveAttribute("href", "/pocs/1/chat");
    expect(screen.getByTestId("poc-card-1-zip")).toHaveTextContent("from ZIP");
    expect(screen.queryByTestId("poc-card-2-chat")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-card-3-chat")).toHaveTextContent("Continue chat");
    expect(screen.getByTestId("poc-card-3")).toHaveTextContent("In chat");
    expect(screen.getByTestId("poc-card-3")).toHaveTextContent("not published yet");
    expect(screen.getByTestId("poc-card-3-preview")).toHaveTextContent("preview running");
    // The filter's In chat pill narrows to the drafting PoC.
    fireEvent.click(screen.getByTestId("pocs-pill-drafting"));
    expect(screen.getByTestId("pocs-pill-drafting")).toHaveTextContent("In chat");
    expect(screen.queryByTestId("poc-card-1")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-card-3")).toBeInTheDocument();
  });

  it("PocList_ImportButton_OpensTheImportPage_AndOnlyForWhoMayImport", () => {
    const view = render(<PocList list={list([])} showSettings />);
    expect(screen.getByTestId("pocs-import")).toHaveAttribute("href", "/pocs/import");
    expect(screen.getByTestId("pocs-import")).not.toHaveAttribute("aria-disabled");
    view.unmount();
    render(<PocList list={list([], false)} showSettings />);
    expect(screen.queryByTestId("pocs-import")).not.toBeInTheDocument();
  });

  it("PocList_Cards_ShowNameHostStateOwnerAndRun_AndPillsNarrowThem", () => {
    render(<PocList list={list([poc(1, "shift-planner", "ready", "r-9"), poc(2, "doc-search", "blocked")])} showSettings />);
    expect(screen.getByTestId("poc-card-1")).toHaveTextContent("shift-planner.poc.example.internal");
    expect(screen.getByTestId("poc-card-1")).toHaveTextContent("Ready");
    expect(screen.getByTestId("poc-card-1")).toHaveTextContent("by Ann");
    expect(screen.getByTestId("poc-card-1-run")).toHaveAttribute("href", "/jobs/r-9");
    expect(screen.queryByTestId("poc-card-1-url")).not.toBeInTheDocument(); // 2026-12-01-7cfbc: no url, the host is text
    // 2026-11-23-c81ed: the name links to the PoC's detail page.
    expect(screen.getByTestId("poc-card-1-detail")).toHaveAttribute("href", "/pocs/1");
    expect(screen.getByTestId("poc-card-1-detail")).toHaveTextContent("shift-planner");
    expect(screen.getByTestId("pocs-pill-all")).toHaveTextContent("2");

    fireEvent.click(screen.getByTestId("pocs-pill-blocked"));

    expect(screen.queryByTestId("poc-card-1")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-card-2")).toBeInTheDocument();
  });

  // 2026-11-23-933dc: a blocked PoC links to its latest revision, which says why; any other state does not.
  it("PocList_BlockedCard_LinksToItsLatestRevision", () => {
    render(<PocList list={list([poc(4, "doc-search", "blocked", "r-1", 3), poc(5, "shift-planner", "ready", null, 2)])} showSettings />);
    expect(screen.getByTestId("poc-card-4-why")).toHaveAttribute("href", "/pocs/4/revisions/3");
    expect(screen.getByTestId("poc-card-4-why")).toHaveTextContent("See why it is blocked");
    expect(screen.queryByTestId("poc-card-5-why")).not.toBeInTheDocument();
  });

  // 2026-11-23-c81ee: a card carries "Expires in N days" while the reminder window is open and "Expired" once it expired.
  it("PocList_LifetimeBadge_ExpiringAndExpired_NothingOtherwise", () => {
    const life = (over: Partial<PocLifetime>): PocLifetime => ({
      expiresAt: "2026-12-07T12:00:00Z", daysLeft: 13, windowOpen: false, expired: false, extensions: 0,
      ownerAllowance: 2, mayExtend: true, ...over,
    });
    render(<PocList list={list([
      { ...poc(1, "shift-planner", "ready"), lifetime: life({ windowOpen: true, daysLeft: 6 }) },
      { ...poc(2, "doc-search", "stopped"), lifetime: life({ expired: true, daysLeft: 0 }) },
      { ...poc(3, "todo", "ready"), lifetime: life({ daysLeft: 60 }) },
      poc(5, "old", "deleted"),
    ])} showSettings />);
    expect(screen.getByTestId("poc-card-1-lifetime")).toHaveTextContent("Expires in 6 days");
    expect(screen.getByTestId("poc-card-2-lifetime")).toHaveTextContent("Expired");
    expect(screen.getByTestId("poc-card-2-lifetime")).toHaveAttribute("data-lifetime", "expired");
    expect(screen.queryByTestId("poc-card-3-lifetime")).not.toBeInTheDocument();
    expect(screen.queryByTestId("poc-card-5-lifetime")).not.toBeInTheDocument();
  });

  // 2026-12-01-7cfbc: a ready PoC's address opens it.
  it("PocCard_WithUrl_LinksTheAddress", () => {
    render(<PocCard poc={{ id: 7, name: "todo", title: "todo", address: "todo", project: "poc-ann", target: "main", host: "todo.poc.example.internal",
      state: "ready", ownerName: "Ann", lastRunId: null, latestRevision: 1, url: "https://todo.poc.example.internal" }} />);
    expect(screen.getByTestId("poc-card-7-url")).toHaveAttribute("href", "https://todo.poc.example.internal");
  });

  // 2026-12-01-82f2: a PoC maker sees no repositories or folders of the target.
  it("PocList_PocOnlyCaller_ShowsNoTargetStrip", () => {
    render(<ShellScopeContext.Provider value="pocs"><PocList list={list([])} showSettings={false} /></ShellScopeContext.Provider>);
    expect(screen.queryByTestId("pocs-target-main")).not.toBeInTheDocument();
  });

  // 2026-12-02-5301: the list says the state only — a failed last run shows no failure text on the card (the PoC's own
  // page says it), and the status line and the Last run link stay.
  it("PocCard_AFailedLastRun_ShowsNoFailureText_KeepsStatusAndLastRun", () => {
    const failed = { ...poc(5, "todo", "failed", "r-5"), lastFailure: { runId: "r-5", pipeline: "poc-deploy", sentence: "Cloning failed", at: "2026-12-01T10:00:00Z" } };
    const { container } = render(<PocCard poc={failed} />);
    expect(screen.queryByTestId("poc-card-5-failure")).not.toBeInTheDocument();
    expect(screen.queryByTestId("poc-card-5-failure-steps")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-card-5")).not.toHaveTextContent("The last run failed");
    expect(screen.getByTestId("poc-card-5")).not.toHaveTextContent("Cloning failed");
    expect(screen.getByTestId("poc-card-5")).toHaveAttribute("data-state", "failed");
    expect(container.querySelector(".poc-state .poc-dot.bad")).not.toBeNull();
    expect(container.querySelector(".poc-state")).toHaveTextContent("Failed");
    expect(container.querySelector(".poc-state")).toHaveTextContent("by Ann");
    expect(screen.getByTestId("poc-card-5-run")).toHaveAttribute("href", runPath("r-5"));
  });

  // 2026-12-01-b518c: a card without a picture shows the built-in app icon, never the grey placeholder block.
  it("PocCard_WithoutAPicture_ShowsTheAppIcon_NoPlaceholder", () => {
    const { container } = render(<PocCard poc={poc(7, "plain", "ready")} />);
    expect(screen.getByTestId("poc-picture-7")).toHaveAttribute("data-picture", "icon");
    expect(screen.getByTestId("poc-app-icon")).toBeInTheDocument();
    expect(container.querySelector(".poc-shot")).toBeNull();
  });

  // 2026-12-01-9351b: a PoC the caller co-makes says so; one they own does not.
  it("PocCard_SharedWithYou_ShowsTheHint_OnlyThen", () => {
    const { rerender } = render(<PocCard poc={{ ...poc(9, "9-shared", "ready"), sharedWithYou: true }} />);
    expect(screen.getByTestId("poc-card-9-shared")).toHaveTextContent("Shared with you");
    rerender(<PocCard poc={poc(9, "9-shared", "ready")} />);
    expect(screen.queryByTestId("poc-card-9-shared")).toBeNull();
  });

  // 2026-12-01-b518d: the card names the PoC by its title, the technical key in small type beneath.
  it("PocCard_ShowsTheTitle_AndTheKeyBeneath", () => {
    render(<PocCard poc={{ ...poc(8, "8-shop", "ready"), title: "Shop", address: "shop" }} />);
    expect(screen.getByTestId("poc-card-8-detail")).toHaveTextContent("Shop");
    expect(screen.getByTestId("poc-card-8-key")).toHaveTextContent("8-shop");
  });

  // 2026-12-14-666cm: a draft its caller manages is discarded from its card after one confirm, and the card leaves at
  // once; a PoC past drafting, or a draft the caller does not manage, offers no Discard. A chat's card deletes (7fb3).
  it("PocList_DiscardADraftCard_StartsTheDraftRemoval_AndTheCardLeaves_AReadyCardHasNone", async () => {
    render(<PocList list={list([{ ...poc(3, "draft", "drafting"), mayManage: true }, { ...poc(4, "live", "ready"), mayManage: true },
      { ...poc(5, "shared-draft", "drafting"), mayManage: false }])} showSettings />);

    expect(screen.queryByTestId("poc-card-4-discard")).not.toBeInTheDocument();
    expect(screen.queryByTestId("poc-card-5-discard")).not.toBeInTheDocument();
    fireEvent.click(screen.getByTestId("poc-card-3-discard"));
    fireEvent.click(screen.getByTestId("confirm-dialog-confirm"));

    await waitFor(() => expect(screen.queryByTestId("poc-card-3")).not.toBeInTheDocument());
    expect(discardPocDraft).toHaveBeenCalledWith(3);
  });

  // 2026-12-15-3e37: the foot is one line — a draft says no 'No run yet' (its 'not published yet' does) and ends with
  // Discard, away from Continue chat; a ready card without a run still says it.
  it("PocCard_Foot_DraftEndsWithDiscard_WithoutNoRun_AReadyCardKeepsNoRun", () => {
    const { rerender } = render(
      <PocCard poc={{ ...poc(3, "draft", "drafting"), mayManage: true, mayChange: true }} onDiscarded={() => undefined} />);
    const foot = screen.getByTestId("poc-card-3-chat").parentElement!;
    expect(foot.lastElementChild).toBe(screen.getByTestId("poc-card-3-discard"));
    expect(foot.firstElementChild).toBe(screen.getByTestId("poc-card-3-chat"));
    expect(screen.queryByTestId("poc-card-3-no-run")).toBeNull();

    rerender(<PocCard poc={poc(4, "live", "ready")} />);
    expect(screen.getByTestId("poc-card-4-no-run")).toHaveTextContent("No run yet");
  });

  it("PocList_ARefusedDiscard_KeepsTheCard_AndSaysWhy", async () => {
    discardPocDraft.mockRejectedValue(new Error("A turn is running in this chat; discard it once it has answered."));
    render(<PocList list={list([{ ...poc(3, "draft", "drafting"), mayManage: true }])} showSettings />);

    fireEvent.click(screen.getByTestId("poc-card-3-discard"));
    fireEvent.click(screen.getByTestId("confirm-dialog-confirm"));

    expect(await screen.findByTestId("poc-card-3-discard-error")).toHaveTextContent("A turn is running");
    expect(screen.getByTestId("poc-card-3")).toBeInTheDocument();
  });
});
