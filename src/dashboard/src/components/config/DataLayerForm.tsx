"use client";

import type { DataLayerSetting, SettingValue } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { NumberField, keep, patcher } from "./formFields";

/** 2026-12-20-7534c: data_layer — the bounds on one read of a connection by an agent or a PoC app. The server refuses
 *  what its rule refuses; this only edits. */
export function DataLayerForm({ value, onChange }: { value: DataLayerSetting; onChange: (v: SettingValue) => void }) {
  const set = patcher(value, onChange);
  const t = useT();
  return (
    <>
      <NumberField label={t("config.dataLayer.agentRows.label")} value={value.agentRowLimit}
        onChange={(v) => set({ agentRowLimit: keep(v, value.agentRowLimit) })}
        testId="setting-data-layer-agent-rows" help={t("config.dataLayer.agentRows.help")} />
      <NumberField label={t("config.dataLayer.appRows.label")} value={value.appMaxRows}
        onChange={(v) => set({ appMaxRows: keep(v, value.appMaxRows) })}
        testId="setting-data-layer-app-rows" help={t("config.dataLayer.appRows.help")} />
      <NumberField label={t("config.dataLayer.timeout.label")} value={value.queryTimeoutSeconds}
        onChange={(v) => set({ queryTimeoutSeconds: keep(v, value.queryTimeoutSeconds) })}
        testId="setting-data-layer-timeout" help={t("config.dataLayer.timeout.help")} />
      <NumberField label={t("config.dataLayer.retention.label")} value={value.accessLogRetentionDays}
        onChange={(v) => set({ accessLogRetentionDays: keep(v, value.accessLogRetentionDays) })}
        testId="setting-data-layer-retention" help={t("config.dataLayer.retention.help")} />
    </>
  );
}
