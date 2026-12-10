"use client";

import type { PocDatabaseSetting, StudioEntity } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { SelectField } from "./formFields";
import { PocArea } from "./PocAreaLayout";
import { PocCheckButton, PocCheckResult } from "./PocCheckResult";
import type { PocCheckAnswer } from "./usePocTargetChecks";

// 2026-12-07-77d3b: the one shared database a target's PoCs keep their data in. A PoC that asks for data gets its own
// schema and login there, created by the codeably server with the admin connection string the secret holds — so Test
// connection runs from the server too. Untouched, the block is sent as null and no PoC on the target can ask for data.
// 2026-12-10-110b: one area of the target; Test connection runs through the target's checks (usePocTargetChecks).

export const POC_DATABASE_PROVIDERS = ["sqlserver", "postgres"] as const;

export function newPocDatabase(): PocDatabaseSetting {
  return { provider: "", adminSecret: "" };
}

export function PocDatabaseFields({ database, secrets, testId, check, onCheck, onChange }: {
  database: PocDatabaseSetting | null | undefined; secrets: StudioEntity[]; testId: string;
  check: PocCheckAnswer | null; onCheck: () => void;
  onChange: (database: PocDatabaseSetting | null) => void;
}) {
  const t = useT();
  const id = `${testId}-database`;
  const value = { ...newPocDatabase(), ...database };
  const set = (patch: Partial<PocDatabaseSetting>) => {
    const next = { ...value, ...patch };
    onChange(!next.provider && !next.adminSecret ? null : next);
  };
  return (
    <PocArea title={t("config.pocs.database.title")} help={t("config.pocs.database.help")} testId={id}
      actions={<PocCheckButton label={t("config.pocs.database.test")} answer={check} testId={`${id}-check`} onRun={onCheck} />}>
      <SelectField label={t("config.pocs.database.provider")} info={t("config.pocs.database.provider.info")} value={value.provider}
        options={[...POC_DATABASE_PROVIDERS]} placeholder={t("config.pocs.database.provider.none")} testId={`${id}-provider`}
        onChange={(v) => set({ provider: v as PocDatabaseSetting["provider"] })} />
      <SelectField label={t("config.pocs.database.adminSecret")} info={t("config.pocs.database.adminSecret.info")} value={value.adminSecret}
        options={secrets.map((s) => s.id)} placeholder={t("config.pocs.pick")} testId={`${id}-admin-secret`}
        help={t("config.pocs.database.adminSecret.help")} onChange={(v) => set({ adminSecret: v })} />
      <span className="help">{t("config.pocs.database.test.help")}</span>
      <PocCheckResult answer={check} testId={`${id}-check`} />
    </PocArea>
  );
}
