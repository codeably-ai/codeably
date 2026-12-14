import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { fakeHub } from "@/components/tickets/__tests__/ticketFixtures";
import { NO_FILTER } from "@/lib/delivery/deliveryFilter";
import { delivery, figures } from "./deliveryFixtures";

// 2026-10-25-0099c: the Delivery page as the approved mock draws it — eight figures, a timeline row per ticket with
// a bar per attempt, why attempts ended, the project rows and the ticket rows.
// 2026-12-14-666cf: its filter is the page URL — read from it, written to it with router.replace.

const push = vi.fn();
const replace = vi.fn();
const search = vi.hoisted(() => ({ current: "" }));
vi.mock("next/navigation", () => ({
  useRouter: () => ({ push, replace }),
  usePathname: () => "/delivery",
  useSearchParams: () => new URLSearchParams(search.current),
}));
const fetchDelivery = vi.hoisted(() => vi.fn());
vi.mock("@/lib/deliveryApi", () => ({ fetchDelivery: (...args: unknown[]) => fetchDelivery(...args) }));

const { DeliveryView } = await import("../DeliveryView");

async function shown() {
  render(<DeliveryView client={fakeHub().client} />);
  return screen.findByTestId("delivery-kpis");
}

beforeEach(() => {
  push.mockReset();
  replace.mockReset();
  search.current = "";
  fetchDelivery.mockReset().mockResolvedValue(delivery());
});

describe("DeliveryView", () => {
  it("Renders_TheTilesTimeSplitTimelineCausesProjectsAndTickets", async () => {
    const kpis = await shown();

    expect(within(kpis).getAllByText(/vs last week/)).toHaveLength(8);
    expect(screen.getByTestId("delivery-kpi-mergeRate")).toHaveTextContent("50%");
    expect(screen.getByTestId("delivery-kpi-ticketsWorked")).toHaveTextContent("+1");
    const row = screen.getByTestId("delivery-row-GH-102");
    expect(within(row).getAllByRole("button")).toHaveLength(2);
    expect(screen.getByTestId("delivery-bar-GH-102-r2").className).toContain("rework");
    expect(within(screen.getByTestId("delivery-row-GH-101")).getByTestId("delivery-merged")).toBeInTheDocument();
    expect(screen.getByTestId("delivery-cause-preflight")).toHaveTextContent("Preflight failed (build, deps)");
    expect(screen.getByTestId("delivery-project-web-shop")).toHaveTextContent("$12.40");
    expect(screen.getByTestId("delivery-time-largest")).toHaveTextContent("Largest part: Other");
    const ticket = screen.getByTestId("delivery-ticket-GH-101");
    expect(ticket).toHaveTextContent("Done");
    expect(within(ticket).getByRole("link")).toHaveAttribute("href", "/tickets/web-shop/GH-101");
  });

  it("ABar_OnHover_SaysWhenHowLongWhyAndWhoStartedIt", async () => {
    await shown();

    fireEvent.mouseMove(screen.getByTestId("delivery-bar-GH-102-r1"), { clientX: 10, clientY: 200 });

    expect(screen.getByTestId("delivery-tip")).toHaveTextContent("GH-102 · attempt 1");
    expect(screen.getByTestId("delivery-tip")).toHaveTextContent("Preflight failed (build, deps)");
    expect(screen.getByTestId("delivery-tip")).toHaveTextContent("code · started by lena");
  });

  it("ANullFigure_ReadsAsADash_AndAnEmptyPeriodSaysSo", async () => {
    fetchDelivery.mockResolvedValue(delivery({
      current: figures({ ticketsWorked: 0, merged: 0, mergeRate: null, medianTimeToMergeSeconds: null }),
      endCauses: [], tickets: [], byProject: [],
    }));
    await shown();

    expect(screen.getByTestId("delivery-kpi-mergeRate")).toHaveTextContent(/^Merge rate\?-/);
    expect(screen.getByText("No attempt ended in this period.")).toBeInTheDocument();
    expect(screen.getByText("No ticket was worked on in this period.")).toBeInTheDocument();
    expect(screen.getByText("Nothing matches the filters.")).toBeInTheDocument();
  });

  it("ATruncatedAnswer_ShowsNoDelta_AndSaysSo", async () => {
    fetchDelivery.mockResolvedValue(delivery({ truncated: true }));
    await shown();

    expect(screen.getByTestId("delivery-kpi-ticketsWorked")).not.toHaveTextContent("+1");
    expect(screen.getByText(/The oldest runs were not read/)).toBeInTheDocument();
  });

  it("TheUrl_RestoresTheFilter_AndItIsWhatIsRead", async () => {
    search.current = "period=month&q=coupon&kind=poc&outcome=failed&project=web-shop&startedBy=lena";
    await shown();

    expect(fetchDelivery).toHaveBeenLastCalledWith({
      ...NO_FILTER, period: "month", q: "coupon", kinds: ["poc"], outcomes: ["failed"], projects: ["web-shop"], startedBy: ["lena"],
    }, expect.any(AbortSignal));
    expect(screen.getByTestId("delivery-chip-kinds-poc")).toHaveAttribute("aria-pressed", "true");
    expect(screen.getByTestId("delivery-search")).toHaveValue("coupon");
  });

  it("ThePeriodSwitch_WritesThePeriodToTheUrl_AndLeavesADateRange", async () => {
    search.current = "from=2026-12-01&to=2026-12-14";
    await shown();
    expect(screen.getByTestId("delivery-period-week")).toHaveAttribute("aria-pressed", "false");

    await act(async () => fireEvent.click(screen.getByTestId("delivery-period-month")));

    expect(replace).toHaveBeenLastCalledWith("/delivery?period=month", { scroll: false });
  });

  // 2026-11-12-aeddb: previous / next step through past periods, next stops at the current one.
  it("PreviousAndNext_StepThroughPastPeriods_NextStopsAtTheCurrentOne", async () => {
    await shown();
    expect(screen.getByTestId("delivery-span")).toHaveTextContent("10-18 → 10-25");
    expect(screen.getByTestId("delivery-next")).toBeDisabled();

    await act(async () => fireEvent.click(screen.getByTestId("delivery-previous")));
    expect(replace).toHaveBeenLastCalledWith("/delivery?offset=1", { scroll: false });
  });

  it("APastPeriodInTheUrl_ReadsIt_AndNextStepsForward", async () => {
    search.current = "offset=2";
    fetchDelivery.mockResolvedValue(delivery({ from: "2026-10-11T18:00:00Z", to: "2026-10-18T18:00:00Z" }));
    await shown();

    expect(fetchDelivery).toHaveBeenLastCalledWith({ ...NO_FILTER, offset: 2 }, expect.any(AbortSignal));
    expect(screen.getByTestId("delivery-span")).toHaveTextContent("10-11 → 10-18");
    await act(async () => fireEvent.click(screen.getByTestId("delivery-next")));
    expect(replace).toHaveBeenLastCalledWith("/delivery?offset=1", { scroll: false });
  });

  it("AChip_WritesTheUrl_AndResetLeavesOnlyThePeriod", async () => {
    search.current = "period=day&q=x";
    await shown();

    await act(async () => fireEvent.click(screen.getByTestId("delivery-chip-projects-web-shop")));
    expect(replace).toHaveBeenLastCalledWith("/delivery?period=day&q=x&project=web-shop", { scroll: false });
    await act(async () => fireEvent.click(screen.getByTestId("delivery-reset")));
    expect(replace).toHaveBeenLastCalledWith("/delivery?period=day", { scroll: false });
  });

  it("ARefusedLink_OffersAResetToTheCurrentUnfilteredPeriod", async () => {
    search.current = "period=day&offset=5000&kind=year";
    fetchDelivery.mockRejectedValue(new Error("400"));
    render(<DeliveryView />);

    const reset = await screen.findByTestId("delivery-failed-reset");
    await act(async () => fireEvent.click(reset));

    expect(replace).toHaveBeenLastCalledWith("/delivery?period=day", { scroll: false });
  });

  it("ACauseClick_SelectsItsOutcomeInTheUrl", async () => {
    await shown();

    await act(async () => fireEvent.click(screen.getByTestId("delivery-cause-preflight")));
    expect(replace).toHaveBeenLastCalledWith("/delivery?outcome=failed", { scroll: false });
  });
});
