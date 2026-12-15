import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { PocArchiveUnavailable } from "@/lib/pocsApi";
import { RevisionDownload } from "../RevisionDownload";

// 2026-12-15-1de8d: the Download of a revision saves its ZIP; a gone upload shows why and its commit's link.

const download = vi.fn<(pocId: number, revision: number, fileName: string) => Promise<void>>();
vi.mock("@/lib/pocsApi", async (importOriginal) => ({
  ...(await importOriginal<typeof import("@/lib/pocsApi")>()),
  downloadPocRevision: (pocId: number, revision: number, fileName: string) => download(pocId, revision, fileName),
}));

describe("RevisionDownload", () => {
  beforeEach(() => { download.mockReset(); });

  it("RevisionDownload_Click_SavesTheRevisionsZip", async () => {
    download.mockResolvedValue(undefined);
    render(<RevisionDownload pocId={4} pocName="12-todo" revision={2} />);

    fireEvent.click(screen.getByTestId("poc-deployment-2-download"));

    await waitFor(() => expect(download).toHaveBeenCalledWith(4, 2, "12-todo-r2.zip"));
    expect(screen.queryByTestId("poc-deployment-2-download-why")).not.toBeInTheDocument();
  });

  it("RevisionDownload_Gone_ShowsTheReason_AndTheCommitLink", async () => {
    download.mockRejectedValue(new PocArchiveUnavailable("The upload of revision 2 was purged after 7 days", "https://git/commit/abc"));
    render(<RevisionDownload pocId={4} pocName="12-todo" revision={2} />);

    fireEvent.click(screen.getByTestId("poc-deployment-2-download"));

    expect(await screen.findByTestId("poc-deployment-2-download-why")).toHaveTextContent("purged after 7 days");
    expect(screen.getByTestId("poc-deployment-2-download-commit")).toHaveAttribute("href", "https://git/commit/abc");
  });
});
