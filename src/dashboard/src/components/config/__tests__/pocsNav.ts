import { fireEvent, screen } from "@testing-library/react";

// 2026-12-10-110b: the PoCs form opens one area at a time — a target's areas in the Targets tab, the rest in the Chat a
// PoC and Limits and defaults tabs. These open one the way a person does.

export function openTargetArea(area: string, index = 0): void {
  fireEvent.click(screen.getByTestId(`setting-pocs-target-${index}-nav-${area}`));
}

export function openPocsArea(tab: "chat" | "limits", area: string): void {
  fireEvent.click(screen.getByTestId(`setting-pocs-tab-${tab}`));
  fireEvent.click(screen.getByTestId(`setting-pocs-nav-${area}`));
}
