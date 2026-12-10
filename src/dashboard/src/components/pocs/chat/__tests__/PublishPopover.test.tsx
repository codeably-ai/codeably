import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { ApiResponseError } from "@/lib/apiResponse";
import { useState } from "react";
import type { PocDetail } from "@/lib/pocsApi";
import { PublishPopover } from "../PublishPopover";

// 2026-12-07-77d3g: Publish — it posts to /publish, waits while a run is under way, and the address is checked while it
// may change and fixed after the first publish.
// 2026-12-10-8f86: no stages; the button names the PoC, and the popover closes after a successful publish.

const api = vi.hoisted(() => ({
  publishPoc: vi.fn(),
  checkPocAddress: vi.fn(),
  putPocAddress: vi.fn(),
}));

vi.mock("@/lib/pocChatApi", async (original) => ({
  ...(await original<typeof import("@/lib/pocChatApi")>()),
  publishPoc: api.publishPoc,
}));
vi.mock("@/lib/pocsApi", async (original) => ({
  ...(await original<typeof import("@/lib/pocsApi")>()),
  checkPocAddress: api.checkPocAddress, putPocAddress: api.putPocAddress,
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

/** The popover as the workspace holds it: open state lifted, closed by onOpenChange. */
function Held({ detail, onPublished }: { detail: PocDetail | null; onPublished: () => void }) {
  const [open, setOpen] = useState(false);
  return <PublishPopover poc={detail} open={open} onOpenChange={setOpen} onPublished={onPublished} />;
}

function openWith(detail: PocDetail | null, onPublished = vi.fn()) {
  render(<Held detail={detail} onPublished={onPublished} />);
  fireEvent.click(screen.getByTestId("poc-publish-open"));
  return onPublished;
}

beforeEach(() => {
  for (const mock of Object.values(api)) mock.mockReset();
});

describe("PublishPopover", () => {
  it("PublishPopover_PostsToPublish_NamingThePoc_AndClosesOnceItStarted", async () => {
    api.publishPoc.mockResolvedValue({ pocId: 7, revision: 1, runId: "r-1" });
    const onPublished = openWith(poc());

    expect(screen.getByTestId("poc-publish")).toHaveTextContent("About 6 minutes the first time");
    expect(screen.queryByTestId("poc-publish-stages")).not.toBeInTheDocument();
    expect(screen.getByTestId("poc-publish-go")).toHaveTextContent("Publish Field visits");
    fireEvent.click(screen.getByTestId("poc-publish-go"));

    await waitFor(() => expect(api.publishPoc).toHaveBeenCalledWith(7));
    await waitFor(() => expect(onPublished).toHaveBeenCalled());
    expect(screen.queryByTestId("poc-publish")).not.toBeInTheDocument();
    expect(api.putPocAddress).not.toHaveBeenCalled();
  });

  it("PublishPopover_DisabledWhileARunIsUnderWay_WithoutANote", () => {
    openWith(poc({ liveRunId: "r-2", latestRevision: 2 }));

    expect(screen.getByTestId("poc-publish-go")).toBeDisabled();
    expect(screen.getByTestId("poc-publish-go")).toHaveTextContent("Publish Field visits");
    expect(screen.queryByTestId("poc-publish-running")).not.toBeInTheDocument();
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
    expect(screen.getByTestId("poc-publish")).toBeInTheDocument();
  });

  it("PublishPopover_WithoutAPoc_SaysPublishComesOnceTheAppHasAName", () => {
    openWith(null);

    expect(screen.getByTestId("poc-publish-no-poc")).toHaveTextContent("once the app has a name");
    expect(screen.queryByTestId("poc-publish-go")).not.toBeInTheDocument();
  });
});
