import { act, render } from "@testing-library/react";
import { useState } from "react";
import { describe, expect, it } from "vitest";
import { useStickToBottom } from "../useStickToBottom";

// 2026-12-17-b7c1: the PoC chat's transcript opens at its end and follows new messages while the person reads the end.

function Transcript({ lines }: { lines: string[] }) {
  const ref = useStickToBottom<HTMLDivElement>();
  return <div ref={ref} data-testid="t">{lines.map((line) => <p key={line}>{line}</p>)}</div>;
}

/** jsdom lays nothing out: give the element a fixed viewport and a height that grows with its paragraphs. */
function sized(el: HTMLElement, viewport = 100) {
  Object.defineProperty(el, "clientHeight", { configurable: true, get: () => viewport });
  Object.defineProperty(el, "scrollHeight", { configurable: true, get: () => el.querySelectorAll("p").length * 50 });
}

let push: (line: string) => void = () => {};
function Harness({ first }: { first: string[] }) {
  const [lines, setLines] = useState(first);
  push = (line) => setLines((all) => [...all, line]);
  return <Transcript lines={lines} />;
}

describe("useStickToBottom", () => {
  it("follows new content while the end is in view", async () => {
    const { getByTestId } = render(<Harness first={["a", "b", "c"]} />);
    const el = getByTestId("t");
    sized(el);
    el.scrollTop = el.scrollHeight;
    el.dispatchEvent(new Event("scroll"));
    await act(async () => { push("d"); });
    expect(el.scrollTop).toBe(200);
  });

  it("lets go once the person scrolls up to read back", async () => {
    const { getByTestId } = render(<Harness first={["a", "b", "c", "d", "e"]} />);
    const el = getByTestId("t");
    sized(el);
    el.scrollTop = 0;
    el.dispatchEvent(new Event("scroll"));
    await act(async () => { push("f"); });
    expect(el.scrollTop).toBe(0);
  });
});
