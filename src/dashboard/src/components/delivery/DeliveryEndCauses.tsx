import type { DeliveryEndCause, DeliveryOutcome } from "@/lib/deliveryApi";
import { useT } from "@/hooks/useT";
import { causeHelp, causeLabel, causeOutcome } from "@/lib/delivery/deliveryFormat";

// 2026-10-25-0099c: why the period's attempts ended, most frequent first, each bar in its outcome's colour.
// 2026-12-14-666cf: each in plain words, and a click selects its outcome in the Outcome chips (a second click clears it).

export function DeliveryEndCauses({ causes, outcomes, onOutcome }: {
  causes: DeliveryEndCause[]; outcomes: readonly string[]; onOutcome: (outcomes: DeliveryOutcome[]) => void;
}) {
  const t = useT();
  const max = Math.max(1, ...causes.map((c) => c.count));
  return (
    <section className="panel" aria-labelledby="delivery-why" data-testid="delivery-why">
      <div className="panel-head">
        <h2 id="delivery-why">{t("delivery.causes.title")}</h2>
        <span className="sub">{t("delivery.causes.sub")}</span>
      </div>
      {causes.length === 0 ? (
        <p className="sub">{t("delivery.causes.empty")}</p>
      ) : (
        <div className="hbars">
          {causes.map((c) => {
            const outcome = causeOutcome(c.cause);
            const on = outcomes.length === 1 && outcomes[0] === outcome;
            const help = causeHelp(t, c.cause);
            return (
              <button type="button" className="hbar" key={c.cause} aria-pressed={on} data-testid={`delivery-cause-${c.cause}`}
                onClick={() => onOutcome(on ? [] : [outcome])}>
                <span className="why">{causeLabel(t, c.cause)}{help && <small>{help}</small>}</span>
                <span className="track">
                  <span className={`fill ${outcome}`} style={{ width: `${(c.count / max) * 100}%` }} />
                </span>
                <span className="n">{c.count}</span>
              </button>
            );
          })}
        </div>
      )}
    </section>
  );
}
