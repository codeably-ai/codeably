import { describe, it, expect, vi, beforeEach } from "vitest";
import { render, screen, fireEvent, waitFor } from "@testing-library/react";
import { AccessLogPage } from "../AccessLogPage";
import { accessLogHref } from "@/lib/accessLogApi";

// 2026-12-20-7534f: the access log page asks the route with the filters from the address, then with what the filter bar
// applies; rows show the outcome and a refusal's reason.

const getJson = vi.fn();

vi.mock("@/lib/apiResponse", async (importOriginal) => ({
  ...(await importOriginal<typeof import("@/lib/apiResponse")>()),
  getJson: (...a: unknown[]) => getJson(...a),
}));

vi.mock("next/navigation", () => ({
  useSearchParams: () => new URLSearchParams("poc=5"),
}));

const REFUSED = {
  id: 9, at: "2026-12-21T10:00:00Z", connection: "shop", environment: "prod", callerKind: "app", principal: "ann-person",
  personName: "Ann", runId: null, pocId: 5, project: null, agentId: null, action: "query", query: "{\"table\":\"users\"}",
  rowCount: null, outcome: "refused", refusal: "Table 'users' is not in the slice.", durationMs: 3,
};

describe("AccessLogPage", () => {
  beforeEach(() => {
    getJson.mockReset();
    getJson.mockResolvedValue({ entries: [REFUSED], next: null });
  });

  it("AccessLogPage_FilterBar_QueriesRoute", async () => {
    render(<AccessLogPage />);

    await waitFor(() => expect(getJson).toHaveBeenCalledWith("/api/data/access-log?poc=5", expect.anything()));
    expect(await screen.findByTestId("access-log-refusal-9")).toHaveTextContent("not in the slice");

    fireEvent.change(screen.getByTestId("access-log-filter-connection"), { target: { value: "shop" } });
    fireEvent.change(screen.getByTestId("access-log-filter-outcome"), { target: { value: "refused" } });
    fireEvent.click(screen.getByTestId("access-log-apply"));

    await waitFor(() =>
      expect(getJson).toHaveBeenLastCalledWith("/api/data/access-log?connection=shop&poc=5&outcome=refused", expect.anything()));
  });

  it("asks the next page with the cursor and keeps the rows shown", async () => {
    getJson.mockResolvedValueOnce({ entries: [REFUSED], next: 9 }).mockResolvedValueOnce({ entries: [{ ...REFUSED, id: 4 }], next: null });
    render(<AccessLogPage />);

    fireEvent.click(await screen.findByTestId("access-log-older"));

    expect(await screen.findByTestId("access-log-entry-4")).toBeInTheDocument();
    expect(screen.getByTestId("access-log-entry-9")).toBeInTheDocument();
    expect(getJson).toHaveBeenLastCalledWith("/api/data/access-log?poc=5&cursor=9", undefined);
  });

  it("links a run or a PoC to the page pre-filtered", () => {
    expect(accessLogHref({ run: "r-1" })).toBe("/config/access-log?run=r-1");
    expect(accessLogHref({ poc: "5" })).toBe("/config/access-log?poc=5");
  });
});
