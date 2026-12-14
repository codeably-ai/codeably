import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { KPIS } from "@/lib/delivery/deliveryFormat";
import { translator } from "@/lib/i18n/translate";
import { DeliveryKpis } from "../DeliveryKpis";
import { figures } from "./deliveryFixtures";

// 2026-12-14-666cf: each figure's "?" says how it is counted; German words every definition.

describe("DeliveryKpis", () => {
  it("EachQuestionMark_ShowsItsDefinition_ASecondClickClosesIt", () => {
    render(<DeliveryKpis current={figures()} previous={figures()} slots={[]} period="week" truncated={false} />);
    const en = translator("en");

    for (const kpi of KPIS) {
      fireEvent.click(screen.getByTestId(`delivery-kpi-help-${kpi.id}`));
      expect(screen.getByTestId("delivery-kpi-note")).toHaveTextContent(en(kpi.help));
      expect(screen.getByTestId(`delivery-kpi-help-${kpi.id}`)).toHaveAttribute("aria-expanded", "true");
    }
    fireEvent.click(screen.getByTestId(`delivery-kpi-help-${KPIS[KPIS.length - 1].id}`));

    expect(screen.queryByTestId("delivery-kpi-note")).not.toBeInTheDocument();
  });

  it("German_HasEveryDefinition", () => {
    const [en, de] = [translator("en"), translator("de")];

    for (const kpi of KPIS) {
      expect(de(kpi.help)).not.toBe("");
      expect(de(kpi.help), kpi.id).not.toBe(en(kpi.help));
    }
  });
});
