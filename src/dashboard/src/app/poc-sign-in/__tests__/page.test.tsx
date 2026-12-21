import { beforeEach, describe, expect, it, vi } from "vitest";
import { render, screen, waitFor } from "@testing-library/react";
import PocSignInPage from "../page";

// 2026-12-20-7534a: the page a PoC's guard sends a viewer to. Signed in: one code request, then off to the PoC. Not signed
// in after the silent attempt: the interactive sign-in, returning here.

const boot = vi.hoisted(() => ({ session: null as null | { attempted: Promise<void>; signIn: (r: string) => Promise<void> } }));
const token = vi.hoisted(() => ({ value: null as string | null }));
const code = vi.hoisted(() => vi.fn());
const access = vi.hoisted(() => vi.fn());
const assign = vi.fn();

vi.mock("@/lib/auth/session", () => ({ startAuthSession: async () => boot.session }));
vi.mock("@/lib/auth/AccessTokenStore", () => ({ getAccessTokenStore: () => ({ current: async () => token.value }) }));
vi.mock("@/lib/pocSignIn/pocSignIn", async (original) => ({
  ...(await original<typeof import("@/lib/pocSignIn/pocSignIn")>()),
  requestPocSignInCode: (...args: unknown[]) => code(...args),
  requestPocAccess: (...args: unknown[]) => access(...args),
}));

beforeEach(() => {
  code.mockReset();
  access.mockReset();
  assign.mockReset();
  token.value = null;
  boot.session = { attempted: Promise.resolve(), signIn: vi.fn(async () => {}) };
  Object.defineProperty(window, "location", {
    configurable: true,
    value: { search: "?poc=7&state=abcdefghijklmnop&return=%2F", pathname: "/poc-sign-in", assign },
  });
});

describe("PocSignInPage", () => {
  it("PocSignIn_SignedIn_AsksForACodeAndGoesToThePoc", async () => {
    token.value = "t";
    code.mockResolvedValue("https://app.poc.example/__codeably/callback?code=c");

    render(<PocSignInPage />);

    await waitFor(() => expect(assign).toHaveBeenCalledWith("https://app.poc.example/__codeably/callback?code=c"));
    expect(code).toHaveBeenCalledWith({ poc: 7, state: "abcdefghijklmnop", return: "/" });
  });

  it("PocSignIn_NoSessionAfterTheSilentAttempt_SignsInInteractivelyBackToThisPage", async () => {
    render(<PocSignInPage />);

    await waitFor(() => expect(boot.session!.signIn).toHaveBeenCalledWith("/poc-sign-in?poc=7&state=abcdefghijklmnop&return=%2F"));
    expect(code).not.toHaveBeenCalled();
  });

  it("PocSignIn_Refused_ShowsTheSentence", async () => {
    token.value = "t";
    code.mockRejectedValue(new Error("Only the people named on this PoC may open it."));

    render(<PocSignInPage />);

    expect(await screen.findByText(/Only the people named on this PoC may open it/)).toBeInTheDocument();
    expect(assign).not.toHaveBeenCalled();
  });

  // 2026-12-20-7534e: refused by the PoC's admission, the viewer asks its makers for access; the answer reads the same.
  it("PocSignIn_RefusedByThePoc_RequestsAccess", async () => {
    token.value = "t";
    const { PocSignInRefusal } = await import("@/lib/pocSignIn/pocSignIn");
    code.mockRejectedValue(new PocSignInRefusal("'app' is open to the people its makers name, and you are not one of them.", true));
    access.mockResolvedValue(undefined);

    render(<PocSignInPage />);
    (await screen.findByTestId("poc-sign-in-request")).click();

    await waitFor(() => expect(access).toHaveBeenCalledWith(7));
    expect(await screen.findByTestId("poc-sign-in-requested")).toBeInTheDocument();
  });

  it("PocSignIn_OtherFailure_OffersNoRequest", async () => {
    token.value = "t";
    code.mockRejectedValue(new Error("HTTP 500"));

    render(<PocSignInPage />);

    expect(await screen.findByText(/HTTP 500/)).toBeInTheDocument();
    expect(screen.queryByTestId("poc-sign-in-request")).not.toBeInTheDocument();
  });
});
