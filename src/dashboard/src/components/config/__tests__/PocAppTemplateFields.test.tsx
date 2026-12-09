import { useState } from "react";
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { PocTemplateSetting } from "@/lib/configApi";
import type { PocTemplateVersion } from "@/lib/pocsApi";
import { PocAppTemplateFields } from "../PocAppTemplateFields";

// 2026-12-09-06d8: the installation's PoC template in the PoCs settings — upload, versions with delete, and the switch
// that keeps codeably's template on offer, shown only once a version exists.

const fetchInstallationTemplates = vi.fn<() => Promise<PocTemplateVersion[]>>();
const uploadInstallationTemplate = vi.fn<(file: File) => Promise<PocTemplateVersion>>();
const deleteInstallationTemplate = vi.fn<(id: string) => Promise<void>>();
vi.mock("@/lib/pocsApi", async (importOriginal) => ({
  ...(await importOriginal<typeof import("@/lib/pocsApi")>()),
  fetchInstallationTemplates: () => fetchInstallationTemplates(),
  uploadInstallationTemplate: (file: File) => uploadInstallationTemplate(file),
  deleteInstallationTemplate: (id: string) => deleteInstallationTemplate(id),
}));

const V1: PocTemplateVersion = { id: "v1", fileName: "first.zip", bytes: 4096, at: "2026-12-08T10:00:00Z" };
const V2: PocTemplateVersion = { id: "v2", fileName: "second.zip", bytes: 8192, at: "2026-12-09T10:00:00Z" };

function Harness({ seen }: { seen: PocTemplateSetting[] }) {
  const [template, setTemplate] = useState<PocTemplateSetting>({ offerCodeably: true });
  return <PocAppTemplateFields template={template} onChange={(next) => { seen.push(next); setTemplate(next); }} />;
}

function open() {
  fireEvent.click(screen.getByTestId("setting-pocs-app-template-toggle"));
}

describe("PocAppTemplateFields", () => {
  beforeEach(() => {
    fetchInstallationTemplates.mockReset();
    uploadInstallationTemplate.mockReset();
    deleteInstallationTemplate.mockReset();
  });

  it("PocAppTemplateFields_NothingUploaded_SaysSo_AndHidesTheSwitch", async () => {
    fetchInstallationTemplates.mockResolvedValue([]);
    render(<Harness seen={[]} />);
    open();

    expect(await screen.findByTestId("setting-pocs-app-template-none")).toHaveTextContent("No template uploaded");
    expect(screen.queryByTestId("setting-pocs-app-template-offer-codeably")).not.toBeInTheDocument();
  });

  it("PocAppTemplateFields_WithVersions_ListsThemNewestOffered_AndTheSwitchSaves", async () => {
    fetchInstallationTemplates.mockResolvedValue([V2, V1]);
    const seen: PocTemplateSetting[] = [];
    render(<Harness seen={seen} />);
    open();

    expect(await screen.findByTestId("setting-pocs-app-template-version-v2")).toHaveTextContent("second.zip");
    expect(screen.getByTestId("setting-pocs-app-template-version-v2")).toHaveTextContent("offered");
    expect(screen.getByTestId("setting-pocs-app-template-version-v1")).not.toHaveTextContent("offered");
    expect(screen.getByText(/Chat a PoC and its live preview only work for PoCs built from codeably's template/)).toBeInTheDocument();

    fireEvent.click(screen.getByTestId("setting-pocs-app-template-offer-codeably"));
    expect(seen[seen.length - 1]).toEqual({ offerCodeably: false });
  });

  it("PocAppTemplateFields_ARefusedUpload_ShowsTheServersSentence", async () => {
    fetchInstallationTemplates.mockResolvedValue([]);
    uploadInstallationTemplate.mockRejectedValue(new Error("HTTP 422 — This ZIP can't be a PoC template: no Dockerfile at its root."));
    render(<Harness seen={[]} />);
    open();
    await screen.findByTestId("setting-pocs-app-template-none");

    const file = new File(["zip"], "ours.zip", { type: "application/zip" });
    fireEvent.change(screen.getByTestId("setting-pocs-app-template-file"), { target: { files: [file] } });

    expect(await screen.findByTestId("setting-pocs-app-template-error")).toHaveTextContent("no Dockerfile at its root");
    expect(uploadInstallationTemplate).toHaveBeenCalledWith(file);
  });

  it("PocAppTemplateFields_Delete_RemovesTheVersionAndRereads", async () => {
    fetchInstallationTemplates.mockResolvedValueOnce([V2, V1]).mockResolvedValueOnce([V1]);
    deleteInstallationTemplate.mockResolvedValue(undefined);
    render(<Harness seen={[]} />);
    open();

    fireEvent.click(await screen.findByTestId("setting-pocs-app-template-delete-v2"));

    await waitFor(() => expect(screen.queryByTestId("setting-pocs-app-template-version-v2")).not.toBeInTheDocument());
    expect(deleteInstallationTemplate).toHaveBeenCalledWith("v2");
    expect(screen.getByTestId("setting-pocs-app-template-version-v1")).toHaveTextContent("offered");
  });
});
