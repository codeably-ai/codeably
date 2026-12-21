"use client";

import { useState } from "react";
import { fetchConnectionSchema, type ConnectionSourceTable, type StudioMcpServer } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { NumberField, SelectField } from "./formFields";
import { sliceTable, toggleColumn, toggleMasked, toggleTable } from "./sliceEdit";

const PROVIDERS = ["sqlserver", "postgres"] as const;

/** 2026-12-20-7534c: a database connection's provider, agent row limit and slice. The source's tables load from the SAVED
 *  connection (its connection string stays on the server); the admin ticks tables, columns and masked columns. A slice
 *  table the source no longer lists stays shown, so nothing is dropped unseen. */
export function DatabaseSliceFields({ draft, onChange }: { draft: StudioMcpServer; onChange: (next: StudioMcpServer) => void }) {
  const t = useT();
  const [source, setSource] = useState<ConnectionSourceTable[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const slice = draft.slice ?? [];
  const load = () => {
    setError(null);
    fetchConnectionSchema(draft.id).then(setSource, (e: unknown) => setError(e instanceof Error ? e.message : String(e)));
  };
  const tables: ConnectionSourceTable[] = [
    ...(source ?? []),
    ...slice.filter((s) => !(source ?? []).some((x) => x.name.toLowerCase() === s.name.toLowerCase()))
      .map((s) => ({ name: s.name, columns: s.columns.map((name) => ({ name })) })),
  ];
  return (
    <>
      <SelectField label={t("config.connection.provider")} value={draft.provider ?? ""} required testId="form-field-provider"
        options={PROVIDERS.map((v) => ({ value: v, label: v }))}
        onChange={(v) => onChange({ ...draft, provider: v === "postgres" ? "postgres" : "sqlserver" })} />
      <NumberField label={t("config.connection.agentRowLimit")} value={draft.agentRowLimit ?? undefined}
        help={t("config.connection.agentRowLimit.help")} testId="form-field-agentRowLimit"
        onChange={(v) => onChange({ ...draft, agentRowLimit: v ?? null })} />
      <div className="field" data-testid="form-field-slice">
        <label>{t("config.connection.slice")}<span className="help">{t("config.connection.slice.help")}</span></label>
        <button type="button" className="btn" disabled={!draft.id} onClick={load} data-testid="slice-load">
          {t("config.connection.slice.load")}
        </button>
        {error && <span className="error" role="alert">{error}</span>}
        {tables.map((table) => {
          const chosen = sliceTable(slice, table.name);
          return (
            <fieldset key={table.name} data-testid={`slice-table-${table.name}`}>
              <legend>
                <input type="checkbox" checked={!!chosen} aria-label={table.name}
                  onChange={() => onChange({ ...draft, slice: toggleTable(slice, table.name, table.columns.map((c) => c.name)) })} />
                {table.name}
              </legend>
              {table.columns.map((column) => {
                const inSlice = !!chosen?.columns.some((c) => c.toLowerCase() === column.name.toLowerCase());
                const masked = !!chosen?.masked?.some((m) => m.toLowerCase() === column.name.toLowerCase());
                return (
                  <div key={column.name} className="row">
                    <label>
                      <input type="checkbox" checked={inSlice}
                        onChange={() => onChange({ ...draft, slice: toggleColumn(slice, table.name, column.name) })} />
                      {column.name}
                    </label>
                    <label>
                      <input type="checkbox" checked={masked} disabled={!inSlice} data-testid={`slice-mask-${table.name}-${column.name}`}
                        onChange={() => onChange({ ...draft, slice: toggleMasked(slice, table.name, column.name) })} />
                      {t("config.connection.slice.masked")}
                    </label>
                  </div>
                );
              })}
            </fieldset>
          );
        })}
      </div>
    </>
  );
}
