import { describe, expect, it } from "vitest";
import { ticketQuery } from "../ticketQuery";

describe("ticketQuery", () => {
  it("ticketQuery_ANumberWithOrWithoutHash_IsTheId", () => {
    expect(ticketQuery("#123")).toBe("123");
    expect(ticketQuery("123")).toBe("123");
    expect(ticketQuery("  42 ")).toBe("42");
  });

  it("ticketQuery_ATrackerKey_IsTheKeyUpperCased", () => {
    expect(ticketQuery("ABC-123")).toBe("ABC-123");
    expect(ticketQuery("abc-7")).toBe("ABC-7");
    expect(ticketQuery("#DPG-1239")).toBe("DPG-1239");
  });

  it("ticketQuery_Words_AreNoTicket", () => {
    expect(ticketQuery("checkout")).toBeNull();
    expect(ticketQuery("")).toBeNull();
    expect(ticketQuery("12 items")).toBeNull();
    expect(ticketQuery("ABC-")).toBeNull();
  });
});
