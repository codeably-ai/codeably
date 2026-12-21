"use client";

import { Fragment, useState } from "react";
import type { PocTargetSetting } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { NumberField, SelectField, TextField, keep } from "./formFields";
import { PocArea, PocAreaLayout } from "./PocAreaLayout";
import { PocArgoFields } from "./PocArgoFields";
import { PocBuildFields } from "./PocBuildFields";
import { PocCheckButton, PocCheckResult } from "./PocCheckResult";
import { PocDatabaseFields } from "./PocDatabaseFields";
import { PocRegistryFields } from "./PocRegistryFields";
import { PocSecretsFields } from "./PocSecretsFields";
import { PocsFieldNotes } from "./PocsFieldNotes";
import type { PocsCatalog } from "./PocsSettingsForm";
import { pocSourceHost } from "./pocSourceHost";
import { POC_AREA_FIELDS, type PocTargetArea, type PocTargetAreaId } from "./pocTargetAreas";
import { SourceRepoPicker } from "./SourceRepoPicker";
import type { PocTargetChecks } from "./usePocTargetChecks";

// 2026-12-10-110b: one PoC target as its areas — the list with each area's state on the left, the open area on the right.
// Every field of the former flat list is in exactly one area (pocTargetAreas.POC_AREA_FIELDS names where a refused save's
// sentence goes); a sentence on a field no area names is shown above the list. The rarely used fields sit under More
// options.

export const DOMAIN_PLACEHOLDER = "{app}.poc.example.internal";

export function PocTargetFields({ target, index, catalog, enabled, saved, problems, areas, open, onOpen, checks, onChange, onRemove }: {
  target: PocTargetSetting; index: number; catalog: PocsCatalog; enabled: boolean; saved: boolean;
  problems: Record<string, string[]>; areas: PocTargetArea[]; open: PocTargetAreaId; onOpen: (id: PocTargetAreaId) => void;
  checks: PocTargetChecks; onChange: (patch: Partial<PocTargetSetting>) => void; onRemove: () => void;
}) {
  const t = useT();
  const id = `setting-pocs-target-${index}`;
  const placed = Object.values(POC_AREA_FIELDS).flat();
  const others = Object.entries(problems).filter(([field]) => !placed.includes(field)).flatMap(([, s]) => s);
  const answer = (kind: Parameters<PocTargetChecks["answer"]>[0]) => checks.answer(kind, index, target);
  const run = (kind: Parameters<PocTargetChecks["run"]>[0]) => () => checks.run(kind, index, target);
  const notesOf = (area: PocTargetAreaId, except: string[] = []) => POC_AREA_FIELDS[area]
    .filter((field) => !except.includes(field)).flatMap((field) => problems[field] ?? []);
  const host = pocSourceHost(target.sourceRepo, catalog.connections, catalog.repos);
  const gateway = { name: target.gateway?.name ?? null, namespace: target.gateway?.namespace ?? null, peer: target.gateway?.peer ?? null };

  const body = () => {
    switch (open) {
      case "repos":
        return (
          <PocArea title={t("config.pocs.area.repos")} help={t("config.pocs.area.repos.help")} testId={`${id}-repos`}
            moreOpen={["gitops_push_secret", "root", "deploy_root"].some((field) => (problems[field] ?? []).length > 0)}
            more={<>
              {/* 2026-12-01-d644b: the token the GitOps writes push with; the connection's token stays the read credential. */}
              <SelectField label={t("config.pocs.target.gitopsPushSecret")} info={t("config.pocs.target.gitopsPushSecret.info")}
                value={target.gitopsPushSecret ?? ""} options={catalog.secrets.map((s) => s.id)} placeholder={t("config.pocs.target.gitopsPushSecret.none")}
                testId={`${id}-gitops-push-secret`} help={t("config.pocs.target.gitopsPushSecret.help")}
                onChange={(v) => onChange({ gitopsPushSecret: v || null })} />
              <PocsFieldNotes testId={`${id}-gitops-push-secret`} problems={problems.gitops_push_secret} />
              <TextField label={t("config.pocs.target.root")} info={t("config.pocs.target.root.info")} value={target.root} mono testId={`${id}-root`}
                help={t("config.pocs.target.root.help")} onChange={(v) => onChange({ root: v })} />
              <TextField label={t("config.pocs.target.deployRoot")} info={t("config.pocs.target.deployRoot.info")} value={target.deployRoot} mono testId={`${id}-deploy-root`}
                help={t("config.pocs.target.deployRoot.help")} onChange={(v) => onChange({ deployRoot: v })} />
              <PocsFieldNotes testId={`${id}-roots`} problems={[...(problems.root ?? []), ...(problems.deploy_root ?? [])]} />
            </>}
            actions={
              <button type="button" className="pset-btn" data-testid={`${id}-remove`} onClick={onRemove}>{t("config.pocs.target.remove")}</button>
            }>
            <TextField label={t("config.pocs.target.name")} info={t("config.pocs.target.name.info")} value={target.name} mono testId={`${id}-name`}
              help={t("config.pocs.target.name.help")} onChange={(v) => onChange({ name: v })} />
            <PocsFieldNotes testId={`${id}-name`} missing={enabled && !target.name.trim()} problems={problems.name} />
            <SourceRepoPicker label={t("config.pocs.target.sourceRepo")} info={t("config.pocs.target.sourceRepo.info")} help={t("config.pocs.target.sourceRepo.help")}
              value={target.sourceRepo} repos={catalog.repos} connections={catalog.connections} testId={`${id}-source`}
              notes={<PocsFieldNotes testId={`${id}-source`} missing={enabled && !target.sourceRepo.trim()} problems={problems.source_repo} />}
              onChange={(v) => onChange({ sourceRepo: v })} />
            {/* 2026-12-01-ebf3a: the template and the PoCs' files may live in another repo, on another host. */}
            <SourceRepoPicker label={t("config.pocs.target.gitopsRepo")} info={t("config.pocs.target.gitopsRepo.info")} help={t("config.pocs.target.gitopsRepo.help")}
              value={target.gitopsRepo ?? ""} repos={catalog.repos} connections={catalog.connections} testId={`${id}-gitops`}
              notes={<PocsFieldNotes testId={`${id}-gitops`} problems={problems.gitops_repo} />}
              onChange={(v) => onChange({ gitopsRepo: v || null })} />
          </PocArea>
        );
      case "address":
        return (
          <PocArea title={t("config.pocs.area.address")} help={t("config.pocs.area.address.help")} testId={`${id}-address`}>
            <TextField label={t("config.pocs.target.domainPattern")} info={t("config.pocs.target.domainPattern.info")} value={target.domainPattern ?? ""} mono
              testId={`${id}-domain`} placeholder={DOMAIN_PLACEHOLDER} help={t("config.pocs.target.domainPattern.help")}
              onChange={(v) => onChange({ domainPattern: v || null })} />
            {/* 2026-12-01-ebf3c: the Gateway the starter's HTTPRoute attaches to; needed only when Install writes the starter. */}
            <TextField label={t("config.pocs.target.gatewayName")} info={t("config.pocs.target.gatewayName.info")} value={target.gateway?.name ?? ""} mono
              testId={`${id}-gateway-name`} help={t("config.pocs.target.gatewayName.help")}
              onChange={(v) => onChange({ gateway: { ...gateway, name: v.trim() || null } })} />
            <TextField label={t("config.pocs.target.gatewayNamespace")} info={t("config.pocs.target.gatewayNamespace.info")} value={target.gateway?.namespace ?? ""} mono
              testId={`${id}-gateway-namespace`} onChange={(v) => onChange({ gateway: { ...gateway, namespace: v.trim() || null } })} />
            {/* 2026-12-21-0b32: the namespace the guarded chart's NetworkPolicy admits. */}
            <TextField label={t("config.pocs.target.gatewayPeer")} info={t("config.pocs.target.gatewayPeer.info")} value={target.gateway?.peer ?? ""} mono
              testId={`${id}-gateway-peer`} placeholder={target.gateway?.namespace ?? ""} onChange={(v) => onChange({ gateway: { ...gateway, peer: v.trim() || null } })} />
            <PocsFieldNotes testId={`${id}-gateway`} problems={notesOf("address")} />
          </PocArea>
        );
      case "build":
        return (
          <PocArea title={t("config.pocs.area.build")} help={t("config.pocs.area.build.help")} testId={`${id}-build-area`}>
            <PocsFieldNotes testId={`${id}-registry`} problems={problems.registry} />
            <PocRegistryFields registry={target.registry} host={host} secrets={catalog.secrets} testId={`${id}-registry`}
              onChange={(registry) => onChange({ registry })} />
            <PocBuildFields target={target} host={host} testId={`${id}-build`} problems={problems.agent_pool}
              check={answer("build")} saved={saved} onCheck={run("build")} onChange={onChange} />
          </PocArea>
        );
      case "template":
        return (
          <PocArea title={t("config.pocs.template.title")} help={t("config.pocs.template.help")} testId={`${id}-template-area`}
            actions={<PocCheckButton label={t("config.pocs.template.check")} answer={answer("template")} testId={`${id}-template-check`} onRun={run("template")} />}>
            <TextField label={t("config.pocs.target.templatePath")} info={t("config.pocs.target.templatePath.info")} value={target.templatePath} mono
              testId={`${id}-template`} onChange={(v) => onChange({ templatePath: v })} />
            <PocsFieldNotes testId={`${id}-template`} problems={notesOf("template")} />
            <PocCheckResult answer={answer("template")} testId={`${id}-template-check`} />
          </PocArea>
        );
      case "argo":
        return (
          <>
            <PocsFieldNotes testId={`${id}-argo`} problems={notesOf("argo")} />
            <PocArgoFields target={target} catalog={catalog} testId={id} check={answer("argo")} template={answer("template")}
              onCheck={run("argo")} onCheckTemplate={run("template")} onChange={(argo) => onChange({ argo })} />
          </>
        );
      case "secrets":
        return (
          <>
            <PocsFieldNotes testId={`${id}-secrets`} problems={notesOf("secrets")} />
            <PocSecretsFields secrets={target.secrets} testId={`${id}-secrets`} onChange={(secrets) => onChange({ secrets })} />
          </>
        );
      case "database":
        return (
          <>
            <PocsFieldNotes testId={`${id}-database`} problems={notesOf("database")} />
            <PocDatabaseFields database={target.database} secrets={catalog.secrets} testId={id} check={answer("database")}
              onCheck={run("database")} onChange={(database) => onChange({ database })} />
          </>
        );
      case "lifetime":
        return (
          <PocArea title={t("config.pocs.area.lifetime")} help={t("config.pocs.area.lifetime.help")} testId={`${id}-lifetime-area`}>
            <NumberField label={t("config.pocs.target.lifetime")} info={t("config.pocs.target.lifetime.info")} value={target.lifetimeDays} testId={`${id}-lifetime`}
              onChange={(v) => onChange({ lifetimeDays: keep(v, target.lifetimeDays) })} />
            <ReminderDaysField value={target.reminderDays} testId={`${id}-reminders`} onChange={(v) => onChange({ reminderDays: v })} />
            <NumberField label={t("config.pocs.target.limit")} info={t("config.pocs.target.limit.info")} value={target.perPersonLimit} testId={`${id}-limit`}
              help={t("config.pocs.target.limit.help")} onChange={(v) => onChange({ perPersonLimit: keep(v, target.perPersonLimit) })} />
            <PocsFieldNotes testId={`${id}-lifetime`} problems={notesOf("lifetime")} />
          </PocArea>
        );
    }
  };

  return (
    <>
      <PocsFieldNotes testId={id} problems={others} />
      <PocAreaLayout label={t("config.pocs.areas.label")} items={areas} open={open} onOpen={(area) => onOpen(area as PocTargetAreaId)} testId={id}>
        <Fragment key={open}>{body()}</Fragment>
      </PocAreaLayout>
    </>
  );
}

// Typed as text so "14, " can be typed through; a part that is not a whole number is left out of the value.
function ReminderDaysField({ value, testId, onChange }: { value: number[]; testId: string; onChange: (v: number[]) => void }) {
  const t = useT();
  const [raw, setRaw] = useState(value.join(", "));
  return (
    <TextField label={t("config.pocs.target.reminders")} info={t("config.pocs.target.reminders.info")} value={raw} mono testId={testId}
      help={t("config.pocs.target.reminders.help")}
      onChange={(text) => {
        setRaw(text);
        onChange(text.split(",").map((part) => part.trim()).filter((part) => /^\d+$/.test(part)).map(Number));
      }} />
  );
}
