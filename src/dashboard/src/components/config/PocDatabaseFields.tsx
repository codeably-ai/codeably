"use client";

import type { PocDatabaseSetting, StudioEntity } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { DraftCheckPanel } from "./DraftCheckPanel";
import { DrawerSection, SelectField } from "./formFields";

// 2026-12-07-77d3b: the one shared database a target's PoCs keep their data in. A PoC that asks for data gets its own
// schema and login there, created by the codeably server with the admin connection string the secret holds — so Test
// connection runs from the server too. Untouched, the block is sent as null and no PoC on the target can ask for data.

export const POC_DATABASE_PROVIDERS = ["sqlserver", "postgres"] as const;

export function newPocDatabase(): PocDatabaseSetting {
  return { provider: "", adminSecret: "" };
}

export function PocDatabaseFields({ database, target, secrets, testId, onChange }: {
  database: PocDatabaseSetting | null | undefined; target: string; secrets: StudioEntity[]; testId: string;
  onChange: (database: PocDatabaseSetting | null) => void;
}) {
  const t = useT();
  const value = { ...newPocDatabase(), ...database };
  const set = (patch: Partial<PocDatabaseSetting>) => {
    const next = { ...value, ...patch };
    onChange(!next.provider && !next.adminSecret ? null : next);
  };
  return (
    <DrawerSection title={t("config.pocs.database.title")} testId={`${testId}-database`}>
      <span className="help">{t("config.pocs.database.help")}</span>
      <SelectField label={t("config.pocs.database.provider")} info={t("config.pocs.database.provider.info")} value={value.provider}
        options={[...POC_DATABASE_PROVIDERS]} placeholder={t("config.pocs.database.provider.none")} testId={`${testId}-database-provider`}
        onChange={(v) => set({ provider: v as PocDatabaseSetting["provider"] })} />
      <SelectField label={t("config.pocs.database.adminSecret")} info={t("config.pocs.database.adminSecret.info")} value={value.adminSecret}
        options={secrets.map((s) => s.id)} placeholder={t("config.pocs.pick")} testId={`${testId}-database-admin-secret`}
        help={t("config.pocs.database.adminSecret.help")} onChange={(v) => set({ adminSecret: v })} />
      <DraftCheckPanel kind="poc-database" target={target} draft={value} label={t("config.pocs.database.test")}
        help={t("config.pocs.database.test.help")} testId={`${testId}-database-check`} />
    </DrawerSection>
  );
}
