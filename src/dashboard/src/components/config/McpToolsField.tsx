"use client";

import { useState } from "react";
import { fetchConnectionTools, type ConnectionServerTool, type StudioMcpServer } from "@/lib/configApi";
import { useT } from "@/hooks/useT";

/** 2026-12-20-7534g: the tools a run may call on an MCP connection. Load tools asks the SAVED connection's server; a tool it
 *  hints only reads is ticked for the admin to confirm, the rest stay unticked. Only ticked names are offered to a run; a
 *  listed name the server no longer offers stays shown, so nothing is dropped unseen. */
export function McpToolsField({ draft, onChange }: { draft: StudioMcpServer; onChange: (next: StudioMcpServer) => void }) {
  const t = useT();
  const [offered, setOffered] = useState<ConnectionServerTool[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const chosen = draft.tools ?? [];
  const load = () => {
    setError(null);
    fetchConnectionTools(draft.id).then((tools) => {
      setOffered(tools);
      if (chosen.length === 0) onChange({ ...draft, tools: tools.filter((x) => x.readOnlyHint).map((x) => x.name) });
    }, (e: unknown) => setError(e instanceof Error ? e.message : String(e)));
  };
  const names = [...(offered ?? []).map((x) => x.name), ...chosen.filter((c) => !(offered ?? []).some((x) => x.name === c))];
  const toggle = (name: string) =>
    onChange({ ...draft, tools: chosen.includes(name) ? chosen.filter((c) => c !== name) : [...chosen, name] });
  return (
    <div className="field" data-testid="form-field-tools">
      <label>{t("config.connection.tools")}<span className="help">{t("config.connection.tools.help")}</span></label>
      <button type="button" className="btn" disabled={!draft.id} onClick={load} data-testid="tools-load">
        {t("config.connection.tools.load")}
      </button>
      {error && <span className="error" role="alert">{error}</span>}
      {names.map((name) => {
        const tool = offered?.find((x) => x.name === name);
        return (
          <div key={name} className="row" data-testid={`tool-${name}`}>
            <label>
              <input type="checkbox" checked={chosen.includes(name)} onChange={() => toggle(name)} aria-label={name} />
              {name}
              {tool?.readOnlyHint && <span className="help"> {t("config.connection.tools.readOnly")}</span>}
            </label>
            {tool?.description && <span className="help">{tool.description}</span>}
          </div>
        );
      })}
    </div>
  );
}
