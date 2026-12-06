import { describe, expect, it } from "vitest";
import { translator } from "@/lib/i18n/translate";
import { overviewAttention } from "../overviewAttention";
import { catalog, poc, pocs, target, view } from "./overviewFixtures";

// 2026-12-06-6e96b: each attention rule fires on its own fact and on nothing else.

const t = translator("en");
const ids = (input: Parameters<typeof overviewAttention>[1]) => overviewAttention(t, input).map((a) => a.id);

describe("overviewAttention", () => {
  it("OverviewAttention_AHealthyConfiguration_NeedsNothing", () => {
    expect(ids({ catalog: catalog(), pocs: pocs(), view: view() })).toEqual([]);
  });

  it("OverviewAttention_ADiscoveryError_NamesTheConnection", () => {
    const alerts = overviewAttention(t, {
      catalog: catalog(), pocs: pocs(),
      view: view({ discovery: [{ connection: "gh", reposFound: null, discoveredAt: null, lastAttemptAt: null, lastError: "401 Unauthorized" }] }),
    });
    expect(alerts.map((a) => [a.id, a.tone, a.focus])).toEqual([["discovery:gh", "bad", "connection:gh"]]);
    expect(alerts[0].text).toBe("gh: discovery failed, 401 Unauthorized");
  });

  it("OverviewAttention_AFailedPoc_AndAScanBlockedPoc", () => {
    expect(ids({ catalog: catalog(), pocs: pocs(), view: view({ pocs: [poc({ id: 3, name: "crm-demo", state: "failed" })] }) }))
      .toEqual(["poc-failed:3"]);
    expect(ids({ catalog: catalog(), pocs: pocs(), view: view({ pocs: [poc({ id: 4, name: "crm-demo", rollout: "failed" })] }) }))
      .toEqual(["poc-failed:4"]);
    const blocked = overviewAttention(t, { catalog: catalog(), pocs: pocs(), view: view({ pocs: [poc({ id: 5, name: "crm-demo", scanBlocked: true, scanBlocks: 2 })] }) });
    expect(blocked.map((a) => [a.id, a.text, a.focus])).toEqual([["poc-failed:5", "crm-demo: scan blocked", "poc:5"]]);
  });

  it("OverviewAttention_APocAtItsTargetsFirstReminderDay_Expires", () => {
    const at = (daysLeft: number, reminderDays = [7, 1]) => ids({
      catalog: catalog(), pocs: pocs({ targets: [target({ reminderDays })] }), view: view({ pocs: [poc({ id: 6, name: "shop-demo", daysLeft })] }),
    });
    expect(at(7)).toEqual(["poc-expires:6"]);
    expect(at(8)).toEqual([]);
    expect(at(10, [14])).toEqual(["poc-expires:6"]);
    expect(at(3, [])).toEqual([]);
  });

  it("OverviewAttention_AnUnusedSecret_AndAnUnsetSecret", () => {
    const unused = overviewAttention(t, { catalog: catalog({ secrets: [...catalog().secrets, { id: "orphan-key" }] }), pocs: pocs(), view: view() });
    expect(unused.map((a) => [a.id, a.focus])).toEqual([["secret-unused:orphan-key", "secret:orphan-key"]]);
    expect(ids({
      catalog: catalog(), pocs: pocs(),
      view: view({ secrets: [{ name: "agent-key", set: false, setAt: null }, { name: "conn-key", set: true, setAt: null }] }),
    })).toEqual(["secret-unset:agent-key"]);
  });

  it("OverviewAttention_NoRuleForAnAgentWithoutARunLimit", () => {
    expect(ids({ catalog: catalog(), pocs: pocs(), view: view({ runsInUse: [{ agent: "alpha-agent", inUse: 0, limit: null }] }) })).toEqual([]);
  });
});
