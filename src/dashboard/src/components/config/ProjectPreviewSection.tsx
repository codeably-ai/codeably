"use client";

import type { ProjectPreview, StudioProject } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { SelectField, TextField } from "./formFields";

// 2026-12-20-7534j: the project's preview: block — the PoC target its ticket branches are previewed on, the repository
// they are read from and the folder holding TEMPLATE_VERSION. The block is written only once a control here is touched;
// an empty target clears it.

const NO_PREVIEW: ProjectPreview = { target: "" };

export function ProjectPreviewSection({ project, onChange }: { project: StudioProject; onChange: (next: StudioProject) => void }) {
  const t = useT();
  const preview = project.preview ?? NO_PREVIEW;
  const set = (patch: Partial<ProjectPreview>) => onChange({ ...project, preview: { ...preview, ...patch } });
  return (
    <fieldset className="field" data-testid="form-project-preview">
      <legend>{t("config.project.preview.title")}</legend>
      <TextField label={t("config.project.preview.target")} value={preview.target} testId="form-field-preview-target"
        help={t("config.project.preview.target.help")} onChange={(v) => set({ target: v.trim() })} />
      <SelectField label={t("config.project.preview.repo")} value={preview.repo ?? ""} options={project.repos}
        placeholder={t("config.project.preview.repo.first")} testId="form-field-preview-repo"
        onChange={(v) => set({ repo: v || null })} />
      <TextField label={t("config.project.preview.folder")} value={preview.folder ?? ""} mono testId="form-field-preview-folder"
        help={t("config.project.preview.folder.help")} onChange={(v) => set({ folder: v.trim() || null })} />
    </fieldset>
  );
}
