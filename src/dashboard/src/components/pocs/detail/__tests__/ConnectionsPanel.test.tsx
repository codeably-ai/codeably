import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { ApiResponseError } from "@/lib/apiResponse";
import type { ConnectionChoice } from "@/lib/connectionsApi";
import { ConnectionsPanel } from "../ConnectionsPanel";

// 2026-12-20-7534b: the PoC's connections — a checkbox per choice, Save replaces the list, a refusal
// reads as the server's sentence, a hidden read shows nothing, and a config reader gets the list link.

const read = vi.fn();
const write = vi.fn();
const identity = vi.fn();

vi.mock("@/lib/connectionsApi", () => ({
  getPocConnections: (...args: unknown[]) => read(...args),
  putPocConnections: (...args: unknown[]) => write(...args),
}));
vi.mock("@/hooks/useCallerIdentity", () => ({ useCallerIdentity: () => identity() }));

function choice(over: Partial<ConnectionChoice>): ConnectionChoice {
  return {
    name: "crm", type: "mcp", mode: "technical", description: null, environment: null, owner: "Ann",
    assigned: false, assignable: true, ...over,
  };
}

beforeEach(() => {
  for (const mock of [read, write, identity]) mock.mockReset();
  identity.mockReturnValue({ identity: { permissions: [] } });
});

describe("ConnectionsPanel", () => {
  it("ConnectionsPanel_Save_PutsTheCheckedNames", async () => {
    read.mockResolvedValue({ status: "ok", connections: [choice({}), choice({ name: "wiki", assigned: true })] });
    write.mockResolvedValue([choice({ assigned: true }), choice({ name: "wiki", assigned: true })]);
    render(<ConnectionsPanel pocId={4} />);

    fireEvent.click(await screen.findByTestId("poc-connection-check-crm"));
    fireEvent.click(screen.getByTestId("poc-connections-save"));

    await waitFor(() => expect(write).toHaveBeenCalledWith(4, ["crm", "wiki"]));
    expect(await screen.findByTestId("poc-connections-saved")).toBeInTheDocument();
  });

  it("ConnectionsPanel_NotAssignable_HeldMayBeUnchecked_OtherIsDisabled", async () => {
    read.mockResolvedValue({ status: "ok", connections: [
      choice({ name: "held", assignable: false, assigned: true }),
      choice({ name: "foreign", assignable: false, assigned: false }),
    ] });
    render(<ConnectionsPanel pocId={4} />);

    const held = await screen.findByTestId("poc-connection-check-held");
    expect(held).toBeChecked();
    expect(held).not.toBeDisabled();
    expect(screen.getByTestId("poc-connection-check-foreign")).toBeDisabled();
    fireEvent.click(held);
    expect(held).not.toBeChecked();
    expect(held).toBeDisabled();
  });

  it("ConnectionsPanel_Delegated_SaysItWaits", async () => {
    read.mockResolvedValue({ status: "ok", connections: [choice({ mode: "delegated" })] });
    render(<ConnectionsPanel pocId={4} />);
    expect(await screen.findByTestId("poc-connection-delegated-crm")).toHaveTextContent("waits for delegated runs");
  });

  it("ConnectionsPanel_Refused_ShowsTheServersSentence", async () => {
    read.mockResolvedValue({ status: "ok", connections: [choice({})] });
    write.mockRejectedValue(new ApiResponseError("/api/pocs/4/connections", 403, "HTTP 403", "Only the owner may assign crm."));
    render(<ConnectionsPanel pocId={4} />);

    fireEvent.click(await screen.findByTestId("poc-connection-check-crm"));
    fireEvent.click(screen.getByTestId("poc-connections-save"));
    expect(await screen.findByTestId("poc-connections-refusal")).toHaveTextContent("Only the owner may assign crm.");
  });

  it("ConnectionsPanel_Hidden_RendersNothing", async () => {
    read.mockResolvedValue({ status: "hidden" });
    const { container } = render(<ConnectionsPanel pocId={4} />);
    await waitFor(() => expect(read).toHaveBeenCalled());
    expect(container).toBeEmptyDOMElement();
  });

  it("ConnectionsPanel_ConfigReader_GetsTheListLink", async () => {
    identity.mockReturnValue({ identity: { permissions: ["config.read"] } });
    read.mockResolvedValue({ status: "ok", connections: [] });
    render(<ConnectionsPanel pocId={4} />);
    expect(await screen.findByTestId("poc-connections-list-link")).toHaveAttribute("href", "/config/mcp-servers");
  });

  it("ConnectionsPanel_NoConfigRead_NoListLink", async () => {
    read.mockResolvedValue({ status: "ok", connections: [] });
    render(<ConnectionsPanel pocId={4} />);
    await screen.findByTestId("poc-connections-none");
    expect(screen.queryByTestId("poc-connections-list-link")).toBeNull();
  });
});
