import { describe, it, expect, vi } from "vitest";
import { renderHook, waitFor } from "@testing-library/react";
import { ApiRefusal, ApiResponseError } from "@/lib/apiResponse";
import { mcpServersApi } from "@/lib/configApi";
import { useConfigCatalog } from "../useConfigCatalog";

// 2026-12-20-7534b: the connections catalog can need more than config.read, so a kind the
// caller may not read is an empty list and the other kinds still load.

vi.mock("@/lib/configApi", () => {
  const client = <T,>(rows: T[]) => ({
    list: vi.fn().mockResolvedValue(rows),
    create: vi.fn(),
    update: vi.fn(),
    remove: vi.fn(),
  });
  return {
    agentsApi: client([{ id: "gpt" }]),
    trackersApi: client([{ id: "jira" }]),
    connectionsApi: client([]),
    reposApi: client([]),
    projectsApi: client([{ id: "shop" }]),
    mcpServersApi: client([]),
    designSourcesApi: client([]),
    secretsApi: client([]),
    fetchInheritedSandbox: vi.fn().mockResolvedValue(null),
  };
});

describe("useConfigCatalog", () => {
  it("useConfigCatalog_McpServers403_LoadsOtherKinds", async () => {
    vi.mocked(mcpServersApi.list).mockRejectedValueOnce(
      new ApiRefusal("/api/config/mcp-servers", 403, "permission", ["config.read"]));
    const { result } = renderHook(() => useConfigCatalog());
    await waitFor(() => expect(result.current.loading).toBe(false));
    expect(result.current.error).toBeNull();
    expect(result.current.catalog["mcp-servers"]).toEqual([]);
    expect(result.current.catalog.agents.map((a) => a.id)).toEqual(["gpt"]);
    expect(result.current.catalog.trackers.map((a) => a.id)).toEqual(["jira"]);
    expect(result.current.catalog.projects.map((a) => a.id)).toEqual(["shop"]);
  });

  it("useConfigCatalog_McpServersFault_StillFailsTheLoad", async () => {
    vi.mocked(mcpServersApi.list).mockRejectedValueOnce(
      new ApiResponseError("/api/config/mcp-servers", 500, "HTTP 500"));
    const { result } = renderHook(() => useConfigCatalog());
    await waitFor(() => expect(result.current.loading).toBe(false));
    expect(result.current.error).toBeInstanceOf(ApiResponseError);
  });
});
