import { describe, expect, it } from "vitest";
import { NO_FILTER, filterFromSearch, filterKey, isFiltered, resetFilter, searchOfFilter, toggled } from "../deliveryFilter";

// 2026-12-14-666cf: the Delivery filter and its page address, both ways.

describe("deliveryFilter", () => {
  it("SearchOfFilter_AndFilterFromSearch_RoundTrip", () => {
    const filter = {
      ...NO_FILTER, period: "month" as const, offset: 1, q: "coupon", kinds: ["poc"], outcomes: ["failed", "cancelled"],
      projects: ["web-shop"], startedBy: ["lena"], from: "2026-12-01", to: "2026-12-14",
    };

    const search = searchOfFilter(filter);

    expect(search).toBe("period=month&offset=1&q=coupon&kind=poc&outcome=failed&outcome=cancelled&project=web-shop&startedBy=lena&from=2026-12-01&to=2026-12-14");
    expect(filterFromSearch(new URLSearchParams(search))).toEqual(filter);
  });

  it("FilterFromSearch_UnknownValues_ReadAsTheirDefaults", () => {
    const filter = filterFromSearch(new URLSearchParams("period=year&offset=-3&from=yesterday&to=2026-12-01"));

    expect(filter).toEqual(NO_FILTER);
    expect(searchOfFilter(NO_FILTER)).toBe("");
  });

  it("ResetFilter_KeepsThePeriod_AndClearsEveryFilter", () => {
    const filter = { ...NO_FILTER, period: "day" as const, q: "x", kinds: ["code"], from: "2026-12-01", to: "2026-12-02" };

    expect(isFiltered(filter)).toBe(true);
    expect(resetFilter(filter)).toEqual({ ...NO_FILTER, period: "day" });
    expect(isFiltered(resetFilter(filter))).toBe(false);
  });

  it("Toggled_SwitchesAValue_AndFilterKey_FollowsTheFilter", () => {
    expect(toggled(["a"], "b")).toEqual(["a", "b"]);
    expect(toggled(["a", "b"], "a")).toEqual(["b"]);
    expect(filterKey(NO_FILTER)).not.toBe(filterKey({ ...NO_FILTER, kinds: ["spec"] }));
  });
});
