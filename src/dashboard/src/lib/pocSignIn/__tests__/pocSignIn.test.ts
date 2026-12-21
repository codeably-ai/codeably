import { beforeEach, describe, expect, it, vi } from "vitest";
import { pocSignInAskOf, requestPocSignInCode } from "../pocSignIn";

// 2026-12-20-7534a: the sign-in page reads the guard's question off its address and makes one call, the code request.

const fetchApi = vi.hoisted(() => vi.fn());
vi.mock("@/lib/apiResponse", async (original) => ({
  ...(await original<typeof import("@/lib/apiResponse")>()),
  apiFetch: (...args: unknown[]) => fetchApi(...args),
}));

beforeEach(() => fetchApi.mockReset());

describe("pocSignIn", () => {
  it("AskOf_TheGuardsQuery_ReadsPocStateAndReturn", () => {
    expect(pocSignInAskOf("?poc=7&state=abcdefghijklmnop&return=%2Forders%3Fx%3D1"))
      .toEqual({ poc: 7, state: "abcdefghijklmnop", return: "/orders?x=1" });
  });

  it("AskOf_NoStateOrNoPoc_IsNull", () => {
    expect(pocSignInAskOf("?poc=7")).toBeNull();
    expect(pocSignInAskOf("?state=abc")).toBeNull();
    expect(pocSignInAskOf("?poc=x&state=abc")).toBeNull();
  });

  it("RequestCode_Answered_ReturnsTheRedirect", async () => {
    fetchApi.mockResolvedValue(new Response(JSON.stringify({ redirect: "https://app.poc.example/__codeably/callback?code=c" }), { status: 200 }));

    const target = await requestPocSignInCode({ poc: 7, state: "s", return: "/" });

    expect(target).toBe("https://app.poc.example/__codeably/callback?code=c");
    const [path, init] = fetchApi.mock.calls[0] as [string, RequestInit];
    expect(path).toBe("/api/poc-sign-in/code");
    expect(JSON.parse(String(init.body))).toEqual({ poc: 7, state: "s", return: "/" });
  });

  it("RequestCode_Refused_ThrowsTheServersSentence", async () => {
    fetchApi.mockResolvedValue(new Response("Only the people named on this PoC may open it.", { status: 403 }));

    await expect(requestPocSignInCode({ poc: 7, state: "s", return: "/" })).rejects.toThrow("Only the people named");
  });
});
