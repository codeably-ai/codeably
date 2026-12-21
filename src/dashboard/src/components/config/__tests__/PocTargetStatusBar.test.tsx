import { useState } from "react";
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { ApiResponseError } from "@/lib/apiResponse";
import type { PocsSetting, SettingValue } from "@/lib/configApi";
import * as configApi from "@/lib/configApi";
import * as pocsApi from "@/lib/pocsApi";
import { newPocTarget, PocsSettingsForm, type PocsCatalog } from "../PocsSettingsForm";

// 2026-12-10-110b: the PoCs form is three tabs; a target is its status bar and its areas, one open. Check everything runs
// the existing checks, Install the existing install, both only on the saved target where they read it.

vi.mock("@/lib/auth/session", () => ({ currentAccessToken: async () => null }));

const CATALOG: PocsCatalog = { agents: [], trackers: [], repos: [], connections: [], secrets: [] };
const TARGET = {
  ...newPocTarget(), name: "main", sourceRepo: "poc-source",
  argo: { url: "https://argocd.example.com", tokenSecret: "argo_token", project: "", tokenWarnDays: 14, namespace: "argocd", repoUrl: "" },
};
const VALUE = { enabled: true, projectAgent: null, projectTracker: null, targets: [TARGET] } as unknown as PocsSetting;

function Harness({ persisted }: { persisted: PocsSetting | null }) {
  const [value, setValue] = useState<PocsSetting>(VALUE);
  return <PocsSettingsForm value={value} catalog={CATALOG} persisted={persisted} onChange={(next: SettingValue) => setValue(next as PocsSetting)} />;
}

afterEach(() => vi.restoreAllMocks());

describe("PocsSettingsForm tabs and areas", () => {
  it("PocsSettingsForm_Tabs_ShowTheirOwnAreas_OneOpenAtATime", () => {
    render(<Harness persisted={VALUE} />);

    expect(screen.getByTestId("setting-pocs-tab-targets")).toHaveAttribute("aria-selected", "true");
    expect(screen.getByTestId("setting-pocs-target-0-nav-argo")).toBeInTheDocument();
    fireEvent.click(screen.getByTestId("setting-pocs-target-0-nav-lifetime"));
    expect(screen.getByTestId("setting-pocs-target-0-lifetime-area")).toBeInTheDocument();
    expect(screen.queryByTestId("setting-pocs-target-0-repos")).toBeNull();

    fireEvent.click(screen.getByTestId("setting-pocs-tab-chat"));
    expect(screen.getByTestId("setting-pocs-preview")).toBeInTheDocument();
    expect(screen.queryByTestId("setting-pocs-target-0-bar")).toBeNull();

    fireEvent.click(screen.getByTestId("setting-pocs-tab-limits"));
    expect(screen.getByTestId("setting-pocs-machine")).toBeInTheDocument();
    fireEvent.click(screen.getByTestId("setting-pocs-nav-archive"));
    expect(screen.getByTestId("setting-pocs-archive")).toBeInTheDocument();
    expect(screen.queryByTestId("setting-pocs-machine")).toBeNull();
  });

  it("StatusBar_CheckEverything_RunsTheExistingChecks_AndAFailedOneMarksItsArea", async () => {
    const template = vi.spyOn(configApi, "checkPocTemplate").mockResolvedValue({ files: [], items: [{ key: "app", ok: true, sentence: "ok" }] });
    const build = vi.spyOn(configApi, "checkPocBuild").mockResolvedValue({ ok: true, steps: [] });
    const argo = vi.spyOn(configApi, "checkPocArgoDraft").mockResolvedValue({
      ok: false, steps: [{ key: "token", label: "Token", ok: false, detail: "The token expired." }],
    });
    render(<Harness persisted={VALUE} />);

    fireEvent.click(screen.getByTestId("setting-pocs-target-0-bar-check-all"));

    await waitFor(() => expect(screen.getByTestId("setting-pocs-target-0-nav-argo")).toHaveAttribute("data-status", "attention"));
    expect(template).toHaveBeenCalledTimes(1);
    expect(build).toHaveBeenCalledWith("main", expect.anything());
    expect(argo).toHaveBeenCalledTimes(1);
    expect(screen.getByTestId("setting-pocs-target-0-nav-argo")).toHaveTextContent("The connection test failed");
  });

  it("StatusBar_AnUnsavedTarget_WaitsForASave_AndSkipsTheBuildCheck", async () => {
    const template = vi.spyOn(configApi, "checkPocTemplate").mockResolvedValue({ files: [], items: [] });
    const build = vi.spyOn(configApi, "checkPocBuild").mockResolvedValue({ ok: true, steps: [] });
    vi.spyOn(configApi, "checkPocArgoDraft").mockResolvedValue({ ok: true, steps: [] });
    const install = vi.spyOn(pocsApi, "installPocTarget");
    render(<Harness persisted={null} />);

    expect(screen.getByTestId("setting-pocs-target-0-bar-install")).toBeDisabled();
    expect(screen.getByTestId("setting-pocs-target-0-bar-said")).toHaveTextContent("Save first");
    fireEvent.click(screen.getByTestId("setting-pocs-target-0-bar-check-all"));

    await waitFor(() => expect(template).toHaveBeenCalled());
    expect(build).not.toHaveBeenCalled();
    expect(install).not.toHaveBeenCalled();
  });

  // 2026-12-21-0b32: Adopt chart asks first, naming both places it overwrites; only a yes starts the adopting run.
  it("StatusBar_Adopt_AsksNamingBothFolders_ThenInstallsAdopting", async () => {
    const install = vi.spyOn(pocsApi, "installPocTarget").mockResolvedValue({ target: "main", succeeded: true, runId: "r1", message: "adopted" });
    render(<Harness persisted={VALUE} />);

    fireEvent.click(screen.getByTestId("setting-pocs-target-0-bar-adopt"));

    const dialog = await screen.findByTestId("confirm-dialog");
    expect(dialog).toHaveTextContent("poc-template/chart/");
    expect(dialog).toHaveTextContent("poc-template/app/poc.yaml");
    expect(install).not.toHaveBeenCalled();
    fireEvent.click(screen.getByTestId("confirm-dialog-confirm"));
    await waitFor(() => expect(install).toHaveBeenCalledWith("main", undefined, true));
    expect(await screen.findByTestId("setting-pocs-target-0-bar-said")).toHaveTextContent("adopted");
  });

  it("StatusBar_AdoptCancelled_StartsNothing", async () => {
    const install = vi.spyOn(pocsApi, "installPocTarget");
    render(<Harness persisted={VALUE} />);

    fireEvent.click(screen.getByTestId("setting-pocs-target-0-bar-adopt"));
    fireEvent.click(await screen.findByTestId("confirm-dialog-cancel"));

    await waitFor(() => expect(screen.queryByTestId("confirm-dialog")).toBeNull());
    expect(install).not.toHaveBeenCalled();
  });

  it("StatusBar_ARefusedCheck_IsSaidOnce_AndMarksNoArea", async () => {
    const refused = new ApiResponseError("/api/config/pocs/template/check", 403, "HTTP 403", "missing diagnostics.probe");
    vi.spyOn(configApi, "checkPocTemplate").mockRejectedValue(refused);
    vi.spyOn(configApi, "checkPocBuild").mockRejectedValue(refused);
    vi.spyOn(configApi, "checkPocArgoDraft").mockRejectedValue(refused);
    render(<Harness persisted={VALUE} />);

    fireEvent.click(screen.getByTestId("setting-pocs-target-0-bar-check-all"));

    expect(await screen.findByTestId("setting-pocs-target-0-bar-refused")).toHaveTextContent("missing diagnostics.probe");
    expect(screen.getByTestId("setting-pocs-target-0-nav-argo")).toHaveAttribute("data-status", "ready");
    expect(screen.getByTestId("setting-pocs-target-0-nav-template")).toHaveAttribute("data-status", "ready");
  });
});
