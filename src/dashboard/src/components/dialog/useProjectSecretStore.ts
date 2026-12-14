"use client";

import { useMemo } from "react";
import { putProjectSecrets } from "@/lib/configApi";
import { useLacksPermission } from "@/hooks/useLacksPermission";
import type { ComposerSecretStore } from "./SecretShapeNotice";

/** 2026-12-14-666ce: a caught secret on a project's surface goes to the project's secrets (the project-secrets run, 9f35a),
 *  for a caller holding secrets.write there; none before a project is known. */
export function useProjectSecretStore(project: string | null | undefined): ComposerSecretStore | undefined {
  const lacks = useLacksPermission("secrets.write", project || undefined);
  return useMemo(() => (project
    ? { owner: project, mayStore: !lacks, store: (name: string, value: string) => putProjectSecrets(project, { set: [{ name, value }] }) }
    : undefined), [project, lacks]);
}
