import { describe, expect, it, vi } from "vitest";
import { render, screen } from "@testing-library/react";
import { ShellSwitch } from "../ShellSwitch";

// 2026-12-20-7534a: a PoC viewer's sign-in renders without the shell, so none of its providers reads anything.

const path = vi.hoisted(() => ({ value: "/" }));
vi.mock("next/navigation", () => ({ usePathname: () => path.value }));

function renderAt(at: string) {
  path.value = at;
  render(<ShellSwitch bare={<p>bare</p>}><p>shell</p></ShellSwitch>);
}

describe("ShellSwitch", () => {
  it("ShellSwitch_PocSignIn_RendersBare", () => {
    renderAt("/poc-sign-in");
    expect(screen.getByText("bare")).toBeInTheDocument();
    expect(screen.queryByText("shell")).toBeNull();
  });

  it("ShellSwitch_SignInCallback_RendersBare", () => {
    renderAt("/signin-callback");
    expect(screen.getByText("bare")).toBeInTheDocument();
  });

  it("ShellSwitch_ADashboardRoute_RendersTheShell", () => {
    renderAt("/pocs");
    expect(screen.getByText("shell")).toBeInTheDocument();
    expect(screen.queryByText("bare")).toBeNull();
  });
});
