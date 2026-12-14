import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { DialogComposer } from "../DialogComposer";

// 2026-12-14-21afa: a paste into the composer is a pick — the same routes, checks and card as the plus menu.
function paste(files: File[], text = "") {
  const field = screen.getByTestId("dialog-composer-text");
  return fireEvent.paste(field, { clipboardData: { files, getData: (format: string) => (format === "text/plain" ? text : "") } });
}
const file = (name: string, type: string, bytes = 1) => new File([new Uint8Array(bytes)], name, { type });

describe("DialogComposer, pasting", () => {
  it("DialogComposer_PastedImage_GoesToTheImageRoute", () => {
    const onAttach = vi.fn();
    const onAttachSite = vi.fn();
    render(<DialogComposer onSend={vi.fn()} onAttach={onAttach} onAttachSite={onAttachSite} />);

    const notPrevented = paste([file("image.png", "image/png")]);

    expect(notPrevented).toBe(false);
    expect(onAttach).toHaveBeenCalledTimes(1);
    expect(onAttach.mock.calls[0][0].name).toMatch(/^pasted-\d{8}-\d{6}\.png$/);
    expect(onAttachSite).not.toHaveBeenCalled();
  });

  it("DialogComposer_PastedPdf_GoesTheWayOnePickedFileGoes", async () => {
    const onAttachSite = vi.fn();
    render(<DialogComposer onSend={vi.fn()} onAttach={vi.fn()} onAttachSite={onAttachSite} />);

    paste([file("spec.pdf", "application/pdf")], "spec.pdf");

    await waitFor(() => expect(onAttachSite).toHaveBeenCalledTimes(1));
    expect(onAttachSite.mock.calls[0][0].map((f: File) => f.name)).toEqual(["spec.pdf"]);
  });

  it("DialogComposer_SeveralPastedFiles_ShowTheSelectionCard", async () => {
    const onAttachSite = vi.fn();
    render(<DialogComposer onSend={vi.fn()} onAttach={vi.fn()} onAttachSite={onAttachSite} />);

    paste([file("a.pdf", "application/pdf"), file("b.pdf", "application/pdf"), file("c.png", "image/png")], "a.pdf\nb.pdf\nc.png");

    expect(await screen.findByTestId("dialog-reference-selection-total")).toBeInTheDocument();
    expect(onAttachSite).not.toHaveBeenCalled();
  });

  it("DialogComposer_PastedText_LandsInTheField", () => {
    const onAttach = vi.fn();
    render(<DialogComposer onSend={vi.fn()} onAttach={onAttach} onAttachSite={vi.fn()} />);

    const notPrevented = paste([file("image.png", "image/png")], "a cell from a sheet");

    expect(notPrevented).toBe(true);
    expect(onAttach).not.toHaveBeenCalled();
  });

  it("DialogComposer_PastedImageOverRemaining_IsRefusedWithTheNote", () => {
    const onAttach = vi.fn();
    render(<DialogComposer onSend={vi.fn()} onAttach={onAttach} onAttachSite={vi.fn()} left={1024} />);

    paste([file("image.png", "image/png", 4096)]);

    expect(onAttach).not.toHaveBeenCalled();
    expect(screen.getByTestId("dialog-composer-upload-note").textContent).toContain("4 KB is more than the 1 KB");
  });

  // Ticket and series composers attach images only: a paste they cannot take stays the field's.
  it("DialogComposer_WithoutTheFilesEntry_APastedPdfIsLeftToTheField", () => {
    const onAttach = vi.fn();
    render(<DialogComposer onSend={vi.fn()} onAttach={onAttach} />);

    expect(paste([file("spec.pdf", "application/pdf")], "spec.pdf")).toBe(true);
    expect(paste([file("a.png", "image/png"), file("b.png", "image/png")])).toBe(true);
    expect(onAttach).not.toHaveBeenCalled();
  });

  it("DialogComposer_WithoutAttachments_APasteIsLeftAlone", () => {
    render(<DialogComposer onSend={vi.fn()} />);

    expect(paste([file("image.png", "image/png")])).toBe(true);
  });
});
