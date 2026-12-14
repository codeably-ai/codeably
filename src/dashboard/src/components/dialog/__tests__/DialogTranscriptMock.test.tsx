import { beforeEach, describe, expect, it, vi } from "vitest";
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { DialogTranscript } from "../DialogTranscript";
import { withImages, withMocks } from "../transcriptImages";
import type { DialogEntry, TranscriptMock } from "@/hooks/useSpecDialog";

// 2026-10-13-8762r: a mock version the design partner wrote is an agent-side entry in the transcript —
// labelled with its spec and version, its desktop screenshot drawn over the shot route, and its whole
// page saved as a file, never opened from this origin.
const api = vi.hoisted(() => ({
  fetchBlob: vi.fn<(path: string) => Promise<Blob>>(async () => new Blob(["jpeg"])),
}));
vi.mock("@/lib/referenceFilesApi", async (actual) => ({
  ...(await actual<typeof import("@/lib/referenceFilesApi")>()),
  fetchBlob: (path: string) => api.fetchBlob(path),
}));

const said: DialogEntry = { key: "u-1", kind: "user", text: "show me the page", at: "2026-10-13T10:00:00Z" };
const replied: DialogEntry = { key: "a-1", kind: "agent", text: "here it is", at: "2026-10-13T10:05:00Z" };
const mock = (over: Partial<TranscriptMock> = {}): TranscriptMock => ({
  sessionId: "s-1", specId: "spec-a", version: 1, name: "spec-a-mock-v1", at: "2026-10-13T10:02:00Z", hasShot: true, ...over,
});

beforeEach(() => {
  api.fetchBlob.mockClear();
  URL.createObjectURL = vi.fn(() => "blob:mock");
  URL.revokeObjectURL = vi.fn();
});

describe("a mock in the transcript", () => {
  it("withImages_PlacesMocksByTime", () => {
    const placed = withImages([said, replied], [], [], [mock(), mock({ version: 2, name: "spec-a-mock-v2", at: "2026-10-13T10:06:00Z" })]);

    expect(placed.map((e) => e.key)).toEqual(["u-1", "mock-spec-a-v1", "a-1", "mock-spec-a-v2"]);
    expect(withMocks(placed, [mock(), mock({ version: 2, at: "2026-10-13T10:06:00Z" })])).toBe(placed);
    const refreshed = withMocks(withImages([said], [], [], [mock({ hasShot: false })]), [mock()]);
    expect(refreshed.find((e) => e.kind === "mock")?.mock?.hasShot).toBe(true);
  });

  it("DialogTranscript_MockEntry_ShowsScreenshotWithVersion", async () => {
    render(<DialogTranscript entries={withImages([said], [], [], [mock(), mock({ specId: "spec-b", name: "spec-b-mock-v1", hasShot: false })])} />);

    expect(screen.getByTestId("dialog-mock-spec-a-v1")).toHaveTextContent("Sketch v1 — spec-a");
    await waitFor(() => expect(screen.getByTestId("dialog-mock-shot-spec-a-v1").tagName).toBe("IMG"));
    expect(api.fetchBlob).toHaveBeenCalledWith("/api/spec-dialog/conversations/s-1/mocks/spec-a/1/shot");
    expect(screen.getByTestId("dialog-mock-unrendered-spec-b-v1")).toHaveTextContent("not rendered");
  });

  it("DialogTranscript_MockEntry_OpenHtml_DownloadsThePage", async () => {
    const clicked: string[] = [];
    const click = vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(function (this: HTMLAnchorElement) {
      clicked.push(this.download);
    });
    render(<DialogTranscript entries={withImages([said], [], [], [mock({ version: 3, name: "spec-a-mock-v3" })])} />);

    fireEvent.click(screen.getByTestId("dialog-mock-open-spec-a-v3"));

    await waitFor(() => expect(clicked).toEqual(["spec-a-mock-v3.html"]));
    expect(api.fetchBlob).toHaveBeenCalledWith("/api/spec-dialog/conversations/s-1/mocks/spec-a/3/html");
    click.mockRestore();
  });

  // 2026-12-14-666ca: where the surface can show it, the card's screenshot and Open open the version beside the chat.
  it("MockShot_TheCardAndOpen_OpenThatVersionBesideTheChat", () => {
    const onOpenSketch = vi.fn();
    const entries = withMocks([said, replied], [mock({ version: 2 })]);
    render(<DialogTranscript entries={entries} onOpenSketch={onOpenSketch} />);
    fireEvent.click(screen.getByTestId("dialog-mock-shot-open-spec-a-v2"));
    fireEvent.click(screen.getByTestId("dialog-mock-show-spec-a-v2"));
    expect(onOpenSketch.mock.calls).toEqual([[{ specId: "spec-a", version: 2 }], [{ specId: "spec-a", version: 2 }]]);
    expect(api.fetchBlob).not.toHaveBeenCalledWith(expect.stringMatching(/\/html$/));
  });

  // 2026-12-14-666cc: a PoC conversation's card reads its screenshot and page through the door it is handed.
  it("MockShot_WithADoor_ReadsShotAndPageThroughIt", async () => {
    const clicked: string[] = [];
    const click = vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(function (this: HTMLAnchorElement) {
      clicked.push(this.download);
    });
    const door = { path: (key: string, version: number, part: string) => `/api/pocs/sketches/s-1/${key}/${version}/${part}`, accept: vi.fn() };
    render(<DialogTranscript entries={withMocks([said], [mock({ specId: "start-page", name: "start-page-mock-v1" })])} sketchDoor={door} />);

    await waitFor(() => expect(api.fetchBlob).toHaveBeenCalledWith("/api/pocs/sketches/s-1/start-page/1/shot"));
    fireEvent.click(screen.getByTestId("dialog-mock-open-start-page-v1"));
    await waitFor(() => expect(clicked).toEqual(["start-page-mock-v1.html"]));
    expect(api.fetchBlob).toHaveBeenCalledWith("/api/pocs/sketches/s-1/start-page/1/html");
    click.mockRestore();
  });

  it("MockShot_WithoutASurface_OffersTheDownloadOnly", () => {
    render(<DialogTranscript entries={withMocks([said, replied], [mock()])} />);
    expect(screen.queryByTestId("dialog-mock-show-spec-a-v1")).not.toBeInTheDocument();
    expect(screen.getByTestId("dialog-mock-open-spec-a-v1")).toBeInTheDocument();
  });
});

