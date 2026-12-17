import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { SpecDialogMock } from "@/types/spec-dialog";

// 2026-12-14-666cb: Share in the sketch panel, on the Work it out door and the PoC door — creates a link to the shown
// version and copies it, lists that version's links, revokes one.

const hoisted = vi.hoisted(() => ({ fetch: vi.fn(), blob: vi.fn() }));
vi.mock("@/lib/apiResponse", async (original) => ({
  ...(await original<typeof import("@/lib/apiResponse")>()),
  apiFetch: (...a: unknown[]) => hoisted.fetch(...a),
}));
vi.mock("@/lib/referenceFilesApi", () => ({
  fetchBlob: (...a: unknown[]) => hoisted.blob(...a),
  mockPath: (s: string, key: string, version: number, part: string) => `/m/${s}/${key}/${version}/${part}`,
}));

import { SketchPanel } from "../SketchPanel";
import { workItOutDoor } from "../sketchDoor";
import { pocSketchDoor } from "@/components/pocs/chat/pocSketchDoor";

const mock = (version: number): SpecDialogMock =>
  ({ specId: "start", version, name: `start-mock-v${version}`, at: "2026-12-14T10:00:00Z", hasShot: true });
const link = (id: number, version: number) =>
  ({ id, path: `/api/sketches/shared/tok-${id}`, key: "start", version, createdAt: "2026-12-14T10:00:00Z", createdBy: "ann" });
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status, headers: { "Content-Type": "application/json" } });
const writeText = vi.fn(async () => {});

beforeEach(() => {
  hoisted.blob.mockReset().mockResolvedValue(new Blob(["<p>page</p>"]));
  writeText.mockClear();
  Object.defineProperty(navigator, "clipboard", { value: { writeText }, configurable: true });
});

describe.each([
  { name: "work it out", door: () => workItOutDoor("s-1"), base: "/api/spec-dialog/conversations/s-1", keyBase: "/api/spec-dialog/conversations/s-1/mocks/start" },
  { name: "poc", door: () => pocSketchDoor("s-1"), base: "/api/pocs/sketches/s-1", keyBase: "/api/pocs/sketches/s-1/start" },
])("SketchPanel Share ($name door)", ({ door, base, keyBase }) => {
  it("Share_CreatesCopiesListsAndRevokes_OnItsDoor", async () => {
    hoisted.fetch.mockReset().mockImplementation((path: string, init?: RequestInit) => {
      if (init?.method === "POST") return Promise.resolve(json(link(8, 2)));
      if (init?.method === "DELETE") return Promise.resolve(new Response(null, { status: 204 }));
      return Promise.resolve(json([link(7, 1)]));
    });
    render(<SketchPanel door={door()} mocks={[mock(1), mock(2)]} shown={{ specId: "start", version: 2 }} onShow={vi.fn()}
      ratified={null} filed={false} onClose={vi.fn()} />);

    fireEvent.click(screen.getByTestId("sketch-share-toggle"));
    await waitFor(() => expect(hoisted.fetch).toHaveBeenCalledWith(`${keyBase}/shares`));
    await waitFor(() => expect(screen.getByTestId("sketch-share-create")).toBeEnabled());
    expect(screen.queryByTestId("sketch-share-link-7")).not.toBeInTheDocument();

    fireEvent.click(screen.getByTestId("sketch-share-create"));
    await screen.findByTestId("sketch-share-link-8");
    expect(hoisted.fetch).toHaveBeenCalledWith(`${keyBase}/2/shares`, { method: "POST" });
    expect(writeText).toHaveBeenCalledWith(`${window.location.origin}/api/sketches/shared/tok-8`);
    expect(screen.getByTestId("sketch-share-note")).toHaveTextContent("Link copied.");

    fireEvent.click(screen.getByTestId("sketch-share-revoke-8"));
    await waitFor(() => expect(screen.queryByTestId("sketch-share-link-8")).not.toBeInTheDocument());
    expect(hoisted.fetch).toHaveBeenCalledWith(`${base}/shares/8`, { method: "DELETE" });
  });
});

describe("SketchShareLinks", () => {
  it("NoClipboard_TheLinkIsStillMadeAndListed_AndTheNoteSaysSo", async () => {
    writeText.mockRejectedValueOnce(new Error("no clipboard"));
    hoisted.fetch.mockReset().mockImplementation((_: string, init?: RequestInit) =>
      Promise.resolve(init?.method === "POST" ? json(link(9, 1)) : json([])));
    render(<SketchPanel door={workItOutDoor("s-1")} mocks={[mock(1)]} shown={{ specId: "start", version: 1 }} onShow={vi.fn()}
      ratified={null} filed={false} onClose={vi.fn()} />);
    fireEvent.click(screen.getByTestId("sketch-share-toggle"));
    await waitFor(() => expect(screen.getByTestId("sketch-share-create")).toBeEnabled());
    fireEvent.click(screen.getByTestId("sketch-share-create"));
    await screen.findByTestId("sketch-share-link-9");
    expect(screen.getByTestId("sketch-share-note")).toHaveTextContent("could not be copied here");
  });

  it("AFailedListRead_StillOffersCreate", async () => {
    hoisted.fetch.mockReset().mockResolvedValue(new Response("boom", { status: 500 }));
    render(<SketchPanel door={workItOutDoor("s-1")} mocks={[mock(1)]} shown={{ specId: "start", version: 1 }} onShow={vi.fn()}
      ratified={null} filed={false} onClose={vi.fn()} />);
    fireEvent.click(screen.getByTestId("sketch-share-toggle"));
    await waitFor(() => expect(screen.getByTestId("sketch-share-create")).toBeEnabled());
    expect(screen.getByTestId("sketch-share-note")).toHaveAttribute("role", "alert");
  });
});
