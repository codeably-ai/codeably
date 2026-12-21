import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { AudiencePanel } from "../AudiencePanel";
import type { PocAudience } from "@/lib/pocAudienceApi";

// 2026-12-20-7534e: a maker lists who views a named PoC, answers access requests and confirms the privacy notice when the
// PoC shows a technical connection's data. A removed viewer keeps the app's own pages until their session ends.

const api = vi.hoisted(() => ({
  get: vi.fn(), candidates: vi.fn(), add: vi.fn(), remove: vi.fn(), confirm: vi.fn(), settle: vi.fn(),
}));
vi.mock("@/lib/pocAudienceApi", () => ({
  getPocAudience: (...a: unknown[]) => api.get(...a),
  getPocViewerCandidates: (...a: unknown[]) => api.candidates(...a),
  addPocViewer: (...a: unknown[]) => api.add(...a),
  removePocViewer: (...a: unknown[]) => api.remove(...a),
  confirmPocPrivacy: (...a: unknown[]) => api.confirm(...a),
  settlePocAccessRequest: (...a: unknown[]) => api.settle(...a),
}));

const notice = { en: "This PoC shows data from sales-db.", de: "Dieser PoC zeigt Daten aus sales-db.", needed: false, token: "tok", confirmedBy: null, confirmedAt: null, refusal: null };
const base: PocAudience = { mode: "named", viewers: [], requests: [], connections: [], notice, sessionHours: 8 };

beforeEach(() => Object.values(api).forEach((f) => f.mockReset()));

describe("AudiencePanel", () => {
  it("AudiencePanel_Accept_AddsTheViewer", async () => {
    api.get.mockResolvedValue({ ...base, requests: [{ id: 3, name: "Bob", email: "bob@example.com", at: "2026-12-21T10:00:00Z" }] });
    api.settle.mockResolvedValue({ ...base, viewers: [{ id: 9, name: "Bob", email: "bob@example.com", pinned: true }] });
    render(<AudiencePanel pocId={4} />);

    fireEvent.click(await screen.findByTestId("poc-audience-accept-3"));

    await waitFor(() => expect(api.settle).toHaveBeenCalledWith(4, 3, "accept"));
    expect(await screen.findByTestId("poc-audience-viewer-9")).toHaveTextContent("Bob");
    expect(screen.queryByTestId("poc-audience-request-3")).not.toBeInTheDocument();
  });

  it("AudiencePanel_SaysARemovedViewerKeepsThePagesUntilTheSessionEnds", async () => {
    api.get.mockResolvedValue(base);
    render(<AudiencePanel pocId={4} />);

    expect(await screen.findByTestId("poc-audience-session-note")).toHaveTextContent(/8 hours.*data stops for them at once/);
  });

  it("AudiencePanel_AddByEmail_SendsTheEmail", async () => {
    api.get.mockResolvedValue(base);
    api.add.mockResolvedValue({ ...base, viewers: [{ id: 2, name: "cid@example.com", email: "cid@example.com", pinned: false }] });
    render(<AudiencePanel pocId={4} />);

    fireEvent.change(await screen.findByTestId("poc-audience-email"), { target: { value: " cid@example.com " } });
    fireEvent.click(screen.getByTestId("poc-audience-add-email"));

    await waitFor(() => expect(api.add).toHaveBeenCalledWith(4, { email: "cid@example.com" }));
    expect(await screen.findByTestId("poc-audience-viewer-2")).toHaveTextContent(/not signed in yet/);
  });

  it("AudiencePanel_StaleNotice_ConfirmSendsTheTokenItShowed", async () => {
    const stale = { ...notice, needed: true, refusal: "nobody has confirmed its privacy notice" };
    api.get.mockResolvedValue({ ...base, connections: [{ name: "sales-db", maxPeople: 5, note: null }], notice: stale });
    api.confirm.mockResolvedValue({ ...base, connections: [{ name: "sales-db", maxPeople: 5, note: null }], notice: { ...stale, refusal: null } });
    render(<AudiencePanel pocId={4} />);

    expect(await screen.findByTestId("poc-audience-notice-text")).toHaveTextContent("This PoC shows data from sales-db.");
    fireEvent.click(screen.getByTestId("poc-audience-confirm"));

    await waitFor(() => expect(api.confirm).toHaveBeenCalledWith(4, "tok"));
    expect(await screen.findByTestId("poc-audience-current")).toBeInTheDocument();
  });

  it("AudiencePanel_NoConnection_NoNoticeToConfirm", async () => {
    api.get.mockResolvedValue(base);
    render(<AudiencePanel pocId={4} />);

    expect(await screen.findByTestId("poc-audience-no-connection")).toBeInTheDocument();
    expect(screen.queryByTestId("poc-audience-confirm")).not.toBeInTheDocument();
  });
});
