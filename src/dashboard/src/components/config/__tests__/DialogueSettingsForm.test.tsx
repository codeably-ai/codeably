import { describe, it, expect, vi } from "vitest";
import { render, screen, fireEvent, waitFor } from "@testing-library/react";
import * as configApi from "@/lib/configApi";
// 2026-12-03-2ab4d: the catalog the admin-agent picker reads; empty unless a test sets agents.
let catalogAgents: string[] = [];
vi.mock("../ConfigCatalogProvider", async (importOriginal) => ({
  ...(await importOriginal<typeof import("../ConfigCatalogProvider")>()),
  useOptionalConfigCatalog: () => ({ agents: catalogAgents.map((id) => ({ id })) }),
}));

import { SettingsForm } from "../SettingsForm";
import type { DialogueSetting } from "@/lib/configApi";

// 2026-11-28-d1ffb: whether a series question's recommendation is taken by default at all sits beside its minutes, and both
// help texts name the value, the reason and the key.

const dialogue: DialogueSetting = {
  hotWaitSeconds: 600, approvalTimeoutSeconds: 259200, mockMaxChars: 90000, mockVersionsPerSpec: 20, mockVersionsPerConversation: 100,
  seriesMasterBudgetUsd: 20, seriesStatusMinutes: 15, questionDefaultMinutes: 120,
};

describe("Dialogue settings", () => {
  it("reads an absent toggle as on and turns the default off", () => {
    const onChange = vi.fn();
    render(<SettingsForm settingKey="dialogue" value={dialogue} onChange={onChange} capabilities={null} />);

    const toggle = screen.getByTestId("setting-dialogue-questiondefault-enabled");
    expect(toggle.getAttribute("data-selected")).toBe("true");
    fireEvent.click(toggle);
    expect(onChange.mock.calls.at(-1)![0]).toMatchObject({ questionDefaultEnabled: false, questionDefaultMinutes: 120 });
  });

  it("shows a stored off as off", () => {
    render(<SettingsForm settingKey="dialogue" value={{ ...dialogue, questionDefaultEnabled: false }} onChange={vi.fn()} capabilities={null} />);

    expect(screen.getByTestId("setting-dialogue-questiondefault-enabled").getAttribute("data-selected")).toBe("false");
  });

  it("offers the MCP talk wait, reading an absent value as 40 (2026-12-06-9801c)", () => {
    const onChange = vi.fn();
    render(<SettingsForm settingKey="dialogue" value={dialogue} onChange={onChange} capabilities={null} />);

    const field = screen.getByTestId("setting-dialogue-mcp-talk-wait") as HTMLInputElement;
    expect(field.value).toBe("40");
    fireEvent.change(field, { target: { value: "25" } });
    expect(onChange.mock.calls.at(-1)![0]).toMatchObject({ mcpTalkWaitSeconds: 25 });
    expect(screen.getByText(/40 by default\..*tool-call timeout.*Key: dialogue\.mcp_talk_wait_seconds/)).toBeTruthy();
  });

  it("offers the question batch bound, reading an absent value as 4 (2026-12-07-77d3d)", () => {
    const onChange = vi.fn();
    render(<SettingsForm settingKey="dialogue" value={dialogue} onChange={onChange} capabilities={null} />);

    const field = screen.getByTestId("setting-dialogue-question-batch") as HTMLInputElement;
    expect(field.value).toBe("4");
    fireEvent.change(field, { target: { value: "3" } });
    expect(onChange.mock.calls.at(-1)![0]).toMatchObject({ questionBatchMax: 3 });
    expect(screen.getByText(/4 by default\..*one readable card.*Key: dialogue\.question_batch_max/)).toBeTruthy();
  });

  it("names value, reason and key in both help texts", () => {
    render(<SettingsForm settingKey="dialogue" value={dialogue} onChange={vi.fn()} capabilities={null} />);

    expect(screen.getByText(/On by default\..*Key: dialogue\.question_default_enabled/)).toBeTruthy();
    expect(screen.getByText(/120 by default\..*does not hold the series up.*Key: dialogue\.question_default_minutes/)).toBeTruthy();
  });
});

// 2026-12-06-d153a: how long a chat link code works, with its value, reason and key.
describe("Dialogue settings — chat link", () => {
  it("reads an absent value as 30 and stores the minutes", () => {
    const onChange = vi.fn();
    render(<SettingsForm settingKey="dialogue" value={dialogue} onChange={onChange} capabilities={null} />);

    const field = screen.getByTestId("setting-dialogue-chatlink") as HTMLInputElement;
    expect(field.value).toBe("30");
    fireEvent.change(field, { target: { value: "10" } });
    expect(onChange.mock.calls.at(-1)![0]).toMatchObject({ chatLinkMinutes: 10 });
    expect(screen.getByText(/30 by default\..*Key: dialogue\.chat_link_minutes/)).toBeTruthy();
  });
});

// 2026-12-06-d153d: how much of a thread the chat front desk remembers, with its value, reason and key.
describe("Dialogue settings — front desk memory", () => {
  it("reads an absent value as 8000 and stores the characters", () => {
    const onChange = vi.fn();
    render(<SettingsForm settingKey="dialogue" value={dialogue} onChange={onChange} capabilities={null} />);

    const field = screen.getByTestId("setting-dialogue-frontdeskhistory") as HTMLInputElement;
    expect(field.value).toBe("8000");
    fireEvent.change(field, { target: { value: "2000" } });
    expect(onChange.mock.calls.at(-1)![0]).toMatchObject({ frontDeskHistoryChars: 2000 });
    expect(screen.getByText(/8000 by default\..*Key: dialogue\.front_desk_history_chars/)).toBeTruthy();
  });
});

// 2026-12-07-dce3d: how long a thread's exchange with the front desk is kept, with its value, reason and key.
describe("Dialogue settings — front desk retention", () => {
  it("reads an absent value as 30, writes frontDeskRetentionDays and names the key", () => {
    const onChange = vi.fn();
    render(<SettingsForm settingKey="dialogue" value={dialogue} onChange={onChange} capabilities={null} />);

    const field = screen.getByTestId("setting-dialogue-frontdeskretentiondays") as HTMLInputElement;
    expect(field.value).toBe("30");
    fireEvent.change(field, { target: { value: "7" } });
    expect(onChange.mock.calls.at(-1)![0]).toMatchObject({ frontDeskRetentionDays: 7 });
    expect(screen.getByText(/30 by default\..*Key: dialogue\.front_desk_retention_days/)).toBeTruthy();
  });
});

// 2026-12-07-8c7f: how many codes a chat link's confirmation takes, with its value, reason and key.
describe("Dialogue settings — chat link tries", () => {
  it("reads an absent value as 3 and stores the tries", () => {
    const onChange = vi.fn();
    render(<SettingsForm settingKey="dialogue" value={dialogue} onChange={onChange} capabilities={null} />);

    const field = screen.getByTestId("setting-dialogue-chatlinkattempts") as HTMLInputElement;
    expect(field.value).toBe("3");
    fireEvent.change(field, { target: { value: "5" } });
    expect(onChange.mock.calls.at(-1)![0]).toMatchObject({ chatLinkAttempts: 5 });
    expect(screen.getByText(/3 by default\..*Key: dialogue\.chat_link_attempts/)).toBeTruthy();
  });
});

// 2026-12-03-2ab4d: the admin agent is a pick from the configured agents.
describe("Dialogue settings — admin agent", () => {
  it("offers the catalog's agents and stores the chosen name", () => {
    catalogAgents = ["azure-default", "azure-medium"];
    const onChange = vi.fn();
    render(<SettingsForm settingKey="dialogue" value={dialogue} onChange={onChange} capabilities={null} />);
    catalogAgents = [];

    const select = screen.getByTestId("setting-dialogue-admin-agent") as HTMLSelectElement;
    expect([...select.options].map((o) => o.value)).toEqual(["", "azure-default", "azure-medium"]);
    fireEvent.change(select, { target: { value: "azure-medium" } });
    expect(onChange.mock.calls.at(-1)![0]).toMatchObject({ adminAgent: "azure-medium" });
  });

  it("keeps a stored name that is no longer configured, marked as such", () => {
    render(<SettingsForm settingKey="dialogue" value={{ ...dialogue, adminAgent: "gone" }} onChange={vi.fn()} capabilities={null} />);

    const select = screen.getByTestId("setting-dialogue-admin-agent") as HTMLSelectElement;
    expect(select.value).toBe("gone");
    expect(select.selectedOptions[0].textContent).toMatch(/gone — not configured/);
  });

  it("stores nothing for the empty choice", () => {
    const onChange = vi.fn();
    render(<SettingsForm settingKey="dialogue" value={{ ...dialogue, adminAgent: "gone" }} onChange={onChange} capabilities={null} />);

    fireEvent.change(screen.getByTestId("setting-dialogue-admin-agent"), { target: { value: "" } });
    expect(onChange.mock.calls.at(-1)![0]).toMatchObject({ adminAgent: null });
  });
});

// 2026-12-15-4d80a: A2A on or off, its wait with value, reason and key, and the Agent Card's address.
describe("Dialogue settings — A2A", () => {
  it("reads an absent switch as on and turns A2A off", () => {
    const onChange = vi.fn();
    render(<SettingsForm settingKey="dialogue" value={dialogue} onChange={onChange} capabilities={null} />);

    const toggle = screen.getByTestId("setting-dialogue-a2a-enabled");
    expect(toggle.getAttribute("data-selected")).toBe("true");
    fireEvent.click(toggle);
    expect(onChange.mock.calls.at(-1)![0]).toMatchObject({ a2aEnabled: false });
    expect(screen.getByText(/On by default\..*404.*Key: dialogue\.a2a_enabled/)).toBeTruthy();
  });

  it("reads an absent wait as 240 and stores the seconds", () => {
    const onChange = vi.fn();
    render(<SettingsForm settingKey="dialogue" value={dialogue} onChange={onChange} capabilities={null} />);

    const field = screen.getByTestId("setting-dialogue-a2a-wait") as HTMLInputElement;
    expect(field.value).toBe("240");
    fireEvent.change(field, { target: { value: "120" } });
    expect(onChange.mock.calls.at(-1)![0]).toMatchObject({ a2aWaitSeconds: 120 });
    expect(screen.getByText(/240 by default\..*300 seconds.*Key: dialogue\.a2a_wait_seconds/)).toBeTruthy();
  });

  // 2026-12-15-4d80c: push off unless turned on, the webhooks per task and the POST timeout, each with value, reason and key.
  it("reads absent push settings as off, 5 and 15, and stores each", () => {
    const onChange = vi.fn();
    render(<SettingsForm settingKey="dialogue" value={dialogue} onChange={onChange} capabilities={null} />);

    const toggle = screen.getByTestId("setting-dialogue-a2a-push-enabled");
    expect(toggle.getAttribute("data-selected")).toBe("false");
    fireEvent.click(toggle);
    expect(onChange.mock.calls.at(-1)![0]).toMatchObject({ a2aPushEnabled: true });
    const configs = screen.getByTestId("setting-dialogue-a2a-push-configs") as HTMLInputElement;
    expect(configs.value).toBe("5");
    fireEvent.change(configs, { target: { value: "3" } });
    expect(onChange.mock.calls.at(-1)![0]).toMatchObject({ a2aPushConfigsPerTask: 3 });
    const timeout = screen.getByTestId("setting-dialogue-a2a-push-timeout") as HTMLInputElement;
    expect(timeout.value).toBe("15");
    fireEvent.change(timeout, { target: { value: "20" } });
    expect(onChange.mock.calls.at(-1)![0]).toMatchObject({ a2aPushTimeoutSeconds: 20 });
    expect(screen.getByText(/Off by default\..*public https address.*master key.*Key: dialogue\.a2a_push_enabled/)).toBeTruthy();
    expect(screen.getByText(/5 by default\..*fans out.*Key: dialogue\.a2a_push_configs_per_task/)).toBeTruthy();
    expect(screen.getByText(/15 by default\..*10 to 30 seconds.*Key: dialogue\.a2a_push_timeout_seconds/)).toBeTruthy();
  });

  it("shows the Agent Card at the dashboard address, and says to set one without it", () => {
    const { unmount } = render(<SettingsForm settingKey="dialogue" value={{ ...dialogue, dashboardUrl: "https://codeably.example.test/" }}
      onChange={vi.fn()} capabilities={null} />);
    expect(screen.getByTestId("setting-dialogue-a2a-card").textContent)
      .toBe("https://codeably.example.test/.well-known/agent-card.json");
    unmount();

    render(<SettingsForm settingKey="dialogue" value={dialogue} onChange={vi.fn()} capabilities={null} />);
    expect(screen.getByTestId("setting-dialogue-a2a-card").textContent).toMatch(/set the dashboard address/);
  });

  // 2026-12-21-4b12: an empty field shows the address the server takes from CODEABLY_DASHBOARD_ORIGIN, and says so.
  it("DialogueForm_EmptyFieldEnvOrigin_ShowsTheAddressInEffect", async () => {
    vi.spyOn(configApi, "fetchDashboardAddress").mockResolvedValue({ address: "https://codeably.example.test", source: "environment", missing: null });
    render(<SettingsForm settingKey="dialogue" value={dialogue} onChange={vi.fn()} capabilities={null} />);

    await waitFor(() => expect(screen.getByTestId("setting-dialogue-a2a-card").textContent)
      .toBe("https://codeably.example.test/.well-known/agent-card.json"));
    expect(screen.getByText(/uses https:\/\/codeably\.example\.test from CODEABLY_DASHBOARD_ORIGIN/)).toBeTruthy();
  });
});
