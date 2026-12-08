import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { ApiResponseError } from "@/lib/apiResponse";
import type { ChainStage } from "@/lib/pocChain";
import type { PocDetail } from "@/lib/pocsApi";
import { PublishPopover } from "../PublishPopover";
import { publishStages } from "../publishStages";

// 2026-12-07-77d3g: Publish — it posts to /publish and names the next revision, waits while a run is under way and then
// follows that run's stages, and the address is checked while it may change and fixed after the first publish.

const api = vi.hoisted(() => ({
  publishPoc: vi.fn(),
  checkPocAddress: vi.fn(),
  putPocAddress: vi.fn(),
  getPocRevisions: vi.fn(),
  fetchRunSteps: vi.fn(),
}));

vi.mock("@/lib/pocChatApi", async (original) => ({
  ...(await original<typeof import("@/lib/pocChatApi")>()),
  publishPoc: api.publishPoc,
}));
vi.mock("@/lib/pocsApi", async (original) => ({
  ...(await original<typeof import("@/lib/pocsApi")>()),
  checkPocAddress: api.checkPocAddress, putPocAddress: api.putPocAddress, getPocRevisions: api.getPocRevisions,
}));
vi.mock("@/lib/runStepsApi", async (original) => ({
  ...(await original<typeof import("@/lib/runStepsApi")>()),
  fetchRunSteps: api.fetchRunSteps,
}));

function poc(over: Partial<PocDetail> = {}): PocDetail {
  return {
    id: 7, name: "7-field-visits", title: "Field visits", address: "field-visits", project: "poc-ann", target: "main",
    host: "field-visits.poc.example", url: null, state: "drafting", ownerName: "Ann", lastRunId: null,
    desired: { replicas: 1, revision: null, imageDigest: null, readinessPath: null }, deletePending: false, mayAct: true,
    acts: { stop: false, start: false, rollback: false, apply: false, delete: false, remove: false },
    readinessPathMaxChars: 200, audit: [], liveRunId: null, latestRevision: null, previewState: "awake", fromZip: false,
    ...over,
  };
}

function openWith(detail: PocDetail | null, onPublished = vi.fn()) {
  render(<PublishPopover poc={detail} onPublished={onPublished} />);
  fireEvent.click(screen.getByTestId("poc-publish-open"));
  return onPublished;
}

beforeEach(() => {
  for (const mock of Object.values(api)) mock.mockReset();
  api.getPocRevisions.mockResolvedValue({ revisions: [] });
  api.fetchRunSteps.mockResolvedValue([]);
});

describe("PublishPopover", () => {
  it("PublishPopover_PostsToPublish_NamingTheFirstRevision_AndSaysHowLongTheFirstTakes", async () => {
    api.publishPoc.mockResolvedValue({ pocId: 7, revision: 1, runId: "r-1" });
    const onPublished = openWith(poc());

    expect(screen.getByTestId("poc-publish")).toHaveTextContent("About 6 minutes the first time");
    expect(screen.getByTestId("poc-publish-stages")).toHaveTextContent("Code and secret scan");
    expect(screen.getByTestId("poc-publish-stages")).toHaveTextContent("Build and image scan");
    expect(screen.getByTestId("poc-publish-stages")).toHaveTextContent("Rollout");
    fireEvent.click(screen.getByTestId("poc-publish-go"));

    expect(screen.getByTestId("poc-publish-go")).toHaveTextContent(/Publish revision 1|Publishing/);
    await waitFor(() => expect(api.publishPoc).toHaveBeenCalledWith(7));
    await waitFor(() => expect(onPublished).toHaveBeenCalled());
    expect(api.putPocAddress).not.toHaveBeenCalled();
  });

  it("PublishPopover_DisabledWhileARunIsUnderWay_FollowingItsStages", async () => {
    api.getPocRevisions.mockResolvedValue({ revisions: [{
      number: 2, state: "validated", digest: null, rolloutState: null, rolloutAt: null, runId: "r-2", commitSha: null,
      mayRollBack: false, current: false, uploadedAt: "2026-12-07T10:00:00Z", blockedStage: null,
    }] });
    openWith(poc({ liveRunId: "r-2", latestRevision: 2 }));

    expect(screen.getByTestId("poc-publish-go")).toBeDisabled();
    expect(screen.getByTestId("poc-publish-go")).toHaveTextContent("Publish revision 3");
    expect(screen.getByTestId("poc-publish-running")).toHaveTextContent("A run is under way");
    await waitFor(() => expect(api.fetchRunSteps).toHaveBeenCalledWith("r-2", undefined, 7));
  });

  it("PublishPopover_AddressFixedAfterTheFirstPublish", () => {
    openWith(poc({ latestRevision: 1, state: "ready" }));

    expect(screen.getByTestId("poc-publish-address")).toHaveAttribute("readonly");
    expect(screen.getByTestId("poc-publish-fixed")).toHaveTextContent("Fixed since the first publish");
    expect(screen.getByTestId("poc-publish")).toHaveTextContent("You can keep chatting meanwhile");
    expect(screen.getByTestId("poc-publish")).not.toHaveTextContent("About 6 minutes");
  });

  it("PublishPopover_BeforeTheFirstPublish_AChangedAddressIsChecked_AndWrittenBeforePublishing", async () => {
    api.checkPocAddress.mockResolvedValue({ available: true, reason: null, host: "site-log.poc.example" });
    api.putPocAddress.mockResolvedValue({ address: "site-log", host: "site-log.poc.example", applyRunId: null });
    api.publishPoc.mockResolvedValue({ pocId: 7, revision: 1, runId: "r-1" });
    openWith(poc());

    fireEvent.change(screen.getByTestId("poc-publish-address"), { target: { value: "site-log" } });
    expect(screen.getByTestId("poc-publish-go")).toBeDisabled();
    await waitFor(() => expect(screen.getByTestId("poc-publish-check")).toHaveTextContent("Free"));
    expect(api.checkPocAddress).toHaveBeenCalledWith("main", "site-log", 7, expect.anything());
    fireEvent.click(screen.getByTestId("poc-publish-go"));

    await waitFor(() => expect(api.publishPoc).toHaveBeenCalledWith(7));
    expect(api.putPocAddress).toHaveBeenCalledWith(7, "site-log");
  });

  it("PublishPopover_ARefusedPublish_SaysWhy", async () => {
    api.publishPoc.mockRejectedValue(new ApiResponseError("/api/pocs/7/publish", 409, "HTTP 409", "Revision 1 is unchanged."));
    openWith(poc());

    fireEvent.click(screen.getByTestId("poc-publish-go"));

    expect(await screen.findByTestId("poc-publish-refused")).toHaveTextContent("Publish did not start: Revision 1 is unchanged.");
  });

  it("PublishPopover_WithoutAPoc_SaysPublishComesOnceTheAppHasAName", () => {
    openWith(null);

    expect(screen.getByTestId("poc-publish-no-poc")).toHaveTextContent("once the app has a name");
    expect(screen.queryByTestId("poc-publish-go")).not.toBeInTheDocument();
  });
});

describe("publishStages", () => {
  const stage = (id: ChainStage["id"], look: ChainStage["look"]): ChainStage => ({ id, look, sentence: "pocs.story.blocked" });

  it("publishStages_GroupsTheChainIntoScanBuildRollout", () => {
    const chain = [
      stage("upload", "done"), stage("codeScan", "done"), stage("sourceCommit", "done"),
      stage("build", "done"), stage("imageScan", "running"), stage("push", "pending"),
      stage("seal", "pending"), stage("gitops", "pending"), stage("rollout", "pending"), stage("live", "pending"),
    ];

    expect(publishStages(chain).map((s) => [s.id, s.look])).toEqual([["scan", "done"], ["build", "running"], ["rollout", "pending"]]);
  });

  it("publishStages_ABadStageMakesItsGroupBad_WithoutAChainAllArePending", () => {
    expect(publishStages([stage("codeScan", "bad"), stage("upload", "done")])[0]!.look).toBe("bad");
    expect(publishStages(null).every((s) => s.look === "pending")).toBe(true);
  });
});
