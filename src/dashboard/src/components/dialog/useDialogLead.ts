import { useCallback, useState } from "react";
import { takeOverSpecDialog } from "@/lib/specDialogApi";
import type { SpecDialogView } from "@/types/spec-dialog";

/** 2026-12-11-470db: whether an agent leads the conversation over MCP, and Take over, which moves it to the page. */
export function useDialogLead(dialogId: string | null, view: SpecDialogView | null, refresh: () => Promise<void>) {
  const [taking, setTaking] = useState(false);
  const ledByAgent = view?.session?.ledBy === "agent";
  const takeOver = useCallback(async () => {
    if (!dialogId) return;
    setTaking(true);
    try {
      await takeOverSpecDialog(dialogId);
    } catch {
      // A refused take-over changes nothing; the read below shows who leads.
    } finally {
      await refresh();
      setTaking(false);
    }
  }, [dialogId, refresh]);
  return { ledByAgent, taking, takeOver };
}
