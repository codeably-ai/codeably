import { describe, expect, it } from "vitest";
import { deliveryPath } from "../deliveryApi";
import { NO_FILTER } from "../delivery/deliveryFilter";

// 2026-10-25-0099c: the period and every chosen project ride the query; no project means every readable one.

describe("deliveryApi", () => {
  it("DeliveryPath_PutsThePeriodAndEachChosenProjectInTheQuery", () => {
    expect(deliveryPath(NO_FILTER)).toBe("/api/delivery?period=week");
    expect(deliveryPath({ ...NO_FILTER, period: "day", projects: ["web-shop", "team/alpha"] }))
      .toBe("/api/delivery?period=day&project=web-shop&project=team%2Falpha");
  });

  // 2026-11-12-aeddb: a past period rides as its offset; the current one sends none.
  it("DeliveryPath_PutsAPastPeriodsOffsetInTheQuery", () => {
    expect(deliveryPath({ ...NO_FILTER, period: "month", offset: 2, projects: ["web-shop"] }))
      .toBe("/api/delivery?period=month&offset=2&project=web-shop");
  });

  // 2026-12-14-666cf: every filter rides the query; a range only whole.
  it("DeliveryPath_PutsEveryFilterInTheQuery_AndARangeOnlyWhole", () => {
    const path = deliveryPath({
      ...NO_FILTER, q: " coupon ", kinds: ["code", "poc"], outcomes: ["failed"], startedBy: ["lena"], from: "2026-12-01", to: "2026-12-14",
    });

    expect(path).toBe("/api/delivery?period=week&q=coupon&kind=code&kind=poc&outcome=failed&startedBy=lena&from=2026-12-01&to=2026-12-14");
    expect(deliveryPath({ ...NO_FILTER, from: "2026-12-01" })).toBe("/api/delivery?period=week");
  });
});
