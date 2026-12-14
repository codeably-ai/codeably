import { describe, it, expect } from "vitest";
import { fireEvent, render, screen } from "@testing-library/react";
import { DialogFiledPanel } from "../DialogFiledPanel";
import { DialogFiledTicket } from "../DialogFiledTicket";
import type { FiledWork, SpecDialogFilingPush } from "@/types/spec-dialog";

// 2026-10-14-dbcel: a ticket of a filed list that waits for the tickets it requires is HELD — the
// panel says it waits, and why, rather than claiming it started or failed to.
describe("DialogFiledTicket, for a held ticket of a filed list", () => {
  it("shows waits with the reason", () => {
    const filed: SpecDialogFilingPush = {
      dialogId: "d-1",
      filed: [
        {
          reference: "https://tracker.test/2",
          title: "Use the new endpoint",
          key: "#2",
          start: { state: "Held", reason: "waits for #1 to be merged or marked done by hand" },
        },
      ],
      error: null,
      at: "2026-10-14T09:00:00Z",
    };

    render(<DialogFiledPanel filed={filed} work={null} />);

    // 2026-12-14-666cg: the card's status word and its one sentence.
    expect(screen.getByTestId("dialog-filed-status-https://tracker.test/2")).toHaveTextContent(/^waits$/);
    expect(screen.getByTestId("dialog-filed-line-https://tracker.test/2"))
      .toHaveTextContent("waits for #1 to be merged or marked done by hand");
  });
});

// 2026-12-14-666cg: a filed ticket is one compact card — status, one sentence, and its runs behind a toggle.
describe("DialogFiledTicket, as a card", () => {
  const run = (runId: string, status: string, costUsd: number) => ({
    runId, project: "p", pipeline: "phase-execution", status, costUsd, startedAt: "2026-12-10T08:00:00Z",
    finishedAt: null, pullRequests: [], specs: [], pendingQuestion: null,
  });
  const work: FiledWork = {
    dialogId: "d-1",
    tickets: [{
      reference: "R-412", key: "#412", title: "Check the coupon", ticketId: "412", project: "p",
      start: { state: "Started", reason: "moved into the trigger status" }, handback: null,
      runs: [run("run-2", "success", 1.7), run("run-1", "failed", 1.4)],
    }],
  };

  it("DialogFiledTicket_ShowsStatusAndOneSentence_RunsHiddenUntilClicked", () => {
    render(<DialogFiledTicket ticket={{ reference: "R-412", key: "#412", title: "Check the coupon" }} work={work} />);

    expect(screen.getByTestId("dialog-filed-status-R-412")).toHaveTextContent("success");
    expect(screen.getByTestId("dialog-filed-line-R-412")).toHaveTextContent("moved into the trigger status");
    const toggle = screen.getByTestId("dialog-filed-toggle-R-412");
    expect(toggle).toHaveTextContent("▸ 2 runs · $3.10");
    expect(toggle).toHaveAttribute("aria-expanded", "false");
    expect(screen.getByTestId("dialog-filed-run-run-2")).not.toBeVisible();

    fireEvent.click(toggle);

    expect(toggle).toHaveTextContent("▾ 2 runs · $3.10");
    expect(screen.getByTestId("dialog-filed-run-run-2")).toBeVisible();
  });
});
