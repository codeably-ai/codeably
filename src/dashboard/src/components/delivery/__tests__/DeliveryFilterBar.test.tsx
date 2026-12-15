import { act, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { NO_FILTER } from "@/lib/delivery/deliveryFilter";
import { DeliveryFilterBar, SEARCH_PAUSE_MS } from "../DeliveryFilterBar";
import { delivery } from "./deliveryFixtures";

// 2026-12-14-666cf: the filter bar — chips with the server's counts toggle their value, the search waits for a pause,
// the dates apply once both are set, Reset keeps the period, Copy link copies the page address.

const onFilter = vi.fn();

beforeEach(() => onFilter.mockReset());
afterEach(() => vi.useRealTimers());

describe("DeliveryFilterBar", () => {
  it("AChip_ShowsItsCount_AndTogglesItsValue", () => {
    render(<DeliveryFilterBar filter={{ ...NO_FILTER, kinds: ["code"] }} view={delivery()} onFilter={onFilter} />);

    expect(screen.getByTestId("delivery-chip-kinds-code")).toHaveTextContent("Code 3");
    expect(screen.getByTestId("delivery-chip-kinds-code")).toHaveAttribute("aria-pressed", "true");
    expect(screen.getByTestId("delivery-chip-startedBy-pickup")).toHaveTextContent("Ticket pickup 1");

    fireEvent.click(screen.getByTestId("delivery-chip-kinds-spec"));
    fireEvent.click(screen.getByTestId("delivery-chip-kinds-code"));

    expect(onFilter).toHaveBeenNthCalledWith(1, { ...NO_FILTER, kinds: ["code", "spec"] });
    expect(onFilter).toHaveBeenNthCalledWith(2, { ...NO_FILTER, kinds: [] });
  });

  it("TheSearch_IsAppliedAfterAPauseInTyping", () => {
    vi.useFakeTimers();
    render(<DeliveryFilterBar filter={NO_FILTER} view={delivery()} onFilter={onFilter} />);

    fireEvent.change(screen.getByTestId("delivery-search"), { target: { value: "coup" } });
    act(() => vi.advanceTimersByTime(SEARCH_PAUSE_MS - 1));
    expect(onFilter).not.toHaveBeenCalled();
    act(() => vi.advanceTimersByTime(1));

    expect(onFilter).toHaveBeenCalledWith({ ...NO_FILTER, q: "coup" });
  });

  it("TypingOn_WhileTheAddressCatchesUp_KeepsWhatWasTyped", () => {
    vi.useFakeTimers();
    const { rerender } = render(<DeliveryFilterBar filter={NO_FILTER} view={delivery()} onFilter={onFilter} />);

    fireEvent.change(screen.getByTestId("delivery-search"), { target: { value: "abc" } });
    act(() => vi.advanceTimersByTime(SEARCH_PAUSE_MS));
    fireEvent.change(screen.getByTestId("delivery-search"), { target: { value: "abcd" } });
    rerender(<DeliveryFilterBar filter={{ ...NO_FILTER, q: "abc" }} view={delivery()} onFilter={onFilter} />);

    expect(screen.getByTestId("delivery-search")).toHaveValue("abcd");
    rerender(<DeliveryFilterBar filter={{ ...NO_FILTER, q: "other" }} view={delivery()} onFilter={onFilter} />);
    expect(screen.getByTestId("delivery-search")).toHaveValue("other");
  });

  it("TheDates_ApplyOnceBothAreSet", () => {
    render(<DeliveryFilterBar filter={{ ...NO_FILTER, offset: 2 }} view={delivery()} onFilter={onFilter} />);

    fireEvent.change(screen.getByTestId("delivery-from"), { target: { value: "2026-12-01" } });
    expect(onFilter).not.toHaveBeenCalled();
    fireEvent.change(screen.getByTestId("delivery-to"), { target: { value: "2026-12-14" } });

    expect(onFilter).toHaveBeenCalledWith({ ...NO_FILTER, from: "2026-12-01", to: "2026-12-14" });
  });

  it("Reset_KeepsThePeriod_AndShowsOnlyWhenSomethingIsFiltered", () => {
    const { rerender } = render(<DeliveryFilterBar filter={{ ...NO_FILTER, period: "day" }} view={delivery()} onFilter={onFilter} />);
    expect(screen.queryByTestId("delivery-reset")).not.toBeInTheDocument();

    rerender(<DeliveryFilterBar filter={{ ...NO_FILTER, period: "day", q: "x", outcomes: ["failed"] }} view={delivery()} onFilter={onFilter} />);
    fireEvent.click(screen.getByTestId("delivery-reset"));

    expect(onFilter).toHaveBeenCalledWith({ ...NO_FILTER, period: "day" });
  });

  it("CopyLink_CopiesThePageAddress_AndSaysSo", async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, "clipboard", { value: { writeText }, configurable: true });
    render(<DeliveryFilterBar filter={NO_FILTER} view={delivery()} onFilter={onFilter} />);

    await act(async () => fireEvent.click(screen.getByTestId("delivery-copy")));

    expect(writeText).toHaveBeenCalledWith(window.location.href);
    expect(screen.getByTestId("delivery-copy")).toHaveTextContent("Link copied");
  });

  it("TheFoot_CountsTheRowsAndAttemptsShown", () => {
    render(<DeliveryFilterBar filter={NO_FILTER} view={delivery()} onFilter={onFilter} />);

    expect(screen.getByTestId("delivery-shown")).toHaveTextContent("2 rows · 3 attempts");
  });
});
