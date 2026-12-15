import { act, renderHook } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import type { SpecDialogMock } from "@/types/spec-dialog";
import { useSketch } from "../useSketch";

// 2026-12-14-666ca: a version written while the conversation is open shows itself; those it already held wait.

const mock = (version: number): SpecDialogMock => ({ specId: "a", version, name: `a-mock-v${version}`, at: `2026-12-14T10:0${version}:00Z`, hasShot: true });

describe("useSketch", () => {
  it("HeldVersions_Wait_ANewOne_OpensOnIt_AnotherConversation_StartsOver", () => {
    const { result, rerender } = renderHook(({ c, m }) => useSketch(c, m), { initialProps: { c: "s-1" as string | null, m: [mock(1)] } });
    expect(result.current.shown).toBeNull();
    rerender({ c: "s-1", m: [mock(1)] });
    expect(result.current.shown).toBeNull();
    rerender({ c: "s-1", m: [mock(1), mock(2)] });
    expect(result.current.shown).toEqual({ specId: "a", version: 2 });
    rerender({ c: "s-2", m: [mock(1), mock(2), mock(3)] });
    expect(result.current.shown).toBeNull();
  });

  it("ShowAndClose", () => {
    const { result } = renderHook(() => useSketch("s-1", [mock(1)]));
    act(() => result.current.show({ specId: "a", version: 1 }));
    expect(result.current.shown).toEqual({ specId: "a", version: 1 });
    act(() => result.current.close());
    expect(result.current.shown).toBeNull();
  });
});
