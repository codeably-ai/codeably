import { render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { YourConnections } from "../YourConnections";
import type { DelegatedGrant } from "@/lib/delegatedConnectionsApi";
import type { ConnectionAccessRequest } from "@/lib/connectionRequestsApi";

// 2026-12-20-7534d: Your connections — the person's own delegated grants and the PoCs allowed to use each. Revoking a
// grant removes it with every consent; withdrawing removes one PoC's consent.

const api = vi.hoisted(() => ({
  grants: vi.fn<() => Promise<DelegatedGrant[]>>(),
  revoke: vi.fn<(id: number) => Promise<void>>(),
  withdraw: vi.fn<(connection: string, poc: number) => Promise<void>>(),
  connect: vi.fn<(connection: string) => Promise<void>>(),
  ask: vi.fn<(connection: string, poc: number) => Promise<void>>(),
  own: vi.fn<() => Promise<ConnectionAccessRequest[]>>(),
}));
vi.mock("@/lib/connectionRequestsApi", () => ({
  requestMailboxAccess: (connection: string, poc: number) => api.ask(connection, poc),
  fetchOwnConnectionRequests: () => api.own(),
}));
vi.mock("@/lib/delegatedConnectionsApi", () => ({
  fetchDelegatedGrants: () => api.grants(),
  revokeGrant: (id: number) => api.revoke(id),
  withdrawPoc: (connection: string, poc: number) => api.withdraw(connection, poc),
  connectDelegated: (connection: string) => api.connect(connection),
}));

const grant = (over: Partial<DelegatedGrant> = {}): DelegatedGrant => ({
  id: 3,
  connection: "mailbox",
  mailbox: "shared@example.test",
  state: "live",
  grantedAt: "2026-12-20T10:00:00Z",
  lastUsed: null,
  pocs: [{ pocId: 7, title: "Mail digest", at: "2026-12-20T10:00:00Z" }],
  ...over,
});

describe("YourConnections", () => {
  beforeEach(() => {
    api.grants.mockReset();
    api.revoke.mockReset();
    api.withdraw.mockReset();
    api.connect.mockReset();
    api.ask.mockReset();
    api.own.mockReset();
    api.own.mockResolvedValue([]);
  });

  // 2026-12-21-09b1b: a grant whose latest read Exchange refused offers Request access per PoC; the request's state and the
  // admin's note show afterwards.
  it("YourConnections_MailboxRefused_RequestsAccessAndShowsTheAnswer", async () => {
    api.grants.mockResolvedValue([grant({ mailboxRefused: true })]);
    api.ask.mockResolvedValue(undefined);
    api.own.mockResolvedValueOnce([]).mockResolvedValue([{
      id: 1, connection: "mailbox", mailbox: "shared@example.test", requester: "Ada", pocId: 7, steps: "x", state: "declined",
      note: "Ask your manager first.", answeredBy: "Admin", at: "2026-12-21T10:00:00Z", answeredAt: "2026-12-21T11:00:00Z",
    }]);
    render(<YourConnections />);
    expect(await screen.findByTestId("connection-refused-3")).toBeInTheDocument();
    (await screen.findByTestId("connection-request-3-7")).click();

    await waitFor(() => expect(api.ask).toHaveBeenCalledWith("mailbox", 7));
    expect(await screen.findByTestId("identity-connection-request-1")).toHaveTextContent("Ask your manager first.");
  });

  it("YourConnections_ListsTheGrantAndItsPocs", async () => {
    api.grants.mockResolvedValue([grant()]);
    render(<YourConnections />);
    expect(await screen.findByTestId("connection-row-3")).toHaveTextContent("shared@example.test");
    expect(screen.getByTestId("connection-poc-3-7")).toHaveTextContent("Mail digest");
  });

  it("YourConnections_Revoke_RemovesTheGrantAndItsConsents", async () => {
    api.grants.mockResolvedValueOnce([grant()]).mockResolvedValueOnce([]);
    api.revoke.mockResolvedValue(undefined);
    render(<YourConnections />);
    (await screen.findByTestId("connection-revoke-3")).click();
    await waitFor(() => expect(api.revoke).toHaveBeenCalledWith(3));
    expect(await screen.findByTestId("identity-connections-none")).toBeInTheDocument();
    expect(screen.queryByTestId("connection-poc-3-7")).not.toBeInTheDocument();
  });

  it("YourConnections_Withdraw_AsksForThatPocOnly", async () => {
    api.grants.mockResolvedValueOnce([grant()]).mockResolvedValueOnce([grant({ pocs: [] })]);
    api.withdraw.mockResolvedValue(undefined);
    render(<YourConnections />);
    (await screen.findByTestId("connection-withdraw-3-7")).click();
    await waitFor(() => expect(api.withdraw).toHaveBeenCalledWith("mailbox", 7));
    await waitFor(() => expect(screen.queryByTestId("connection-poc-3-7")).not.toBeInTheDocument());
  });

  it("YourConnections_Expired_OffersConnectAgain", async () => {
    api.grants.mockResolvedValue([grant({ state: "expired" })]);
    api.connect.mockResolvedValue(undefined);
    render(<YourConnections />);
    (await screen.findByTestId("connection-connect-3")).click();
    await waitFor(() => expect(api.connect).toHaveBeenCalledWith("mailbox"));
  });
});
