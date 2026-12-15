import { render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { FindingsProvider } from "../FindingsProvider";
import { DegradedBanner } from "../DegradedBanner";
import { BuildMismatchBanner } from "../BuildMismatchBanner";
import type { StartupFindings } from "@/lib/findingsApi";

// 2026-12-14-666cj: the shell reads the findings once; both banners show from that one answer.
const findingsRequest = vi.fn();
vi.mock("@/lib/findingsApi", () => ({ fetchFindings: () => findingsRequest() }));
vi.mock("@/lib/JobsHubClient", () => ({
  getJobsHubClient: () => ({
    findingsChanged: { add: () => () => {} },
    connectionState: { add: () => () => {} },
    state: () => "Connected",
    subscribeOverview: () => Promise.resolve(() => Promise.resolve()),
  }),
}));

const answer: StartupFindings = {
  degraded: true,
  blocking: 1,
  advisory: 1,
  passFinished: false,
  findings: [
    { subsystem: "redis", severity: "blocking", reason: "no answer from redis", project: null, trigger: null, field: null },
    { subsystem: "build", severity: "advisory", reason: "different builds", project: null, trigger: null, field: null },
  ],
};

describe("FindingsProvider", () => {
  it("FindingsProvider_BothBanners_ShareOneRead", async () => {
    findingsRequest.mockResolvedValue(answer);

    render(
      <FindingsProvider>
        <DegradedBanner />
        <BuildMismatchBanner />
      </FindingsProvider>,
    );

    expect(await screen.findByTestId("degraded-banner")).toHaveTextContent("no answer from redis");
    expect(await screen.findByTestId("build-mismatch-banner")).toHaveTextContent("different builds");
    expect(findingsRequest).toHaveBeenCalledTimes(1);
  });
});
