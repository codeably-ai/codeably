import { describe, it, expect, vi, beforeEach } from "vitest";
import { render, screen, fireEvent, waitFor } from "@testing-library/react";
import { McpToolsField } from "../McpToolsField";
import type { StudioMcpServer } from "@/lib/configApi";

// 2026-12-20-7534g: Load tools asks the saved connection's server and ticks the read-only-hinted tools for the admin to
// confirm; a name the entry lists stays shown and can be unticked.

const fetchConnectionTools = vi.fn();

vi.mock("@/lib/configApi", async (importOriginal) => ({
  ...(await importOriginal<typeof import("@/lib/configApi")>()),
  fetchConnectionTools: (...a: unknown[]) => fetchConnectionTools(...a),
}));

const GRAFANA: StudioMcpServer = { id: "grafana", transport: "auto", url: "https://grafana.example/mcp", authSecret: "G", type: "mcp" };

describe("McpToolsField", () => {
  beforeEach(() => fetchConnectionTools.mockReset());

  it("pre-ticks the tools the server hints only read", async () => {
    fetchConnectionTools.mockResolvedValue([
      { name: "query_loki", readOnlyHint: true }, { name: "create_dashboard", readOnlyHint: false },
    ]);
    const onChange = vi.fn();
    render(<McpToolsField draft={GRAFANA} onChange={onChange} />);

    fireEvent.click(screen.getByTestId("tools-load"));

    await waitFor(() => expect(onChange).toHaveBeenCalledWith({ ...GRAFANA, tools: ["query_loki"] }));
    expect(fetchConnectionTools).toHaveBeenCalledWith("grafana");
  });

  it("unticks a listed tool", () => {
    const onChange = vi.fn();
    render(<McpToolsField draft={{ ...GRAFANA, tools: ["query_loki"] }} onChange={onChange} />);

    fireEvent.click(screen.getByLabelText("query_loki"));

    expect(onChange).toHaveBeenCalledWith({ ...GRAFANA, tools: [] });
  });
});
