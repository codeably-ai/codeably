import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { resetLanguage } from "@/lib/i18n/language";
import type { SketchTile } from "@/lib/sketchesApi";

// 2026-12-17-c4a2: one sketch on its own page — found among its door's tiles, its versions as pictures, the frame, the
// way on to its conversation, and the download.

const hoisted = vi.hoisted(() => ({ fetch: vi.fn(), blob: vi.fn(), replace: vi.fn() }));
vi.mock("@/lib/apiResponse", async (original) => ({
  ...(await original<typeof import("@/lib/apiResponse")>()),
  apiFetch: (...a: unknown[]) => hoisted.fetch(...a),
}));
vi.mock("@/lib/referenceFilesApi", async (original) => ({
  ...(await original<typeof import("@/lib/referenceFilesApi")>()),
  fetchBlob: (...a: unknown[]) => hoisted.blob(...a),
}));
vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: hoisted.replace, push: vi.fn() }) }));

import { SketchPage } from "../SketchPage";

const tile = (over: Partial<SketchTile> = {}): SketchTile => ({
  origin: "poc", sessionId: "s-2", key: "start-page", version: 3, hasShot: true, at: "2026-12-14T10:00:00Z",
  subject: "Visitor sign-in", author: "lena", openDialogId: null, pocId: 4, ratified: false, shared: false,
  builtAsPoc: false, ...over,
});
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status, headers: { "Content-Type": "application/json" } });

describe("SketchPage", () => {
  beforeEach(() => {
    resetLanguage("en");
    hoisted.fetch.mockReset().mockImplementation(() => Promise.resolve(json([tile(), tile({ key: "other" })])));
    hoisted.blob.mockReset().mockResolvedValue(new Blob(["<p>page</p>"]));
    hoisted.replace.mockReset();
    URL.createObjectURL = vi.fn(() => "blob:mock");
    URL.revokeObjectURL = vi.fn();
  });

  it("ShowsTheAskedVersion_FromItsDoor_WithEveryVersionAndTheConversation", async () => {
    render(<SketchPage origin="poc" sessionId="s-2" sketchKey="start-page" version={2} />);
    expect(await screen.findByTestId("sketch-frame")).toBeInTheDocument();
    expect(hoisted.fetch).toHaveBeenCalledWith("/api/pocs/sketches", expect.anything());
    expect(hoisted.blob).toHaveBeenCalledWith("/api/pocs/sketches/s-2/start-page/2/html");
    expect(screen.getByTestId("sketch-page-version-2")).toHaveAttribute("aria-pressed", "true");
    expect(screen.getAllByTestId(/^sketch-page-version-/)).toHaveLength(3);
    expect(screen.getByTestId("sketch-page-conversation")).toHaveAttribute("href", "/pocs/4/chat");
    fireEvent.click(screen.getByTestId("sketch-page-version-3"));
    expect(hoisted.replace).toHaveBeenCalledWith("/sketches/view?origin=poc&session=s-2&key=start-page&v=3");
  });

  it("NoVersion_ShowsTheNewest", async () => {
    render(<SketchPage origin="poc" sessionId="s-2" sketchKey="start-page" version={null} />);
    await screen.findByTestId("sketch-frame");
    expect(hoisted.blob).toHaveBeenCalledWith("/api/pocs/sketches/s-2/start-page/3/html");
  });

  it("ASketchTheDoorDoesNotList_SaysSo", async () => {
    render(<SketchPage origin="work-it-out" sessionId="s-9" sketchKey="start-page" version={1} />);
    expect(await screen.findByTestId("sketch-page-missing")).toHaveTextContent("not among the sketches you can open");
    expect(hoisted.fetch).toHaveBeenCalledWith("/api/sketches", expect.anything());
  });

  it("Download_SavesTheShownVersion", async () => {
    const clicked: string[] = [];
    const click = vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(function (this: HTMLAnchorElement) {
      clicked.push(this.download);
    });
    render(<SketchPage origin="poc" sessionId="s-2" sketchKey="start-page" version={2} />);
    fireEvent.click(await screen.findByTestId("sketch-page-download"));
    await waitFor(() => expect(clicked).toEqual(["start-page-mock-v2.html"]));
    click.mockRestore();
  });
});
