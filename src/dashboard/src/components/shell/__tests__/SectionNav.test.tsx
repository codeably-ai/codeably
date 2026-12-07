import { beforeEach, describe, expect, it } from "vitest";
import { fireEvent, render, screen } from "@testing-library/react";
import { SectionNav, SectionNavGroup } from "../SectionNav";
import { SectionNavItem } from "../SectionNavItem";
import { SECTION_NAV_COLLAPSED_KEY } from "@/hooks/useSidebarCollapsed";

// 2026-12-06-de1f: a settings area's section list folds to a rail of its icons, like the app sidebar; folded, an
// item's label is its accessible name and tooltip, and the choice is remembered per browser.

// This jsdom build ships no localStorage; a Map stands in for it, fresh per test.
function stubStorage(): void {
  const backing = new Map<string, string>();
  Object.defineProperty(window, "localStorage", {
    configurable: true,
    value: {
      getItem: (k: string) => backing.get(k) ?? null,
      setItem: (k: string, v: string) => void backing.set(k, v),
      removeItem: (k: string) => void backing.delete(k),
      clear: () => backing.clear(),
    },
  });
}

const show = () => render(
  <SectionNav label="Settings" testId="test-nav">
    <SectionNavItem label="Overview" href="/config/overview" icon="◫" active />
    <SectionNavGroup label="Catalog" />
    <SectionNavItem label="Projects" href="/config/projects" icon="◈" active={false} count={15} />
    <SectionNavItem label="Changes" href="/config/changes" icon="≡" active={false} count={2} hot />
  </SectionNav>,
);

beforeEach(() => {
  stubStorage();
});

describe("SectionNav", () => {
  it("SectionNav_Open_ShowsLabels_WithoutAriaLabels", () => {
    show();
    expect(screen.getByTestId("test-nav")).toHaveAttribute("data-collapsed", "false");
    expect(screen.getByTestId("test-nav-toggle")).toHaveAttribute("aria-label", "Collapse the section list");
    expect(screen.getByTestId("section-nav-item-Projects")).not.toHaveAttribute("aria-label");
    expect(screen.getByTestId("section-nav-item-Projects")).toHaveTextContent("Projects");
  });

  it("SectionNav_TheToggle_FoldsToIcons_LabelsBecomeNames_AndItIsRemembered", () => {
    const { unmount } = show();
    fireEvent.click(screen.getByTestId("test-nav-toggle"));
    const nav = screen.getByTestId("test-nav");
    expect(nav).toHaveAttribute("data-collapsed", "true");
    expect(nav).toHaveClass("collapsed");
    expect(screen.getByTestId("test-nav-toggle")).toHaveAttribute("aria-label", "Expand the section list");
    expect(screen.getByTestId("test-nav-toggle")).toHaveAttribute("aria-expanded", "false");
    const projects = screen.getByRole("link", { name: "Projects" });
    expect(projects).toHaveAttribute("title", "Projects");
    expect(projects.querySelector(".ni")).toHaveTextContent("◈");
    expect(screen.getByTestId("test-nav-back")).toHaveAttribute("aria-label", "Back to work");
    expect(window.localStorage.getItem(SECTION_NAV_COLLAPSED_KEY)).toBe("1");

    unmount();
    show();
    expect(screen.getByTestId("test-nav")).toHaveAttribute("data-collapsed", "true");
    fireEvent.click(screen.getByTestId("test-nav-toggle"));
    expect(screen.getByTestId("test-nav")).toHaveAttribute("data-collapsed", "false");
    expect(window.localStorage.getItem(SECTION_NAV_COLLAPSED_KEY)).toBe("0");
  });

  it("SectionNav_APlainItem_GetsItsInitialAsAnIconWhenFolded", () => {
    window.localStorage.setItem(SECTION_NAV_COLLAPSED_KEY, "1");
    render(
      <SectionNav label="PoC" testId="poc-nav">
        <SectionNavItem label="Status" href="/pocs/1" plain active />
      </SectionNav>,
    );
    expect(screen.getByRole("link", { name: "Status" }).querySelector(".ni")).toHaveTextContent("S");
  });
});
