import { useState } from "react";
import { fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { PocArgoSetting, PocTargetSetting, StudioEntity } from "@/lib/configApi";
import * as configApi from "@/lib/configApi";
import { newPocArgo, PocArgoFields } from "../PocArgoFields";
import { pocGitOpsConnection } from "../PocArgoRepoPicker";
import { previewChartPath } from "../PocPreviewReadBox";
import { newPocTarget } from "../PocsSettingsForm";
import { usePocTargetChecks } from "../usePocTargetChecks";

// 2026-11-23-c81ec: a target's Argo CD area edits the argo block, and Test connection posts {target, argo} with the
// values in the form and shows the server's steps — the token's expiry among them. 2026-12-01-f674: no ApplicationSet
// fields; a transport step says when the token would travel unencrypted. 2026-12-10-110b: the repo URL is picked from the
// GitOps repo's connection discovery, and the read box says what the preview Application reads.

vi.mock("@/lib/auth/session", () => ({ currentAccessToken: async () => null }));

const SECRETS = [{ id: "argo_role_token" }] as StudioEntity[];
const CONNECTIONS = [{ id: "lab", type: "gitlab", authSecret: "T" }] as StudioEntity[];
const REPOS = [{ id: "catalogued", name: "catalogued", branch: "main" }] as StudioEntity[];

function Harness({ seen, start = null, gitops = "" }: { seen: (PocArgoSetting | null)[]; start?: PocArgoSetting | null; gitops?: string }) {
  const [target, setTarget] = useState<PocTargetSetting>({ ...newPocTarget(), name: "main", sourceRepo: gitops, argo: start });
  const checks = usePocTargetChecks();
  return (
    <PocArgoFields target={target} catalog={{ repos: REPOS, connections: CONNECTIONS, secrets: SECRETS }} testId="setting-pocs-target-0"
      check={checks.answer("argo", 0, target)} template={checks.answer("template", 0, target)}
      onCheck={() => checks.run("argo", 0, target)} onCheckTemplate={() => checks.run("template", 0, target)}
      onChange={(argo) => {
        seen.push(argo);
        setTarget({ ...target, argo });
      }} />
  );
}

function answerJson(body: unknown) {
  return {
    ok: true, status: 200, text: async () => JSON.stringify(body), json: async () => body, headers: { get: () => "application/json" },
  } as unknown as Response;
}

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("PocArgoFields", () => {
  const id = "setting-pocs-target-0-argo";

  it("PocArgoFields_RendersTheDefaults_AndEditsRoundTrip", () => {
    const seen: (PocArgoSetting | null)[] = [];
    render(<Harness seen={seen} />);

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
    render(<Harness seen={seen} start={stored} />);

    fireEvent.change(screen.getByTestId(`${id}-project`), { target: { value: "pocs" } });

    expect(seen[seen.length - 1]).toEqual({
      url: "https://argocd.example.internal", tokenSecret: "argo_role_token", project: "pocs", tokenWarnDays: 14, namespace: "argocd", repoUrl: "",
    });
  });

  // 2026-12-07-77d3c: the starter Application's namespace and repo URL; 2026-12-10-110b: a typed URL sits under More options.
  it("PocArgoFields_NamespaceAndTypedRepoUrl_RoundTrip", () => {
    const seen: (PocArgoSetting | null)[] = [];
    render(<Harness seen={seen} />);

    fireEvent.change(screen.getByTestId(`${id}-namespace`), { target: { value: "gitops" } });
    fireEvent.change(screen.getByTestId(`${id}-repo-url`), { target: { value: "https://git.example.internal/poc-gitops.git" } });

    expect(seen[seen.length - 1]).toEqual({ ...newPocArgo(), namespace: "gitops", repoUrl: "https://git.example.internal/poc-gitops.git" });
    expect(screen.getByTestId(`${id}-more`)).toContainElement(screen.getByTestId(`${id}-repo-url`));
  });

  it("PocArgoFields_TestConnection_PostsTheTargetAndTheArgoBlock_AndShowsTheSteps", async () => {
    const report = {
      ok: true,
      steps: [
        { key: "token", label: "Token", ok: true, detail: "The token expires on 2027-02-20." },
        { key: "transport", label: "Transport", ok: true, detail: "the role token travels unencrypted to it" },
      ],
    };
    const fetchMock = vi.fn().mockResolvedValue(answerJson(report));
    vi.stubGlobal("fetch", fetchMock);
    render(<Harness seen={[]} />);
    fireEvent.change(screen.getByTestId(`${id}-url`), { target: { value: "https://argocd.example.internal" } });

    fireEvent.click(screen.getByTestId(`${id}-check-run`));

    expect(await screen.findByTestId(`${id}-check-step-token`)).toHaveTextContent("The token expires on 2027-02-20.");
    expect(screen.getByTestId(`${id}-check-step-transport`)).toHaveTextContent("travels unencrypted");
    expect(screen.getByTestId(`${id}-badge`)).toHaveTextContent("Connected");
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

    fireEvent.change(screen.getByTestId(`${id}-url`), { target: { value: "https://argocd.example.internal" } });
    fireEvent.change(screen.getByTestId(`${id}-url`), { target: { value: "" } });

    expect(seen[seen.length - 1]).toBeNull();
  });
});

describe("PocArgoRepoPicker", () => {
  const id = "setting-pocs-target-0-argo-repo";
  const discovery = {
    discoveredAt: "2026-12-10T08:00:00Z",
    repos: [
      { name: "helm-charts", defaultBranch: "main", url: "https://git.example.com/platform/helm-charts.git" },
      { name: "poc-gitops", defaultBranch: "main", url: "https://git.example.com/platform/poc-gitops.git" },
      { name: "no-address", defaultBranch: "main" },
    ],
  };

  it("PocArgoRepoPicker_ListsTheDiscoveredAddresses_MarksTheGitOpsRepo_AndAPickWritesTheUrl", async () => {
    vi.spyOn(configApi, "fetchConnectionRepos").mockResolvedValue(discovery);
    const seen: (PocArgoSetting | null)[] = [];
    render(<Harness seen={seen} gitops="lab/poc-gitops" />);

    const own = await screen.findByTestId(`${id}-row-poc-gitops`);
    expect(own).toHaveTextContent("https://git.example.com/platform/poc-gitops.git");
    expect(own).toHaveTextContent("GitOps repository of this target");
    expect(screen.queryByTestId(`${id}-row-no-address`)).toBeNull();
    expect(screen.getByTestId(`${id}-default`)).toBeChecked();

    fireEvent.click(screen.getByTestId(`${id}-pick-poc-gitops`));

    expect(seen[seen.length - 1]).toEqual({ ...newPocArgo(), repoUrl: "https://git.example.com/platform/poc-gitops.git" });
    expect(screen.getByTestId(`${id}-pick-poc-gitops`)).toBeChecked();
    expect(screen.getByTestId("setting-pocs-target-0-argo-read-repo")).toHaveTextContent("https://git.example.com/platform/poc-gitops.git");
  });

  it("PocArgoRepoPicker_ACatalogGitOpsRepo_HasNothingToList_AndSaysToTypeIt", () => {
    render(<Harness seen={[]} gitops="catalogued" />);

    expect(screen.getByTestId(`${id}-no-connection`)).toHaveTextContent("Type the address under More options");
  });

  it("PocGitOpsConnection_ReadsTheGitOpsRepo_ElseTheSourceRepo", () => {
    const target = { ...newPocTarget(), sourceRepo: "lab/src" };
    expect(pocGitOpsConnection(target, CONNECTIONS, REPOS)).toEqual({ connection: "lab", name: "src" });
    expect(pocGitOpsConnection({ ...target, gitopsRepo: "lab/ops" }, CONNECTIONS, REPOS)).toEqual({ connection: "lab", name: "ops" });
    expect(pocGitOpsConnection({ ...target, gitopsRepo: "catalogued" }, CONNECTIONS, REPOS)).toBeNull();
    expect(pocGitOpsConnection({ ...target, sourceRepo: "elsewhere/x" }, CONNECTIONS, REPOS)).toBeNull();
  });
});

describe("PocPreviewReadBox", () => {
  const id = "setting-pocs-target-0-argo-read";

  it("PocPreviewReadBox_BeforeACheck_ShowsTheChartFromTheDraft_AndSaysWhatIsNotKnownYet", () => {
    render(<Harness seen={[]} />);

    expect(screen.getByTestId(`${id}-chart`)).toHaveTextContent("poc-template/preview-chart");
    expect(screen.getByTestId(`${id}-repo`)).toHaveTextContent("as codeably builds it");
    expect(screen.getByTestId(`${id}-branch`)).toHaveTextContent("default branch");
    expect(screen.getByTestId(`${id}-refresh`)).toHaveTextContent("Argo CD is not connected");
  });

  it("PocPreviewReadBox_AfterACheck_ShowsWhatTheServerWillUse", async () => {
    const report = { files: [], items: [{ key: "preview_chart", ok: true, sentence: "ok" }],
      preview: { repoUrl: "https://git.example.com/platform/poc-gitops", chartPath: "poc-template/preview-chart", branch: "trunk" } };
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(answerJson(report)));
    const stored = { ...newPocArgo(), url: "https://argocd.example.com", tokenSecret: "argo_role_token" };
    render(<Harness seen={[]} start={stored} />);

    fireEvent.click(screen.getByTestId(`${id}-check-run`));

    expect(await screen.findByText("trunk")).toBeInTheDocument();
    expect(screen.getByTestId(`${id}-repo`)).toHaveTextContent("https://git.example.com/platform/poc-gitops");
    expect(screen.getByTestId(`${id}-refresh`)).toHaveTextContent("at path /");
  });

  it("PreviewChartPath_TrimsTrailingSlashes", () => {
    expect(previewChartPath("poc-template/")).toBe("poc-template/preview-chart");
  });
});
