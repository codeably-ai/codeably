import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { SpecDialogMock } from "@/types/spec-dialog";

// 2026-12-14-666ca: the sketch panel and its sandboxed frame.

const hoisted = vi.hoisted(() => ({ fetchHtml: vi.fn(), ratify: vi.fn() }));
vi.mock("@/lib/referenceFilesApi", () => ({
  fetchBlob: (...a: unknown[]) => hoisted.fetchHtml(...a),
  mockPath: (s: string, specId: string, version: number, part: string) => `/m/${s}/${specId}/${version}/${part}`,
}));
vi.mock("@/lib/specDialogApi", () => ({ ratifySpecMock: (...a: unknown[]) => hoisted.ratify(...a) }));

import { SketchPanel } from "../SketchPanel";
import { SKETCH_SANDBOX, SketchFrame, readText } from "../SketchFrame";
import { workItOutDoor, type SketchDoor } from "../sketchDoor";

const mock = (version: number, specId = "spec-a"): SpecDialogMock =>
  ({ specId, version, name: `${specId}-mock-v${version}`, at: `2026-12-14T10:0${version}:00Z`, hasShot: true });

beforeEach(() => {
  hoisted.fetchHtml.mockReset().mockImplementation((path: string) => {
    const [, , , specId, version] = path.split("/");
    return Promise.resolve(new Blob([`<button>${specId} v${version}</button>`]));
  });
  hoisted.ratify.mockReset().mockResolvedValue(undefined);
});

describe("SketchFrame", () => {
  it("RendersTheFetchedPage_AsSrcdoc_UnderTheSandbox_NoSrc", async () => {
    render(<SketchFrame htmlPath="/m/s-1/spec-a/2/html" specId="spec-a" version={2} />);
    const frame = await screen.findByTestId("sketch-frame");
    expect(frame.getAttribute("sandbox")).toBe("allow-scripts allow-forms");
    expect(SKETCH_SANDBOX).not.toContain("allow-same-origin");
    expect(frame.getAttribute("srcdoc")).toBe("<button>spec-a v2</button>");
    expect(frame.hasAttribute("src")).toBe(false);
    expect(hoisted.fetchHtml).toHaveBeenCalledWith("/m/s-1/spec-a/2/html");
  });

  it("AFailedRead_SaysSo_NeverShowsTheHtml", async () => {
    hoisted.fetchHtml.mockRejectedValue(new Error("403"));
    render(<SketchFrame htmlPath="/m/s-1/spec-a/1/html" specId="spec-a" version={1} />);
    expect(await screen.findByTestId("sketch-frame-failed")).toHaveTextContent("The sketch could not be loaded.");
    expect(screen.queryByTestId("sketch-frame")).not.toBeInTheDocument();
  });

  it("ReadText_ReadsABlob", async () => {
    expect(await readText(new Blob(["<p>x</p>"]))).toBe("<p>x</p>");
  });
});

describe("SketchPanel", () => {
  const props = (over: Partial<React.ComponentProps<typeof SketchPanel>> = {}) => ({
    door: workItOutDoor("s-1"),
    mocks: [mock(1), mock(2)],
    shown: { specId: "spec-a", version: 2 },
    onShow: vi.fn(),
    ratified: null,
    filed: false,
    onRatified: vi.fn(async () => {}),
    onClose: vi.fn(),
    ...over,
  });

  it("TheVersionSwitch_ShowsAnotherVersion_AndTheFrameReadsIt", async () => {
    const p = props();
    const view = render(<SketchPanel {...p} />);
    expect(screen.getByTestId("sketch-version-2")).toHaveAttribute("aria-pressed", "true");
    fireEvent.click(screen.getByTestId("sketch-version-1"));
    expect(p.onShow).toHaveBeenCalledWith({ specId: "spec-a", version: 1 });
    view.rerender(<SketchPanel {...p} shown={{ specId: "spec-a", version: 1 }} />);
    await waitFor(() => expect(hoisted.fetchHtml).toHaveBeenCalledWith("/m/s-1/spec-a/1/html"));
  });

  it("UseAsTemplate_RatifiesTheShownVersion", async () => {
    const p = props();
    render(<SketchPanel {...p} />);
    fireEvent.click(screen.getByTestId("sketch-use"));
    await waitFor(() => expect(hoisted.ratify).toHaveBeenCalledWith("s-1", "spec-a", 2));
    await waitFor(() => expect(p.onRatified).toHaveBeenCalled());
  });

  it("UseAsTemplate_HiddenOnTheRatifiedVersion_AndOnceFiled", () => {
    const view = render(<SketchPanel {...props({ ratified: { "spec-a": 2 } })} />);
    expect(screen.queryByTestId("sketch-use")).not.toBeInTheDocument();
    expect(screen.getByTestId("sketch-used")).toBeInTheDocument();
    view.unmount();
    render(<SketchPanel {...props({ filed: true })} />);
    expect(screen.queryByTestId("sketch-use")).not.toBeInTheDocument();
  });

  it("ARefusedRatification_IsShown", async () => {
    hoisted.ratify.mockRejectedValue(new Error("a turn is running"));
    render(<SketchPanel {...props()} />);
    fireEvent.click(screen.getByTestId("sketch-use"));
    expect(await screen.findByTestId("sketch-refused")).toHaveTextContent("a turn is running");
  });

  it("Close_CallsOnClose", () => {
    const p = props();
    render(<SketchPanel {...p} />);
    fireEvent.click(screen.getByTestId("sketch-close"));
    expect(p.onClose).toHaveBeenCalled();
  });

  // 2026-12-17-c4a2: the gallery replaces the key choice.
  it("AllSketches_ShowsOnlyWithSeveralSketches_AndLeadsToTheGallery", () => {
    const one = render(<SketchPanel {...props()} />);
    expect(screen.queryByTestId("sketch-all")).not.toBeInTheDocument();
    one.unmount();
    const p = props({ mocks: [mock(1), mock(2), mock(3, "spec-b")] });
    render(<SketchPanel {...p} />);
    fireEvent.click(screen.getByTestId("sketch-all"));
    expect(p.onShow).toHaveBeenCalledWith("all");
  });

  it("TheGallery_ShowsEverySketch_NewestFirst_AndATileOpensItsNewestVersion", () => {
    const p = props({ shown: "all", mocks: [mock(1), mock(2), mock(3, "spec-b"), mock(4, "spec-b")] });
    render(<SketchPanel {...p} />);
    const tiles = screen.getAllByTestId(/^sketch-tile-/).map((tile) => tile.getAttribute("data-testid"));
    expect(tiles).toEqual(["sketch-tile-spec-b", "sketch-tile-spec-a"]);
    expect(screen.getByTestId("sketch-tile-spec-b")).toHaveTextContent("v4 · 2 versions");
    expect(screen.queryByTestId("sketch-frame")).not.toBeInTheDocument();
    fireEvent.click(screen.getByTestId("sketch-tile-spec-a"));
    expect(p.onShow).toHaveBeenCalledWith({ specId: "spec-a", version: 2 });
  });

  it("OpenFullPage_LinksTheVersionsOwnPage_InANewTab", () => {
    render(<SketchPanel {...props()} />);
    const link = screen.getByTestId("sketch-page");
    expect(link).toHaveAttribute("href", "/sketches/view?origin=work-it-out&session=s-1&key=spec-a&v=2");
    expect(link).toHaveAttribute("target", "_blank");
  });

  // 2026-12-14-666cc: in a PoC conversation the action is Build it like this, through the door it is handed.
  it("BuildItLikeThis_AcceptsThroughTheDoor_ThenHandsTheVersionOn_OnEveryVersion", async () => {
    const accept = vi.fn(async () => {});
    const door: SketchDoor = { path: (k, v, part) => `/p/${k}/${v}/${part}`, accept, page: (k, v) => `/page/${k}/${v}` };
    const onBuild = vi.fn();
    render(<SketchPanel {...props({ door, onBuild, ratified: { "spec-a": 2 } })} />);
    expect(screen.queryByTestId("sketch-use")).not.toBeInTheDocument();
    expect(screen.queryByTestId("sketch-used")).not.toBeInTheDocument();
    await waitFor(() => expect(hoisted.fetchHtml).toHaveBeenCalledWith("/p/spec-a/2/html"));
    fireEvent.click(screen.getByTestId("sketch-build"));
    await waitFor(() => expect(onBuild).toHaveBeenCalledWith({ specId: "spec-a", version: 2 }));
    expect(accept).toHaveBeenCalledWith("spec-a", 2);
    expect(hoisted.ratify).not.toHaveBeenCalled();
  });

  it("BuildItLikeThis_WaitsWhileBusy_AndARefusalBuildsNothing", async () => {
    const onBuild = vi.fn();
    const door: SketchDoor = { path: (k, v, part) => `/p/${k}/${v}/${part}`, page: (k, v) => `/page/${k}/${v}`, accept: vi.fn(async () => { throw new Error("a turn is running"); }) };
    const view = render(<SketchPanel {...props({ door, onBuild, busy: true })} />);
    expect(screen.getByTestId("sketch-build")).toBeDisabled();
    view.rerender(<SketchPanel {...props({ door, onBuild })} />);
    fireEvent.click(screen.getByTestId("sketch-build"));
    expect(await screen.findByTestId("sketch-refused")).toHaveTextContent("a turn is running");
    expect(onBuild).not.toHaveBeenCalled();
  });
});
