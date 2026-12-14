import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { DeliveryEndCauses } from "../DeliveryEndCauses";

// 2026-12-14-666cf: a cause row says what it means and selects its outcome; a second click clears it.

describe("DeliveryEndCauses", () => {
  it("ACauseClick_SelectsItsOutcome_AndExplainsIt", () => {
    const onOutcome = vi.fn();
    render(<DeliveryEndCauses causes={[{ cause: "superseded", count: 2 }]} outcomes={[]} onOutcome={onOutcome} />);

    expect(screen.getByTestId("delivery-cause-superseded")).toHaveTextContent("A newer attempt of the same work took over.");
    fireEvent.click(screen.getByTestId("delivery-cause-superseded"));

    expect(onOutcome).toHaveBeenCalledWith(["cancelled"]);
  });

  it("TheSelectedCause_IsPressed_AndASecondClickClearsIt", () => {
    const onOutcome = vi.fn();
    render(<DeliveryEndCauses causes={[{ cause: "preflight", count: 1 }]} outcomes={["failed"]} onOutcome={onOutcome} />);

    expect(screen.getByTestId("delivery-cause-preflight")).toHaveAttribute("aria-pressed", "true");
    fireEvent.click(screen.getByTestId("delivery-cause-preflight"));

    expect(onOutcome).toHaveBeenCalledWith([]);
  });
});
