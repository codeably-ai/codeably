import { describe, it, expect, vi } from "vitest";
import { render, screen, fireEvent } from "@testing-library/react";
import { ProjectPreviewSection } from "../ProjectPreviewSection";
import { POC_PREVIEW_DEFAULTS, PocPreviewFields } from "../PocPreviewFields";
import type { StudioProject } from "@/lib/configApi";

// 2026-12-20-7534j: the project's preview block and the per-project bound of awake ticket previews, editable in the studio.

const project: StudioProject = { id: "web", agent: "a", tracker: "t", repos: ["gh/web", "gh/api"], pipeline: "", pipelines: [], resolution: null };

describe("ProjectPreviewSection", () => {
  it("ProjectPreviewSection_TargetRepoFolder_WriteTheBlock", () => {
    const onChange = vi.fn();
    const { rerender } = render(<ProjectPreviewSection project={project} onChange={onChange} />);

    fireEvent.change(screen.getByTestId("form-field-preview-target"), { target: { value: " main " } });
    expect(onChange.mock.calls.at(-1)![0].preview).toEqual({ target: "main" });

    rerender(<ProjectPreviewSection project={{ ...project, preview: { target: "main" } }} onChange={onChange} />);
    fireEvent.change(screen.getByTestId("form-field-preview-repo"), { target: { value: "gh/api" } });
    expect(onChange.mock.calls.at(-1)![0].preview).toEqual({ target: "main", repo: "gh/api" });
    fireEvent.change(screen.getByTestId("form-field-preview-folder"), { target: { value: "apps/web" } });
    expect(onChange.mock.calls.at(-1)![0].preview).toEqual({ target: "main", folder: "apps/web" });
  });

  it("PocPreviewFields_MaxAwakePerProject_DefaultsToTwo_AndEmptyIsNoBound", () => {
    const onChange = vi.fn();
    render(<PocPreviewFields preview={POC_PREVIEW_DEFAULTS} onChange={onChange} />);

    expect((screen.getByTestId("setting-pocs-preview-maxAwakePerProject") as HTMLInputElement).value).toBe("2");
    fireEvent.change(screen.getByTestId("setting-pocs-preview-maxAwakePerProject"), { target: { value: "" } });
    expect(onChange.mock.calls.at(-1)![0].maxAwakePerProject).toBeNull();
  });
});
