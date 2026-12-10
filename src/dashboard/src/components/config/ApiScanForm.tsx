"use client";

import type { ApiScanSetting, SettingValue } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { NumberField, keep, patcher } from "./formFields";

/** 2026-12-10-0e50c: api_scan — the bounds on the requests an API scan sends to its target itself. The server refuses
 *  what its load rule refuses; this only edits. */
export function ApiScanForm({ value, onChange }: { value: ApiScanSetting; onChange: (v: SettingValue) => void }) {
  const set = patcher(value, onChange);
  const t = useT();
  return (
    <>
      <NumberField label={t("config.apiScan.maxRequests.label")} value={value.maxProbeRequests}
        onChange={(v) => set({ maxProbeRequests: keep(v, value.maxProbeRequests) })}
        testId="setting-api-scan-max-requests" help={t("config.apiScan.maxRequests.help")} />
      <NumberField label={t("config.apiScan.bodyChars.label")} value={value.probeBodyChars}
        onChange={(v) => set({ probeBodyChars: keep(v, value.probeBodyChars) })}
        testId="setting-api-scan-body-chars" help={t("config.apiScan.bodyChars.help")} />
      <NumberField label={t("config.apiScan.timeout.label")} value={value.probeTimeoutSeconds}
        onChange={(v) => set({ probeTimeoutSeconds: keep(v, value.probeTimeoutSeconds) })}
        testId="setting-api-scan-timeout" help={t("config.apiScan.timeout.help")} />
    </>
  );
}
