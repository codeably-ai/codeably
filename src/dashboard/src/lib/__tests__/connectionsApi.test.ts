import { afterEach, describe, expect, it, vi } from "vitest";
import { ApiResponseError } from "../apiResponse";
import { getPocConnections, pocConnectionsPath, putPocConnections } from "../connectionsApi";

// 2026-12-20-7534b: the PoC connection routes — hidden on 403/404, the list on 200, a refusal's { error } as its reason.

vi.mock("@/lib/auth/session", () => ({ currentAccessToken: async () => null }));

function answer(status: number, body: unknown = ""): Response {
  return {
    ok: status >= 200 && status < 300, status, text: async () => JSON.stringify(body), json: async () => body,
    headers: { get: () => "application/json" },
  } as unknown as Response;
}

const crm = {
  name: "crm", type: "mcp", mode: "technical", description: null, environment: null, owner: "Ann", assigned: true, assignable: true,
};

afterEach(() => vi.unstubAllGlobals());

describe("connectionsApi", () => {
  it("pocConnectionsPath_NamesThePoc", () => {
    expect(pocConnectionsPath(7)).toBe("/api/pocs/7/connections");
  });

  it("getPocConnections_200_IsTheList_403And404_AreHidden", async () => {
    vi.stubGlobal("fetch", vi.fn()
      .mockResolvedValueOnce(answer(200, { connections: [crm] }))
      .mockResolvedValueOnce(answer(403, { error: "no" }))
      .mockResolvedValueOnce(answer(404)));
    await expect(getPocConnections(7)).resolves.toEqual({ status: "ok", connections: [crm] });
    await expect(getPocConnections(7)).resolves.toEqual({ status: "hidden" });
    await expect(getPocConnections(7)).resolves.toEqual({ status: "hidden" });
  });

  it("putPocConnections_SendsTheNames_AndReadsTheList", async () => {
    const fetchMock = vi.fn().mockResolvedValue(answer(200, { connections: [crm] }));
    vi.stubGlobal("fetch", fetchMock);
    await expect(putPocConnections(7, ["crm"])).resolves.toEqual([crm]);
    const init = fetchMock.mock.calls[0][1] as RequestInit;
    expect(init.method).toBe("PUT");
    expect(JSON.parse(String(init.body))).toEqual({ connections: ["crm"] });
  });

  it("putPocConnections_Refused_CarriesTheServersError", async () => {
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(answer(403, { error: "Only the owner may assign crm." })));
    const thrown = await putPocConnections(7, ["crm"]).catch((err: unknown) => err);
    expect(thrown).toBeInstanceOf(ApiResponseError);
    expect((thrown as ApiResponseError).reason).toBe("Only the owner may assign crm.");
  });
});
