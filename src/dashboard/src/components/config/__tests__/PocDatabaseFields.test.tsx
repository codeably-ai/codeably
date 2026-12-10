import { useState } from "react";
import { fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { PocDatabaseSetting, PocTargetSetting, StudioEntity } from "@/lib/configApi";
import { PocDatabaseFields } from "../PocDatabaseFields";
import { newPocTarget } from "../PocsSettingsForm";
import { usePocTargetChecks } from "../usePocTargetChecks";

// 2026-12-07-77d3b: a target's database area edits the database block, sends null when emptied, and Test connection
// posts {target, database} and shows the server's steps — the version among them. 2026-12-10-110b: through the target's checks.

vi.mock("@/lib/auth/session", () => ({ currentAccessToken: async () => null }));

const SECRETS = [{ id: "poc_db_admin" }] as StudioEntity[];

function Harness({ seen }: { seen: (PocDatabaseSetting | null)[] }) {
  const [target, setTarget] = useState<PocTargetSetting>({ ...newPocTarget(), name: "main", database: null });
  const checks = usePocTargetChecks();
  return (
    <PocDatabaseFields database={target.database} secrets={SECRETS} testId="t" check={checks.answer("database", 0, target)}
      onCheck={() => checks.run("database", 0, target)}
      onChange={(next) => {
        seen.push(next);
        setTarget({ ...target, database: next });
      }} />
  );
}

afterEach(() => vi.unstubAllGlobals());

describe("PocDatabaseFields", () => {
  it("PocDatabaseFields_EditsRoundTrip_AndEmptiedSendsNull", () => {
    const seen: (PocDatabaseSetting | null)[] = [];
    render(<Harness seen={seen} />);

    fireEvent.change(screen.getByTestId("t-database-provider"), { target: { value: "postgres" } });
    fireEvent.change(screen.getByTestId("t-database-admin-secret"), { target: { value: "poc_db_admin" } });
    expect(seen[seen.length - 1]).toEqual({ provider: "postgres", adminSecret: "poc_db_admin" });

    fireEvent.change(screen.getByTestId("t-database-provider"), { target: { value: "" } });
    fireEvent.change(screen.getByTestId("t-database-admin-secret"), { target: { value: "" } });
    expect(seen[seen.length - 1]).toBeNull();
  });

  it("PocDatabaseFields_TestConnection_PostsTheTargetAndTheBlock_AndShowsTheVersion", async () => {
    const report = { ok: true, steps: [{ key: "host", label: "Host", ok: true, detail: "The server reaches the database: PostgreSQL 16.4" }] };
    const fetchMock = vi.fn().mockResolvedValue({
      ok: true, status: 200, text: async () => JSON.stringify(report), json: async () => report,
      headers: { get: () => "application/json" },
    } as unknown as Response);
    vi.stubGlobal("fetch", fetchMock);
    render(<Harness seen={[]} />);
    fireEvent.change(screen.getByTestId("t-database-provider"), { target: { value: "sqlserver" } });

    fireEvent.click(screen.getByTestId("t-database-check-run"));

    expect(await screen.findByTestId("t-database-check-step-host")).toHaveTextContent("PostgreSQL 16.4");
    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    expect(String(url)).toMatch(/\/api\/config\/pocs\/database\/check$/);
    expect(JSON.parse(String(init.body))).toEqual({ target: "main", database: { provider: "sqlserver", adminSecret: "" } });
  });
});
