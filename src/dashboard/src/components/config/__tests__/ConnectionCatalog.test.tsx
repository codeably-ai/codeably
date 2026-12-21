import { describe, it, expect, vi, beforeEach } from "vitest";
import { render, screen, fireEvent, waitFor } from "@testing-library/react";
import { ConfigStudio } from "../ConfigStudio";
import { ConfigCatalogProvider } from "../ConfigCatalogProvider";

// 2026-12-20-7534b: the mcp-servers kind is the connection catalog. A new connection is an MCP
// server in technical mode with no owner, so the server fills the creator; an edit keeps the
// stored owner, frame and approved agents unless the form changes them.

vi.mock("@/lib/configApi", () => {
  const connections = [{
    id: "crm", transport: "http", url: "https://crm.example", authSecret: "CRM_TOKEN", type: "mcp", mode: "delegated",
    owner: { principal: "ann-sub", name: "Ann" }, frame: { maxPeople: 5, note: "sales" }, approvedAgents: ["gpt"],
    description: "the CRM", environment: "test",
  }];
  const secrets = [{ id: "CRM_TOKEN" }, { id: "DB_URL" }];
  const client = <T,>(rows: T[]) => ({
    list: vi.fn().mockResolvedValue(rows),
    create: vi.fn().mockImplementation(async (body: T) => body),
    update: vi.fn().mockImplementation(async (_id: string, body: T) => body),
    remove: vi.fn().mockResolvedValue(undefined),
  });
  return {
    agentsApi: client([{ id: "gpt", provider: "openai", catalog: {}, models: {}, keySecret: null }]),
    trackersApi: client([]),
    connectionsApi: client([]),
    reposApi: client([]),
    projectsApi: client([]),
    mcpServersApi: client(connections),
    designSourcesApi: client([]),
    secretsApi: client(secrets),
    fetchChanges: vi.fn().mockResolvedValue([]),
    fetchInheritedSandbox: vi.fn().mockResolvedValue(null),
    revertChange: vi.fn(),
    fetchConfigExportYml: vi.fn().mockResolvedValue(""),
    validateProjectDraft: vi.fn().mockResolvedValue([]),
    validateTrackerDraft: vi.fn().mockResolvedValue([]),
    fetchCapabilities: vi.fn().mockResolvedValue({
      trackerTypes: [],
      connectionTypes: [],
      agentProviders: [],
      resolutionStrategies: [],
      permissions: [],
      builtInRoles: [],
      pipelines: [],
    }),
    fetchProjectContexts: vi.fn().mockResolvedValue({ contexts: [], unreadableReason: null }),
    fetchConnectionRepos: vi.fn().mockResolvedValue({ discoveredAt: null, repos: [] }),
  };
});

beforeEach(() => vi.clearAllMocks());

describe("ConfigStudio connections (2026-12-20-7534b)", () => {
  it("ConnectionDrawer_New_SendsMcpTechnicalAndNoOwner", async () => {
    const { mcpServersApi } = await import("@/lib/configApi");
    render(<ConfigCatalogProvider><ConfigStudio section="mcp-servers" /></ConfigCatalogProvider>);
    await screen.findByTestId("config-new-mcp-servers");
    fireEvent.click(screen.getByTestId("config-new-mcp-servers"));

    expect(screen.getByTestId("form-field-owner")).toHaveTextContent("you, once saved");
    fireEvent.change(screen.getByTestId("form-field-id"), { target: { value: "orders" } });
    fireEvent.change(screen.getByTestId("form-field-connectionType"), { target: { value: "database" } });
    fireEvent.change(screen.getByTestId("form-ref-authSecret"), { target: { value: "DB_URL" } });
    fireEvent.change(screen.getByTestId("form-field-environment"), { target: { value: "prod" } });
    fireEvent.click(screen.getByTestId("form-field-approvedAgents-option-openai"));

    const save = screen.getByTestId("config-drawer-save");
    await waitFor(() => expect(save).not.toBeDisabled());
    fireEvent.click(save);

    await waitFor(() => expect(mcpServersApi.create).toHaveBeenCalledTimes(1));
    expect(mcpServersApi.create).toHaveBeenCalledWith(expect.objectContaining({
      id: "orders", type: "database", mode: "technical", owner: null, authSecret: "DB_URL", environment: "prod",
      approvedAgents: ["openai"],
    }));
  });

  it("ConnectionDrawer_Edit_ShowsTheOwner_AndKeepsWhatItDidNotTouch", async () => {
    const { mcpServersApi } = await import("@/lib/configApi");
    render(<ConfigCatalogProvider><ConfigStudio section="mcp-servers" /></ConfigCatalogProvider>);
    fireEvent.click(await screen.findByTestId("config-card-mcp-servers-crm"));

    expect(await screen.findByTestId("form-field-owner")).toHaveTextContent("Ann");
    fireEvent.change(screen.getByTestId("form-field-frameNote"), { target: { value: "sales team" } });
    const save = screen.getByTestId("config-drawer-save");
    await waitFor(() => expect(save).not.toBeDisabled());
    fireEvent.click(save);

    await waitFor(() => expect(mcpServersApi.update).toHaveBeenCalledTimes(1));
    expect(mcpServersApi.update).toHaveBeenCalledWith("crm", expect.objectContaining({
      owner: { principal: "ann-sub", name: "Ann" }, mode: "delegated", approvedAgents: ["gpt"],
      frame: { maxPeople: 5, note: "sales team" },
    }));
  });
});
