import { fireEvent, render, screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { resetLanguage } from "@/lib/i18n/language";
import type { SketchTile } from "@/lib/sketchesApi";

// 2026-12-14-666cb: the Sketches page merges both doors, a refused door adds nothing, search and chips narrow, tags show.

const hoisted = vi.hoisted(() => ({ fetch: vi.fn(), blob: vi.fn() }));
vi.mock("@/lib/apiResponse", async (original) => ({
  ...(await original<typeof import("@/lib/apiResponse")>()),
  apiFetch: (...a: unknown[]) => hoisted.fetch(...a),
}));
vi.mock("@/lib/referenceFilesApi", async (original) => ({
  ...(await original<typeof import("@/lib/referenceFilesApi")>()),
  fetchBlob: (...a: unknown[]) => hoisted.blob(...a),
}));

import { SketchesHome } from "../SketchesHome";

const tile = (over: Partial<SketchTile>): SketchTile => ({
  origin: "work-it-out", sessionId: "s-1", key: "checkout", version: 3, hasShot: false, at: "2026-12-14T10:00:00Z",
  subject: "Coupon code at checkout", author: "lena", openDialogId: "d-1", pocId: null, ratified: true, shared: true,
  builtAsPoc: false, ...over,
});
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status, headers: { "Content-Type": "application/json" } });

const own = tile({});
const poc = tile({ origin: "poc", sessionId: "s-2", key: "start-page", subject: "Visitor sign-in", at: "2026-12-14T09:00:00Z",
  pocId: 4, ratified: true, shared: false, builtAsPoc: true });
const plain = tile({ sessionId: "s-3", key: "invoices", subject: "PDF export", at: "2026-12-13T09:00:00Z", ratified: false, shared: false });

function answer(workItOut: Response, pocs: Response) {
  hoisted.fetch.mockReset().mockImplementation((path: string) => Promise.resolve(path === "/api/sketches" ? workItOut : pocs));
}

const shown = () => screen.queryAllByTestId(/^sketch-tile-/).map((el) => el.getAttribute("data-testid"));

describe("SketchesHome", () => {
  beforeEach(() => {
    resetLanguage("en");
    hoisted.blob.mockReset().mockResolvedValue(new Blob([]));
  });

  it("MergesBothDoors_NewestFirst_WithTagsAndLinks", async () => {
    answer(json([own, plain]), json([poc]));
    render(<SketchesHome />);
    await screen.findByTestId("sketches-grid");
    expect(shown()).toEqual(["sketch-tile-s-1-checkout", "sketch-tile-s-2-start-page", "sketch-tile-s-3-invoices"]);
    const first = screen.getByTestId("sketch-tile-s-1-checkout");
    expect(within(first).getByTestId("sketch-tag-template")).toHaveTextContent("Template for a spec");
    expect(within(first).getByTestId("sketch-tag-shared")).toBeInTheDocument();
    expect(first).toHaveAttribute("href", "/sketches/view?origin=work-it-out&session=s-1&key=checkout&v=3");
    expect(first).toHaveTextContent("v3 · 3 versions");
    const built = screen.getByTestId("sketch-tile-s-2-start-page");
    expect(within(built).getByTestId("sketch-tag-built")).toHaveTextContent("Built as PoC");
    expect(built).toHaveAttribute("href", "/sketches/view?origin=poc&session=s-2&key=start-page&v=3");
  });

  // 2026-12-17-c4a2: By conversation groups the tiles under the conversation they came from.
  it("ByConversation_GroupsTheTiles_NewestConversationFirst", async () => {
    const second = tile({ key: "cart", at: "2026-12-12T09:00:00Z" });
    answer(json([own, plain, second]), json([poc]));
    render(<SketchesHome />);
    await screen.findByTestId("sketches-grid");
    fireEvent.click(screen.getByTestId("sketches-by-conversation"));
    expect(screen.getByTestId("sketches-by-conversation")).toHaveAttribute("aria-pressed", "true");
    const groups = screen.getAllByTestId(/^sketches-group-/).map((el) => el.getAttribute("data-testid"));
    expect(groups).toEqual(["sketches-group-work-it-out/s-1", "sketches-group-poc/s-2", "sketches-group-work-it-out/s-3"]);
    const first = screen.getByTestId("sketches-group-work-it-out/s-1");
    expect(first).toHaveTextContent("Work it out · Coupon code at checkout");
    expect(within(first).getAllByTestId(/^sketch-tile-/)).toHaveLength(2);
  });

  it("ARefusedDoor_AddsNothing", async () => {
    answer(json({ missingPermissions: ["dialog.write"] }, 403), json([poc]));
    render(<SketchesHome />);
    await screen.findByTestId("sketches-grid");
    expect(shown()).toEqual(["sketch-tile-s-2-start-page"]);
  });

  it("SearchAndChips_Narrow", async () => {
    answer(json([own, plain]), json([poc]));
    render(<SketchesHome />);
    await screen.findByTestId("sketches-grid");

    fireEvent.change(screen.getByTestId("sketches-search"), { target: { value: "pdf" } });
    expect(shown()).toEqual(["sketch-tile-s-3-invoices"]);
    fireEvent.change(screen.getByTestId("sketches-search"), { target: { value: "" } });

    fireEvent.click(screen.getByTestId("sketches-chip-poc"));
    expect(shown()).toEqual(["sketch-tile-s-2-start-page"]);
    fireEvent.click(screen.getByTestId("sketches-chip-work-it-out"));
    expect(shown()).toEqual(["sketch-tile-s-1-checkout", "sketch-tile-s-3-invoices"]);
    fireEvent.click(screen.getByTestId("sketches-chip-template"));
    expect(shown()).toEqual(["sketch-tile-s-1-checkout", "sketch-tile-s-2-start-page"]);

    fireEvent.change(screen.getByTestId("sketches-search"), { target: { value: "nothing like it" } });
    expect(screen.getByTestId("sketches-empty")).toBeInTheDocument();
  });

  // 2026-12-16-4915: chips count, no sketch at all points at both doors, a filter that leaves none can be cleared.
  it("Chips_CountWhatTheyWouldShow_UnderTheSearch", async () => {
    answer(json([own, plain]), json([poc]));
    render(<SketchesHome />);
    await screen.findByTestId("sketches-grid");
    expect(screen.getByTestId("sketches-count-all")).toHaveTextContent("3");
    expect(screen.getByTestId("sketches-count-work-it-out")).toHaveTextContent("2");
    expect(screen.getByTestId("sketches-count-poc")).toHaveTextContent("1");
    expect(screen.getByTestId("sketches-count-template")).toHaveTextContent("2");
    fireEvent.change(screen.getByTestId("sketches-search"), { target: { value: "pdf" } });
    expect(screen.getByTestId("sketches-count-all")).toHaveTextContent("1");
    expect(screen.getByTestId("sketches-count-poc")).toHaveTextContent("0");
  });

  it("NoSketchAtAll_LinksBothDoors", async () => {
    answer(json([]), json([]));
    render(<SketchesHome />);
    expect(await screen.findByTestId("sketches-empty")).toHaveTextContent("No sketches yet");
    expect(screen.getByTestId("sketches-empty-work-it-out")).toHaveAttribute("href", "/spec-dialog");
    expect(screen.getByTestId("sketches-empty-poc")).toHaveAttribute("href", "/pocs/chat");
  });

  it("AFilterThatLeavesNone_CanBeCleared", async () => {
    answer(json([own]), json([]));
    render(<SketchesHome />);
    await screen.findByTestId("sketches-grid");
    fireEvent.click(screen.getByTestId("sketches-chip-poc"));
    expect(screen.getByTestId("sketches-empty")).toHaveTextContent("No sketch matches this filter.");
    fireEvent.click(screen.getByTestId("sketches-clear"));
    expect(shown()).toEqual(["sketch-tile-s-1-checkout"]);
  });
});
