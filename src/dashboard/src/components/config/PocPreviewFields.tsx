"use client";

import type { PocPreviewSetting } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { PocArea } from "./PocAreaLayout";
import { NumberField, TextField, keep } from "./formFields";

// 2026-12-07-77d3e: pocs.preview — the live preview of a chat-built PoC: how long it stays awake without activity, how
// long a wake may take, how many may be awake at once (empty: no bound), the largest sync, and the dev container's limits.
// 2026-12-10-0bceb: and how long the type check before a push may take.
// 2026-12-20-7534j: and how many ticket branch previews of one project may be awake at once.

/** The server's defaults (PocPreviewConfig); always sent back like the other pocs blocks. */
export const POC_PREVIEW_DEFAULTS: PocPreviewSetting = {
  idleSeconds: 300, wakeDeadlineSeconds: 120, maxAwake: null, maxAwakePerProject: 2, syncMaxBytes: 26214400, memoryLimit: "1Gi", storageLimit: "2Gi",
  checkTimeoutSeconds: 120,
};

export function PocPreviewFields({ preview, onChange }: { preview: PocPreviewSetting; onChange: (preview: PocPreviewSetting) => void }) {
  const t = useT();
  const set = (patch: Partial<PocPreviewSetting>) => onChange({ ...preview, ...patch });
  return (
    <PocArea title={t("config.pocs.preview.title")} testId="setting-pocs-preview">
      <span className="help">{t("config.pocs.preview.help")}</span>
      <NumberField label={t("config.pocs.preview.idleSeconds")} value={preview.idleSeconds} testId="setting-pocs-preview-idleSeconds"
        help={t("config.pocs.preview.idleSeconds.help")} onChange={(v) => set({ idleSeconds: keep(v, preview.idleSeconds) })} />
      <NumberField label={t("config.pocs.preview.wakeDeadlineSeconds")} value={preview.wakeDeadlineSeconds}
        testId="setting-pocs-preview-wakeDeadlineSeconds" help={t("config.pocs.preview.wakeDeadlineSeconds.help")}
        onChange={(v) => set({ wakeDeadlineSeconds: keep(v, preview.wakeDeadlineSeconds) })} />
      <NumberField label={t("config.pocs.preview.maxAwake")} value={preview.maxAwake ?? undefined} testId="setting-pocs-preview-maxAwake"
        placeholder={t("config.pocs.preview.maxAwake.none")} help={t("config.pocs.preview.maxAwake.help")}
        onChange={(v) => set({ maxAwake: v ?? null })} />
      <NumberField label={t("config.pocs.preview.maxAwakePerProject")} value={preview.maxAwakePerProject ?? undefined}
        testId="setting-pocs-preview-maxAwakePerProject" placeholder={t("config.pocs.preview.maxAwake.none")}
        help={t("config.pocs.preview.maxAwakePerProject.help")} onChange={(v) => set({ maxAwakePerProject: v ?? null })} />
      <NumberField label={t("config.pocs.preview.syncMaxBytes")} value={preview.syncMaxBytes} testId="setting-pocs-preview-syncMaxBytes"
        help={t("config.pocs.preview.syncMaxBytes.help")} onChange={(v) => set({ syncMaxBytes: keep(v, preview.syncMaxBytes) })} />
      <NumberField label={t("config.pocs.preview.checkTimeoutSeconds")} value={preview.checkTimeoutSeconds}
        testId="setting-pocs-preview-checkTimeoutSeconds" help={t("config.pocs.preview.checkTimeoutSeconds.help")}
        onChange={(v) => set({ checkTimeoutSeconds: keep(v, preview.checkTimeoutSeconds) })} />
      <TextField label={t("config.pocs.preview.memoryLimit")} value={preview.memoryLimit} mono testId="setting-pocs-preview-memoryLimit"
        help={t("config.pocs.preview.memoryLimit.help")} onChange={(v) => set({ memoryLimit: v.trim() })} />
      <TextField label={t("config.pocs.preview.storageLimit")} value={preview.storageLimit} mono testId="setting-pocs-preview-storageLimit"
        help={t("config.pocs.preview.storageLimit.help")} onChange={(v) => set({ storageLimit: v.trim() })} />
    </PocArea>
  );
}
