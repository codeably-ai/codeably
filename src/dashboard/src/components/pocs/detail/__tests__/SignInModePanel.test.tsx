import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { SignInModePanel } from "../SignInModePanel";

// 2026-12-20-7534a: a maker sets who may open the PoC; public is for pocs.admin, both ways.

const put = vi.hoisted(() => vi.fn());
vi.mock("@/lib/pocsApi", () => ({ putPocSignInMode: (...args: unknown[]) => put(...args) }));

beforeEach(() => put.mockReset());

describe("SignInModePanel", () => {
  it("SignInMode_AMaker_SetsTenant", async () => {
    const changed = vi.fn();
    put.mockResolvedValue({ pocId: 4, mode: "tenant", runId: null, note: null });
    render(<SignInModePanel pocId={4} mode="named" mayChange maySetPublic={false} onChanged={changed} />);

    fireEvent.click(screen.getByTestId("poc-sign-in-mode-tenant"));

    await waitFor(() => expect(put).toHaveBeenCalledWith(4, "tenant"));
    await waitFor(() => expect(changed).toHaveBeenCalled());
  });

  it("SignInMode_NotAnAdmin_CannotChoosePublic", () => {
    render(<SignInModePanel pocId={4} mode="named" mayChange maySetPublic={false} onChanged={vi.fn()} />);
    expect(screen.getByTestId("poc-sign-in-mode-public")).toBeDisabled();
    expect(screen.getByTestId("poc-sign-in-mode-tenant")).toBeEnabled();
  });

  it("SignInMode_PublicAndNotAnAdmin_CannotTakeItBack", () => {
    render(<SignInModePanel pocId={4} mode="public" mayChange maySetPublic={false} onChanged={vi.fn()} />);
    expect(screen.getByTestId("poc-sign-in-mode-named")).toBeDisabled();
  });

  // 2026-12-21-0b32: the guard's state shows for a PoC that signs people in, not for a public one.
  it("SignInMode_GuardMissing_IsShown", () => {
    render(<SignInModePanel pocId={4} mode="named" mayChange maySetPublic={false} guardState="missing" onChanged={vi.fn()} />);
    expect(screen.getByTestId("poc-guard-state")).toHaveAttribute("data-state", "missing");
    expect(screen.getByTestId("poc-guard-state")).toHaveTextContent(/guard missing/i);
  });

  it("SignInMode_NoneOnANamedPoc_SaysGuardNotDeployed_AndAPublicPocShowsNoGuard", () => {
    const { unmount } = render(<SignInModePanel pocId={4} mode="tenant" mayChange maySetPublic={false} guardState="none" onChanged={vi.fn()} />);
    expect(screen.getByTestId("poc-guard-state")).toHaveTextContent(/guard not deployed/i);
    unmount();
    render(<SignInModePanel pocId={4} mode="public" mayChange maySetPublic guardState="none" onChanged={vi.fn()} />);
    expect(screen.queryByTestId("poc-guard-state")).toBeNull();
  });

  it("SignInMode_ToPublic_SaysTheApplyRunWasQueued", async () => {
    put.mockResolvedValue({ pocId: 4, mode: "public", runId: "run-1", note: null });
    render(<SignInModePanel pocId={4} mode="named" mayChange maySetPublic onChanged={vi.fn()} />);

    fireEvent.click(screen.getByTestId("poc-sign-in-mode-public"));

    expect(await screen.findByTestId("poc-sign-in-mode-said")).toHaveTextContent(/apply run/i);
  });
});
