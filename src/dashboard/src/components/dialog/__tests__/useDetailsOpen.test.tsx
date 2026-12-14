import { describe, it, expect, beforeEach, vi } from "vitest";
import { act, renderHook } from "@testing-library/react";
import { DETAILS_KEY, useDetailsOpen, useDetailsShortcut } from "../useDetailsOpen";

// 2026-12-14-666cg: Details' open state — the stored choice, collapsed while nothing is there, opened by what arrives.

const backing = new Map<string, string>();
beforeEach(() => {
  backing.clear();
  Object.defineProperty(window, "localStorage", {
    configurable: true,
    value: {
      getItem: (k: string) => backing.get(k) ?? null,
      setItem: (k: string, v: string) => void backing.set(k, v),
      removeItem: (k: string) => void backing.delete(k),
    },
  });
});

type Props = { hasWork: boolean; conversation: string | null; nudge: unknown };

function mount(initial: Props) {
  return renderHook((props: Props) => useDetailsOpen(props.hasWork, props.conversation, props.nudge), { initialProps: initial });
}

describe("useDetailsOpen", () => {
  it("UseDetailsOpen_NothingStored_IsOpenWhereThereIsWork", () => {
    expect(mount({ hasWork: true, conversation: "s-1", nudge: null }).result.current.open).toBe(true);
  });

  it("UseDetailsOpen_StoredClosed_StaysClosed", () => {
    backing.set(DETAILS_KEY, "closed");
    expect(mount({ hasWork: true, conversation: "s-1", nudge: null }).result.current.open).toBe(false);
  });

  it("UseDetailsOpen_NothingFiled_StartsCollapsedWhateverIsStored", () => {
    backing.set(DETAILS_KEY, "open");
    expect(mount({ hasWork: false, conversation: "s-1", nudge: null }).result.current.open).toBe(false);
  });

  it("UseDetailsOpen_AFilingArriving_OpensIt", () => {
    backing.set(DETAILS_KEY, "closed");
    const hook = mount({ hasWork: false, conversation: "s-1", nudge: null });
    expect(hook.result.current.open).toBe(false);

    hook.rerender({ hasWork: true, conversation: "s-1", nudge: "filed-at-1" });

    expect(hook.result.current.open).toBe(true);
    expect(backing.get(DETAILS_KEY)).toBe("closed");
  });

  it("UseDetailsOpen_AConversationLoadedWithItsFiling_KeepsTheStoredChoice", () => {
    backing.set(DETAILS_KEY, "closed");
    const hook = mount({ hasWork: false, conversation: null, nudge: null });

    hook.rerender({ hasWork: true, conversation: "s-1", nudge: "filed-at-1" });

    expect(hook.result.current.open).toBe(false);
  });

  it("UseDetailsOpen_Toggle_WritesTheChoice", () => {
    const hook = mount({ hasWork: true, conversation: "s-1", nudge: null });

    act(() => hook.result.current.toggle());
    expect(hook.result.current.open).toBe(false);
    expect(hook.result.current.toggled).toBe(true);
    expect(backing.get(DETAILS_KEY)).toBe("closed");

    act(() => hook.result.current.toggle());
    expect(hook.result.current.open).toBe(true);
    expect(backing.get(DETAILS_KEY)).toBe("open");
  });

  it("UseDetailsOpen_Reveal_OpensWithoutStoring", () => {
    const hook = mount({ hasWork: false, conversation: "s-1", nudge: null });

    act(() => hook.result.current.reveal());

    expect(hook.result.current.open).toBe(true);
    expect(backing.has(DETAILS_KEY)).toBe(false);
  });

  it("UseDetailsShortcut_CommandOrControlDot_Toggles", () => {
    const toggle = vi.fn();
    const hook = renderHook(({ on }: { on: boolean }) => useDetailsShortcut(on, toggle), { initialProps: { on: true } });

    window.dispatchEvent(new KeyboardEvent("keydown", { key: ".", metaKey: true }));
    window.dispatchEvent(new KeyboardEvent("keydown", { key: ".", ctrlKey: true }));
    window.dispatchEvent(new KeyboardEvent("keydown", { key: "." }));
    expect(toggle).toHaveBeenCalledTimes(2);

    hook.rerender({ on: false });
    window.dispatchEvent(new KeyboardEvent("keydown", { key: ".", metaKey: true }));
    expect(toggle).toHaveBeenCalledTimes(2);
  });
});
