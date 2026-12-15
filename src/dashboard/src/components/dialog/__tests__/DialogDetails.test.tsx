import { describe, it, expect, vi } from "vitest";
import { fireEvent, render, screen } from "@testing-library/react";
import { DialogPane } from "../DialogPane";
import type { FiledWork } from "@/types/spec-dialog";
import type { SeriesRunView } from "@/types/series";

// 2026-12-14-666cg: Details open with » at the end of its tabs, collapsed as a strip with the filed count and the
// series dot, and ⌘. / Ctrl+. toggling it.

const series: SeriesRunView = {
  id: "sr-1", state: "done", headState: "series done", landed: 3, total: 3, elapsed: "2h", cost: "$6.80",
  eta: null, tickets: [], criticalPath: [], criticalPathLeft: null, policy: "merge by hand", question: null, workingOn: [],
};

const work: FiledWork = {
  dialogId: "d-1",
  tickets: ["1", "2", "3"].map((id) => ({
    reference: `R-${id}`, key: `#${id}`, title: `ticket ${id}`, ticketId: id, project: "p", start: null, runs: [], handback: null,
  })),
};

function pane(open: boolean, onToggle = vi.fn()) {
  render(<DialogPane session={null} projects={[]} proposal={null} filed={null} work={work} focus={null}
    onFocus={() => {}} series={series} open={open} onToggle={onToggle} />);
  return onToggle;
}

describe("Details", () => {
  it("DialogPane_Collapsed_ShowsTheStripWithCountAndDot", () => {
    const onToggle = pane(false);

    const strip = screen.getByTestId("dialog-details-strip");
    expect(strip).toHaveAttribute("aria-expanded", "false");
    expect(strip).toHaveTextContent("Details");
    expect(screen.getByTestId("dialog-details-count")).toHaveTextContent("3");
    expect(screen.getByTestId("dialog-details-dot")).toHaveAttribute("data-dot", "green");
    expect(screen.queryByTestId("dialog-pane")).not.toBeInTheDocument();

    fireEvent.click(strip);
    expect(onToggle).toHaveBeenCalledTimes(1);
  });

  it("DialogPane_Open_FoldsWithTheChevron", () => {
    const onToggle = pane(true);

    expect(screen.getByTestId("dialog-pane")).toBeInTheDocument();
    fireEvent.click(screen.getByTestId("dialog-details-fold"));
    expect(onToggle).toHaveBeenCalledTimes(1);
  });

  it("DialogPane_CommandDotAndControlDot_Toggle", () => {
    const onToggle = pane(true);

    fireEvent.keyDown(window, { key: ".", metaKey: true });
    fireEvent.keyDown(window, { key: ".", ctrlKey: true });

    expect(onToggle).toHaveBeenCalledTimes(2);
  });

  it("DialogPane_WithoutAToggle_NeitherFoldsNorListens", () => {
    render(<DialogPane session={null} projects={[]} proposal={null} filed={null} work={work} focus={null}
      onFocus={() => {}} open={false} />);

    expect(screen.getByTestId("dialog-pane")).toBeInTheDocument();
    expect(screen.queryByTestId("dialog-details-fold")).not.toBeInTheDocument();
  });
});
