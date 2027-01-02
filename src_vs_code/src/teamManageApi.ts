import { ask, type CliChange, type CliOperation, type ServerResult } from './teamServerApi';
import { canonicalTeamServerUrl } from './teamServers';

/**
 * The requests that change a Team server: the models a vendor offers, and the version of a CLI (issue #1292). No `vscode`, like `teamServerApi.ts`, whose
 * {@link ask} gives them the same limits: https, a deadline, and an answer in place of an exception.
 */

/** One vendor's list as the server holds it, and the revision the next save must carry. */
export interface ModelList {
  readonly models: readonly string[];
  readonly modelsRevision: string;
}

export interface ModelSave {
  readonly vendor: string;
  /** In order: the first is the default. */
  readonly models: readonly string[];
  /** The revision the person was looking at. */
  readonly revision: string;
}

export function saveModels(url: string, token: string, save: ModelSave, fetchImpl?: typeof fetch): Promise<ServerResult<ModelList>> {
  const { vendor, ...body } = save;

  return ask<ModelList>(canonicalTeamServerUrl(url), `api/vendors/${encodeURIComponent(vendor)}/models`, { method: 'PUT', token, body, fetchImpl });
}

export function changeCli(url: string, token: string, runtime: string, change: CliChange, fetchImpl?: typeof fetch): Promise<ServerResult<CliOperation>> {
  return ask<CliOperation>(canonicalTeamServerUrl(url), `api/clis/${encodeURIComponent(runtime)}/${change}`, { method: 'POST', token, fetchImpl });
}

const fieldsOf = (value: unknown): Record<string, unknown> => (typeof value === 'object' && value !== null ? value as Record<string, unknown> : {});

/** The list that a refused save met on the server. Undefined when the refusal is about something else, a broken file included. */
export function listThatMoved(body: unknown): ModelList | undefined {
  const fields = fieldsOf(body);

  return fields['reason'] === 'stale_revision' && isList(fields) ? { models: fields.models, modelsRevision: fields.modelsRevision } : undefined;
}

const isList = (fields: Record<string, unknown>): fields is Record<string, unknown> & ModelList =>
  Array.isArray(fields['models']) && fields['models'].every((one) => typeof one === 'string') && typeof fields['modelsRevision'] === 'string';

/** The save was refused because `vendors.json` is broken on the server, which goes on with the last list it could read. */
export const isFileBroken = (body: unknown): boolean => fieldsOf(body)['reason'] === 'file_invalid';

/** The change that was already running when another one was asked for. */
export function runningInstead(body: unknown): CliOperation | undefined {
  const running = fieldsOf(body)['running'];

  return typeof fieldsOf(running)['id'] === 'string' ? running as CliOperation : undefined;
}
