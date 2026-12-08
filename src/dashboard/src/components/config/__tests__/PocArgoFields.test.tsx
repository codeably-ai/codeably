import { useState } from "react";
import { fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { PocArgoSetting, StudioEntity } from "@/lib/configApi";
import { newPocArgo, PocArgoFields } from "../PocArgoFields";

// 2026-11-23-c81ec: a target's Argo CD section edits the argo block, and Test connection posts {target, argo} with the
// values in the form and shows the server's steps — the token's expiry among them. 2026-12-01-f674: no ApplicationSet
// fields; a transport step says when the token would travel unencrypted.

vi.mock("@/lib/auth/session", () => ({ currentAccessToken: async () => null }));

const SECRETS = [{ id: "argo_role_token" }] as StudioEntity[];

function Harness({ seen }: { seen: (PocArgoSetting | null)[] }) {
  const [argo, setArgo] = useState<PocArgoSetting | null>(null);
  return (
    <PocArgoFields argo={argo} target="main" secrets={SECRETS} testId="setting-pocs-target-0"
      onChange={(next) => {
        seen.push(next);
        setArgo(next);
      }} />
  );
}

afterEach(() => vi.unstubAllGlobals());

describe("PocArgoFields", () => {
  it("PocArgoFields_RendersTheDefaults_AndEditsRoundTrip", () => {
    const seen: (PocArgoSetting | null)[] = [];
    render(<Harness seen={seen} />);
    const id = "setting-pocs-target-0-argo";
    fireEvent.click(screen.getByTestId(`${id}-toggle`));

    expect(screen.getByTestId(`${id}-token-warn-days`)).toHaveValue(14);
    expect(screen.getByTestId(`${id}-namespace`)).toHaveValue("argocd");
    for (const gone of ["destination-server", "application-set", "generator-requeue-seconds", "install-application-set"])
      expect(screen.queryByTestId(`${id}-${gone}`), gone).toBeNull();

    fireEvent.change(screen.getByTestId(`${id}-url`), { target: { value: "http://argocd.test.example.internal" } });
    fireEvent.change(screen.getByTestId(`${id}-token-secret`), { target: { value: "argo_role_token" } });
    fireEvent.change(screen.getByTestId(`${id}-project`), { target: { value: "pocs" } });

    expect(seen[seen.length - 1]).toEqual({
      ...newPocArgo(), url: "http://argocd.test.example.internal", tokenSecret: "argo_role_token", project: "pocs",
    });
  });

  // 2026-12-01-f674: a block stored before carries the retired keys; the form sends only the keys the server reads.
  it("PocArgoFields_AStoredBlockWithRetiredKeys_SendsOnlyTheKeysTheServerReads", () => {
    const seen: (PocArgoSetting | null)[] = [];
    const stored = { url: "https://argocd.example.internal", tokenSecret: "argo_role_token", project: "", tokenWarnDays: 14,
      namespace: "argocd", repoUrl: "", installApplicationSet: true } as unknown as PocArgoSetting;
    render(<PocArgoFields argo={stored} target="main" secrets={SECRETS} testId="t" onChange={(next) => seen.push(next)} />);
    fireEvent.click(screen.getByTestId("t-argo-toggle"));

    fireEvent.change(screen.getByTestId("t-argo-project"), { target: { value: "pocs" } });

    expect(seen[seen.length - 1]).toEqual({
      url: "https://argocd.example.internal", tokenSecret: "argo_role_token", project: "pocs", tokenWarnDays: 14, namespace: "argocd", repoUrl: "",
    });
  });

  // 2026-12-07-77d3c: the starter Application's namespace and repo URL are edited like the other keys.
  it("PocArgoFields_NamespaceAndRepoUrl_RoundTrip", () => {
    const seen: (PocArgoSetting | null)[] = [];
    render(<Harness seen={seen} />);
    const id = "setting-pocs-target-0-argo";
    fireEvent.click(screen.getByTestId(`${id}-toggle`));

    fireEvent.change(screen.getByTestId(`${id}-namespace`), { target: { value: "gitops" } });
    fireEvent.change(screen.getByTestId(`${id}-repo-url`), { target: { value: "https://git.example.internal/poc-gitops.git" } });

    expect(seen[seen.length - 1]).toEqual({ ...newPocArgo(), namespace: "gitops", repoUrl: "https://git.example.internal/poc-gitops.git" });
  });

  it("PocArgoFields_TestConnection_PostsTheTargetAndTheArgoBlock_AndShowsTheSteps", async () => {
    const report = {
      ok: true,
      steps: [
        { key: "token", label: "Token", ok: true, detail: "The token expires on 2027-02-20." },
        { key: "transport", label: "Transport", ok: true, detail: "the role token travels unencrypted to it" },
      ],
    };
    const fetchMock = vi.fn().mockResolvedValue({
      ok: true, status: 200, text: async () => JSON.stringify(report), json: async () => report,
      headers: { get: () => "application/json" },
    } as unknown as Response);
    vi.stubGlobal("fetch", fetchMock);
    render(<Harness seen={[]} />);
    const id = "setting-pocs-target-0-argo";
    fireEvent.click(screen.getByTestId(`${id}-toggle`));
    fireEvent.change(screen.getByTestId(`${id}-url`), { target: { value: "https://argocd.example.internal" } });

    fireEvent.click(screen.getByTestId(`${id}-check-run`));

    expect(await screen.findByTestId(`${id}-check-step-token`)).toHaveTextContent("The token expires on 2027-02-20.");
    expect(screen.getByTestId(`${id}-check-step-transport`)).toHaveTextContent("travels unencrypted");
    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    expect(String(url)).toMatch(/\/api\/config\/pocs\/argo\/check$/);
    expect(init.method).toBe("POST");
    expect(JSON.parse(String(init.body))).toEqual({
      target: "main", argo: { ...newPocArgo(), url: "https://argocd.example.internal" },
    });
  });

  it("PocArgoFields_EditedBackToTheDefaults_SendsNoBlock", () => {
    const seen: (PocArgoSetting | null)[] = [];
    render(<Harness seen={seen} />);
    const id = "setting-pocs-target-0-argo";
    fireEvent.click(screen.getByTestId(`${id}-toggle`));

    fireEvent.change(screen.getByTestId(`${id}-url`), { target: { value: "https://argocd.example.internal" } });
    fireEvent.change(screen.getByTestId(`${id}-url`), { target: { value: "" } });

    expect(seen[seen.length - 1]).toBeNull();
  });
});
