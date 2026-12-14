import { describe, expect, it } from "vitest";
import { clipboardFiles, type PastedData } from "../clipboardFiles";

// 2026-12-14-21afa: which pastes are uploads and which are text.
function pasted(files: File[], text = ""): PastedData {
  return { files, getData: (format) => (format === "text/plain" ? text : "") };
}
const png = (name = "image.png") => new File(["x"], name, { type: "image/png" });
const at = new Date(2026, 11, 14, 9, 5, 7);

describe("clipboardFiles", () => {
  it("clipboardFiles_AScreenshot_IsOneFileNamedForTheMoment", () => {
    const files = clipboardFiles(pasted([png()]), at);

    expect(files?.map((f) => [f.name, f.type])).toEqual([["pasted-20261214-090507.png", "image/png"]]);
  });

  it("clipboardFiles_AFileManagerCopy_KeepsTheFilesAndTheirNames", () => {
    const files = clipboardFiles(pasted([png("plan.png"), new File(["y"], "notes.pdf", { type: "application/pdf" })], "plan.png\nnotes.pdf"), at);

    expect(files?.map((f) => f.name)).toEqual(["plan.png", "notes.pdf"]);
  });

  it("clipboardFiles_AFinderCopyOfSeveralImages_NamesSeparatedByCarriageReturns", () => {
    const files = clipboardFiles(pasted([png("a.png"), png("b.png")], "a.png\rb.png"), at);

    expect(files?.map((f) => f.name)).toEqual(["a.png", "b.png"]);
  });

  it("clipboardFiles_SafariCopyImage_TheAddressBesideItIsNotText", () => {
    const files = clipboardFiles(pasted([png()], "https://example.com/pics/hero.png"), at);

    expect(files).toHaveLength(1);
  });

  it("clipboardFiles_AnOfficeSelection_IsText", () => {
    expect(clipboardFiles(pasted([png()], "Q3 revenue\t1200"), at)).toBeNull();
  });

  it("clipboardFiles_TextOnlyOrNothing_IsText", () => {
    expect(clipboardFiles(pasted([], "hello"), at)).toBeNull();
    expect(clipboardFiles(null, at)).toBeNull();
  });

  it("clipboardFiles_ANonImageBesideText_IsTheFile", () => {
    const files = clipboardFiles(pasted([new File(["y"], "spec.pdf", { type: "application/pdf" })], "some text"), at);

    expect(files?.map((f) => f.name)).toEqual(["spec.pdf"]);
  });
});
