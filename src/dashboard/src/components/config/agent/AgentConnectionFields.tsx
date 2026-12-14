"use client";

import type { ConfigCapabilities } from "@/lib/configApi";
import type { ConfigCatalog } from "../useConfigCatalog";
import { RefSelect, SelectField, TextField } from "../formFields";
import { useT } from "@/hooks/useT";

// 2026-12-14-666ck: the connection fields a model call honours per model — provider, key secret, endpoint. The
// Provider tab renders them for the agent, the model editor for a catalog entry, so the two cannot drift apart. The
// caller maps an empty value to its own shape (the agent's endpoint to undefined, an entry's fields to null).

export type ConnectionField = "provider" | "keySecret" | "endpoint";

export interface ConnectionValue {
  provider: string;
  keySecret: string;
  endpoint: string;
}

/** What a field shows when empty because something else answers for it — set for a catalog entry. */
export interface InheritedConnection {
  provider: string;
  keySecret: string;
  endpointHelp: string;
}

export function AgentConnectionFields({
  value,
  onChange,
  catalog,
  capabilities,
  testIds,
  inherited,
}: {
  value: ConnectionValue;
  onChange: (field: ConnectionField, next: string) => void;
  catalog: ConfigCatalog;
  capabilities: ConfigCapabilities | null;
  testIds: Record<ConnectionField, string>;
  /** Unset for the agent itself: its provider is required and nothing is inherited. */
  inherited?: InheritedConnection;
}) {
  const t = useT();
  return (
    <>
      <SelectField
        label={t("config.agent.provider")}
        value={value.provider}
        options={capabilities?.agentProviders ?? []}
        required={!inherited}
        placeholder={inherited?.provider}
        help={capabilities ? undefined : t("config.capabilitiesUnavailable")}
        testId={testIds.provider}
        onChange={(v) => onChange("provider", v)}
      />
      <RefSelect
        label={t("config.agent.keySecret")}
        value={value.keySecret}
        options={catalog.secrets}
        placeholder={inherited?.keySecret}
        testId={testIds.keySecret}
        onChange={(v) => onChange("keySecret", v)}
      />
      <TextField
        label={t("config.agent.endpoint")}
        help={inherited?.endpointHelp}
        value={value.endpoint}
        mono
        placeholder="https://…"
        testId={testIds.endpoint}
        onChange={(v) => onChange("endpoint", v)}
      />
    </>
  );
}
