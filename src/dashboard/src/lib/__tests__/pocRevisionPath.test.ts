import { describe, expect, it } from "vitest";
import { isRevisionPipeline } from "../pocRevisionPath";

// 2026-12-07-77d3c: a revision goes its way through poc-deploy (a ZIP) or poc-publish (a commit on the PoC's branch).
describe("isRevisionPipeline", () => {
  it("isRevisionPipeline_DeployAndPublish_AreRevisionRuns_ActsAreNot", () => {
    expect(isRevisionPipeline("poc-deploy")).toBe(true);
    expect(isRevisionPipeline("poc-publish")).toBe(true);
    expect(isRevisionPipeline("poc-stop")).toBe(false);
    expect(isRevisionPipeline(null)).toBe(false);
  });
});
