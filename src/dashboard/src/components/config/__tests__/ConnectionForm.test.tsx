import { describe, it, expect, vi } from "vitest";
import { render, screen, fireEvent } from "@testing-library/react";
import { ConnectionForm } from "../ConnectionForm";
import type { StudioMcpServer } from "@/lib/configApi";
import type { ConfigCatalog } from "../useConfigCatalog";

// 2026-12-21-428a: an MCP connection names the header its secret is sent in; empty means Authorization: Bearer.

const CATALOG: ConfigCatalog = {
  agents: [], trackers: [], connections: [], repos: [], projects: [], "mcp-servers": [], "design-sources": [], secrets: [],
};
const ARGOCD: StudioMcpServer = { id: "argocd", transport: "auto", url: "https://argocd.example/mcp", authSecret: "A", type: "mcp" };

function renderForm(draft: StudioMcpServer, onChange = vi.fn()) {
  render(<ConnectionForm draft={draft} onChange={onChange} catalog={CATALOG} idField={null} />);
  return onChange;
}

describe("ConnectionForm secret header", () => {
  it("saves the secret header on the draft", () => {
    const onChange = renderForm(ARGOCD);

    fireEvent.change(screen.getByTestId("form-field-authHeader"),
      { target: { value: "x-argocd-api-token" } });

    expect(onChange).toHaveBeenCalledWith({ ...ARGOCD, authHeader: "x-argocd-api-token" });
  });

  it("clears to Bearer when emptied", () => {
    const onChange = renderForm({ ...ARGOCD, authHeader: "x-argocd-api-token" });

    fireEvent.change(screen.getByTestId("form-field-authHeader"),
      { target: { value: "" } });

    expect(onChange).toHaveBeenCalledWith({ ...ARGOCD, authHeader: null });
  });

  it("is shown for an MCP connection only", () => {
    renderForm({ ...ARGOCD, type: "database" });

    expect(screen.queryByTestId("form-field-authHeader")).toBeNull();
  });
});
