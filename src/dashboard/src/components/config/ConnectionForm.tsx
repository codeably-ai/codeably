"use client";

import type { ReactNode } from "react";
import type { ConnectionFrame, StudioMcpServer } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { MultiPickField, NumberField, RefSelect, SelectField, TextField } from "./formFields";
import type { ConfigCatalog } from "./useConfigCatalog";
import { DatabaseSliceFields } from "./DatabaseSliceFields";
import { MailConnectionFields } from "./MailConnectionFields";
import { McpToolsField } from "./McpToolsField";

/** 2026-12-20-7534g: how an MCP connection is reached; "http" and empty read as auto. */
const MCP_TRANSPORTS = ["auto", "sse", "streamable_http"] as const;

// 2026-12-20-7534b: the drawer of one connection (the mcp-servers kind) — an MCP server or a
// database. The owner is shown, never edited: the server fills the creator on create and keeps
// the stored owner when the form sends it back. Frame and approved agents are sent as loaded
// unless the form changes them, so an untouched save keeps what is stored.

// 2026-12-20-7534d: or a mailbox, read with the person's own access — a mail connection is delegated.
const TYPES = ["mcp", "database", "mail"] as const;
const MODES = ["technical", "delegated"] as const;

/** The names an approved-agents list may hold: every catalog agent id and every provider. */
export function approvableAgents(catalog: ConfigCatalog, chosen: readonly string[]): string[] {
  const names = new Set<string>();
  for (const a of catalog.agents) {
    names.add(a.id);
    if (a.provider) names.add(a.provider);
  }
  for (const c of chosen) names.add(c);
  return [...names].sort((a, b) => a.localeCompare(b));
}

export function ConnectionForm({
  draft,
  onChange,
  catalog,
  idField,
}: {
  draft: StudioMcpServer;
  onChange: (next: StudioMcpServer) => void;
  catalog: ConfigCatalog;
  idField: ReactNode;
}) {
  const t = useT();
  const frame: ConnectionFrame = draft.frame ?? { maxPeople: null, note: null };
  const agents = draft.approvedAgents ?? [];
  return (
    <div className="flex flex-col gap-4">
      {idField}
      <SelectField
        label={t("config.connection.type")}
        value={draft.type ?? "mcp"}
        options={TYPES.map((v) => ({ value: v, label: t(`config.connection.type.${v}`) }))}
        required
        testId="form-field-connectionType"
        onChange={(v) => {
          const type = TYPES.find((x) => x === v) ?? "mcp";
          onChange({ ...draft, type, mode: type === "mail" ? "delegated" : draft.mode });
        }}
      />
      <SelectField
        label={t("config.connection.mode")}
        value={draft.mode ?? "technical"}
        options={MODES.map((v) => ({ value: v, label: t(`config.connection.mode.${v}`) }))}
        required
        help={t("config.connection.mode.help")}
        testId="form-field-connectionMode"
        onChange={(v) => onChange({ ...draft, mode: v === "delegated" ? "delegated" : "technical" })}
      />
      <div className="field" data-testid="form-field-owner">
        <label>{t("config.connection.owner")}</label>
        <span className="help">
          {draft.owner?.name || draft.owner?.principal || t("config.connection.owner.you")}
        </span>
      </div>
      <SelectField
        label={t("config.form.transport")}
        value={!draft.transport || draft.transport === "http" ? "auto" : draft.transport}
        testId="form-field-transport"
        options={MCP_TRANSPORTS.map((v) => ({ value: v, label: v }))}
        onChange={(v) => onChange({ ...draft, transport: v })}
      />
      <TextField
        label={t("config.form.url")}
        value={draft.url}
        testId="form-field-url"
        onChange={(v) => onChange({ ...draft, url: v })}
      />
      <RefSelect
        label={t("config.form.authSecret")}
        value={draft.authSecret}
        options={catalog.secrets}
        testId="form-ref-authSecret"
        onChange={(v) => onChange({ ...draft, authSecret: v })}
      />
      {(draft.type ?? "mcp") === "mcp" && (
        <TextField
          label={t("config.connection.authHeader")}
          value={draft.authHeader ?? ""}
          help={t("config.connection.authHeader.help")}
          testId="form-field-authHeader"
          onChange={(v) => onChange({ ...draft, authHeader: v || null })}
        />
      )}
      <div className="field">
        <label>
          {t("config.connection.description")}
          <span className="help">{t("config.connection.description.help")}</span>
        </label>
        <textarea
          rows={3}
          data-testid="form-field-description"
          value={draft.description ?? ""}
          onChange={(e) => onChange({ ...draft, description: e.target.value || null })}
        />
      </div>
      <TextField
        label={t("config.connection.environment")}
        value={draft.environment ?? ""}
        help={t("config.connection.environment.help")}
        testId="form-field-environment"
        onChange={(v) => onChange({ ...draft, environment: v || null })}
      />
      {draft.type === "database" && <DatabaseSliceFields draft={draft} onChange={onChange} />}
      {draft.type === "mail" && <MailConnectionFields draft={draft} onChange={onChange} />}
      {(draft.type ?? "mcp") === "mcp" && <McpToolsField draft={draft} onChange={onChange} />}
      <MultiPickField
        label={t("config.connection.approvedAgents")}
        values={agents}
        options={approvableAgents(catalog, agents)}
        help={t("config.connection.approvedAgents.help")}
        empty={t("config.noCatalogEntries")}
        testId="form-field-approvedAgents"
        onChange={(v) => onChange({ ...draft, approvedAgents: v })}
      />
      <NumberField
        label={t("config.connection.frame.maxPeople")}
        value={frame.maxPeople ?? undefined}
        help={t("config.connection.frame.help")}
        testId="form-field-frameMaxPeople"
        onChange={(v) => onChange({ ...draft, frame: { ...frame, maxPeople: v ?? null } })}
      />
      <TextField
        label={t("config.connection.frame.note")}
        value={frame.note ?? ""}
        testId="form-field-frameNote"
        onChange={(v) => onChange({ ...draft, frame: { ...frame, note: v || null } })}
      />
    </div>
  );
}
