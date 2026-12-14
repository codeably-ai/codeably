import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { SpecDialogMock } from "@/types/spec-dialog";

// 2026-12-14-666ca: the sketch panel and its sandboxed frame.

const hoisted = vi.hoisted(() => ({ fetchHtml: vi.fn(), ratify: vi.fn() }));
vi.mock("@/lib/referenceFilesApi", () => ({ fetchMockHtmlBlob: (...a: unknown[]) => hoisted.fetchHtml(...a) }));
vi.mock("@/lib/specDialogApi", () => ({ ratifySpecMock: (...a: unknown[]) => hoisted.ratify(...a) }));

import { SketchPanel } from "../SketchPanel";
import { SKETCH_SANDBOX, SketchFrame, readText } from "../SketchFrame";

const mock = (version: number, specId = "spec-a"): SpecDialogMock =>
  ({ specId, version, name: `${specId}-mock-v${version}`, at: `2026-12-14T10:0${version}:00Z`, hasShot: true });

beforeEach(() => {
  hoisted.fetchHtml.mockReset().mockImplementation((_s: string, specId: string, version: number) =>
    Promise.resolve(new Blob([`<button>${specId} v${version}</button>`])));
  hoisted.ratify.mockReset().mockResolvedValue(undefined);
});

describe("SketchFrame", () => {
  it("RendersTheFetchedPage_AsSrcdoc_UnderTheSandbox_NoSrc", async () => {
    render(<SketchFrame sessionId="s-1" specId="spec-a" version={2} />);
    const frame = await screen.findByTestId("sketch-frame");
    expect(frame.getAttribute("sandbox")).toBe("allow-scripts allow-forms");
    expect(SKETCH_SANDBOX).not.toContain("allow-same-origin");
    expect(frame.getAttribute("srcdoc")).toBe("<button>spec-a v2</button>");
    expect(frame.hasAttribute("src")).toBe(false);
    expect(hoisted.fetchHtml).toHaveBeenCalledWith("s-1", "spec-a", 2);
  });

  it("AFailedRead_SaysSo_NeverShowsTheHtml", async () => {
    hoisted.fetchHtml.mockRejectedValue(new Error("403"));
    render(<SketchFrame sessionId="s-1" specId="spec-a" version={1} />);
    expect(await screen.findByTestId("sketch-frame-failed")).toHaveTextContent("The sketch could not be loaded.");
    expect(screen.queryByTestId("sketch-frame")).not.toBeInTheDocument();
  });

  it("ReadText_ReadsABlob", async () => {
    expect(await readText(new Blob(["<p>x</p>"]))).toBe("<p>x</p>");
  });
});

describe("SketchPanel", () => {
  const props = (over: Partial<React.ComponentProps<typeof SketchPanel>> = {}) => ({
    sessionId: "s-1",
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
    await waitFor(() => expect(hoisted.fetchHtml).toHaveBeenCalledWith("s-1", "spec-a", 1));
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

  it("TheKeyChoice_ShowsOnlyWithSeveralSpecs_AndOpensTheNewestOfTheOther", () => {
    const one = render(<SketchPanel {...props()} />);
    expect(screen.queryByTestId("sketch-key")).not.toBeInTheDocument();
    one.unmount();
    const p = props({ mocks: [mock(1), mock(2), mock(3, "spec-b"), mock(4, "spec-b")] });
    render(<SketchPanel {...p} />);
    fireEvent.change(screen.getByTestId("sketch-key"), { target: { value: "spec-b" } });
    expect(p.onShow).toHaveBeenCalledWith({ specId: "spec-b", version: 4 });
  });
});
