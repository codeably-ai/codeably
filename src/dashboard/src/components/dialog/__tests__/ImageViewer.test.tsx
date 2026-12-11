import { describe, it, expect, vi, beforeEach } from "vitest";
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { ImageViewer } from "../ImageViewer";

// 2026-12-11-4f08: an attached image opens full size in one overlay — a modal dialog with the bytes read the signed-in
// way — and closes on Escape, a backdrop click or its close button.
const fetchBlob = vi.fn<(path: string) => Promise<Blob>>(async () => new Blob(["png"]));
vi.mock("@/lib/referenceFilesApi", () => ({ fetchBlob: (path: string) => fetchBlob(path) }));

beforeEach(() => {
  fetchBlob.mockClear();
  URL.createObjectURL = vi.fn(() => "blob:shot");
  URL.revokeObjectURL = vi.fn();
});

function open() {
  render(<ImageViewer testId="shot" path="/api/images/3" alt="Attached by you" />);
  fireEvent.click(screen.getByTestId("shot-open"));
  return screen.getByRole("dialog");
}

describe("ImageViewer", () => {
  it("ImageViewer_AClick_OpensTheImageFullSizeInAModalDialog", async () => {
    const dialog = open();

    expect(dialog).toHaveAttribute("aria-modal", "true");
    await waitFor(() => expect(screen.getByAltText("Attached by you, full size")).toHaveAttribute("src", "blob:shot"));
    expect(fetchBlob).toHaveBeenCalledWith("/api/images/3");
  });

  it("ImageViewer_Escape_ClosesTheOverlay", () => {
    fireEvent.keyDown(open(), { key: "Escape" });

    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("ImageViewer_ABackdropClick_ClosesTheOverlay_AndAClickOnTheImageDoesNot", async () => {
    const dialog = open();
    fireEvent.click(await screen.findByAltText("Attached by you, full size"));
    expect(screen.getByRole("dialog")).toBeInTheDocument();

    fireEvent.click(dialog);

    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("ImageViewer_TheCloseButton_ClosesTheOverlay", () => {
    open();
    fireEvent.click(screen.getByTestId("dialog-image-view-close"));

    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });
});
