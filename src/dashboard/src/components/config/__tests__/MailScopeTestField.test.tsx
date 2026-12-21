import { describe, it, expect, vi, beforeEach } from "vitest";
import { render, screen, fireEvent, waitFor } from "@testing-library/react";
import { MailConnectionFields } from "../MailConnectionFields";
import type { ConnectionScopeTest, StudioMcpServer } from "@/lib/configApi";

// 2026-12-21-09b1a: a technical mail connection asks for the probe mailbox and shows its scope Test; a delegated one neither.

const runConnectionScopeTest = vi.fn();
const fetchConnectionScopeTest = vi.fn();

vi.mock("@/lib/configApi", async (importOriginal) => ({
  ...(await importOriginal<typeof import("@/lib/configApi")>()),
  runConnectionScopeTest: (...a: unknown[]) => runConnectionScopeTest(...a),
  fetchConnectionScopeTest: (...a: unknown[]) => fetchConnectionScopeTest(...a),
}));

const SUPPORT: StudioMcpServer = {
  id: "support", transport: "auto", url: "", authSecret: "MAIL_READER", type: "mail", mode: "technical",
  clientId: "mail-reader", mailbox: "support@example.test", probeMailbox: "ceo@example.test",
};

const SCOPED: ConnectionScopeTest = {
  state: "scoped", mailboxStatus: 200, mailboxCode: null, probeStatus: 403, probeCode: "ErrorAccessDenied",
  by: "Ada", at: "2026-12-21T12:00:00Z", current: true, reason: null,
};

describe("MailConnectionFields technical", () => {
  beforeEach(() => {
    runConnectionScopeTest.mockReset();
    fetchConnectionScopeTest.mockReset();
    fetchConnectionScopeTest.mockResolvedValue(null);
  });

  it("saves the probe mailbox", () => {
    const onChange = vi.fn();
    render(<MailConnectionFields draft={SUPPORT} onChange={onChange} />);

    fireEvent.change(screen.getByTestId("form-field-probeMailbox"), { target: { value: "cfo@example.test" } });

    expect(onChange).toHaveBeenCalledWith({ ...SUPPORT, probeMailbox: "cfo@example.test" });
  });

  it("runs the Test and shows it scoped", async () => {
    runConnectionScopeTest.mockResolvedValue(SCOPED);
    render(<MailConnectionFields draft={SUPPORT} onChange={vi.fn()} />);

    fireEvent.click(screen.getByTestId("scope-test-run"));

    await waitFor(() => expect(screen.getByTestId("scope-test-result").dataset.state).toBe("scoped"));
    expect(runConnectionScopeTest).toHaveBeenCalledWith("support");
    expect(screen.getByTestId("scope-test-result").textContent).toContain("403 ErrorAccessDenied");
  });

  it("shows a stored Test as outdated with its reason", async () => {
    fetchConnectionScopeTest.mockResolvedValue({ ...SCOPED, state: "unrestricted", current: false, reason: "The app read the probe mailbox." });
    render(<MailConnectionFields draft={SUPPORT} onChange={vi.fn()} />);

    await waitFor(() => expect(screen.getByTestId("scope-test-reason").textContent).toContain("probe mailbox"));
    expect(screen.getByTestId("scope-test-result").textContent).toContain("changed since");
  });

  // 2026-12-21-09b1b: a no_access Test carries the admin's PowerShell, copyable.
  it("shows a no_access Test's steps", async () => {
    runConnectionScopeTest.mockResolvedValue({ ...SCOPED, state: "no_access", mailboxStatus: 403, steps: "New-ManagementScope -Name 'x'" });
    render(<MailConnectionFields draft={SUPPORT} onChange={vi.fn()} />);

    fireEvent.click(screen.getByTestId("scope-test-run"));

    await waitFor(() => expect(screen.getByTestId("scope-test-steps-text").textContent).toContain("New-ManagementScope"));
    expect(screen.getByTestId("scope-test-steps-copy")).toBeInTheDocument();
  });

  it("asks a delegated connection for neither", () => {
    render(<MailConnectionFields draft={{ ...SUPPORT, mode: "delegated" }} onChange={vi.fn()} />);

    expect(screen.queryByTestId("form-field-probeMailbox")).toBeNull();
    expect(screen.queryByTestId("scope-test-run")).toBeNull();
  });
});
