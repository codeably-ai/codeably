import { fireEvent, render, screen, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { DeliveryTickets } from "../DeliveryTickets";
import { delivery, pocRow } from "./deliveryFixtures";

// 2026-12-14-666cf: the rows sort by attempts, agent time, cost and last activity; a row opens its runs with their
// time split and run links; the id stays the link to the ticket or the PoC.

vi.mock("next/navigation", () => ({ useRouter: () => ({ push: vi.fn(), replace: vi.fn() }), usePathname: () => "/delivery" }));

const order = () => screen.getAllByTestId(/^delivery-ticket-/).map((r) => r.getAttribute("data-testid")!.replace("delivery-ticket-", ""));

describe("DeliveryTickets", () => {
  it("AColumnHead_SortsByIt_ASecondClickTurnsTheOrder", () => {
    render(<DeliveryTickets tickets={delivery().tickets} />);
    expect(order()).toEqual(["GH-102", "GH-101"]);

    fireEvent.click(screen.getByTestId("delivery-sort-cost"));
    expect(order()).toEqual(["GH-101", "GH-102"]);
    fireEvent.click(screen.getByTestId("delivery-sort-cost"));
    expect(order()).toEqual(["GH-102", "GH-101"]);
    fireEvent.click(screen.getByTestId("delivery-sort-attempts"));
    expect(order()).toEqual(["GH-102", "GH-101"]);
    fireEvent.click(screen.getByTestId("delivery-sort-agent"));
    expect(order()).toEqual(["GH-102", "GH-101"]);
    fireEvent.click(screen.getByTestId("delivery-sort-last"));
    expect(order()).toEqual(["GH-102", "GH-101"]);
  });

  it("ARow_OpensItsRuns_WithTheirSplitStarterAndRunLink", () => {
    render(<DeliveryTickets tickets={delivery().tickets} />);

    fireEvent.click(screen.getByTestId("delivery-ticket-GH-101"));
    const runs = screen.getByTestId("delivery-runs-GH-101");

    const attempt = within(runs).getByTestId("delivery-run-GH-101-r1");
    expect(attempt).toHaveTextContent("The run finished its work");
    expect(attempt).toHaveTextContent("started by lena");
    expect(attempt).toHaveTextContent("LLM thinking 20 min · Sandbox & tests 10 min · Other 30 min");
    expect(within(attempt).getByRole("link")).toHaveAttribute("href", "/jobs/GH-101-r1");
    expect(within(runs).getByTestId("delivery-run-GH-101-d1")).toHaveTextContent("Adds cost and time, no attempt");
    fireEvent.click(screen.getByTestId("delivery-expand-GH-101"));
    expect(screen.queryByTestId("delivery-runs-GH-101")).not.toBeInTheDocument();
  });

  it("APocRow_LinksToItsPoc_AndSaysDeployed", () => {
    render(<DeliveryTickets tickets={[pocRow(7)]} />);

    const row = screen.getByTestId("delivery-ticket-poc:7");
    expect(within(row).getByRole("link")).toHaveAttribute("href", "/pocs/7");
    expect(row).toHaveTextContent("PoC Stock board");
    expect(row).toHaveTextContent("Deployed");
  });
});
