/*
 * How one changed control of the panel is routed to where it is kept (`settingRoute`). Moved out of `settingsShape.ts`
 * when the dropdown's `control` joined it and that file passed 800 lines; `settingsShape` re-exports
 * all of it, so no importer changed.
 */

/**
 * Where one changed control is kept: a plain setting, one vendor's property, or one role's entry in
 * a role-keyed record.
 *
 * <p>Three kinds because there ARE three, and the panel used to have two slots for them. `rounds`
 * and `thresholds` are records keyed by role, and their inputs travelled in the vendor slot — so the
 * provider looked for a vendor called `Architecture`, found none, and wrote nothing. The number
 * reverted on the next repaint and the prompt pickers never changed count.</p>
 */
/**
 * <p>A FOURTH kind arrived with the consultant, and for the same reason the third did: its controls
 * are keyed by CALLER — which agent is stuck — and travelling in the vendor slot would have the
 * provider hunt for a vendor called `claude` when the row means "what Claude Code asks", and
 * sometimes find one.</p>
 */
export type SettingWrite = (
  | { readonly kind: 'plain'; readonly key: string; readonly value: unknown }
  | { readonly kind: 'vendor'; readonly key: string; readonly value: unknown; readonly vendor: string }
  | { readonly kind: 'role'; readonly key: string; readonly value: unknown; readonly role: string }
  // `position`: which of the caller's consultants a control is about (0 is the first) — only the several-consultants pickers carry one.
  | { readonly kind: 'caller'; readonly key: string; readonly value: unknown; readonly caller: string; readonly position?: number }
) & { readonly control?: ControlKind };

/** The kind of control a write came from, where the host needs it: only a dropdown says so. */
export type ControlKind = 'select';

/** What the webview said it changed. A message with no key changes nothing. */
export interface SettingMessage {
  readonly key: string | undefined;
  readonly value: unknown;
  readonly vendor?: string | undefined;
  readonly role?: string | undefined;
  readonly caller?: string | undefined;
  /** The place of a caller's consultant a picker is about — a whole number, absent for every other control. */
  readonly position?: number | undefined;
  /** `select` when a dropdown changed — absent for every other control. */
  readonly control?: ControlKind | undefined;
}

/**
 * The write the page ASKED for, rebuilt from the raw webview message — every routing field it may
 * carry, and nothing else.
 *
 * <p>Its own function because this step is where a routing field can be lost with every test green:
 * the page sent it and `settingWrite` would have routed it, and the one line between them rebuilt the
 * message from a hand-written list of four fields. (Issue #117's code review.)</p>
 */
export function settingMessageFrom(m: {
  readonly key?: string | undefined;
  readonly value?: unknown;
  readonly vendor?: string | undefined;
  readonly role?: string | undefined;
  readonly caller?: string | undefined;
  readonly position?: unknown;
  readonly control?: unknown;
}): SettingMessage {
  const position = placeOf(m.position);

  return {
    key: m.key, value: m.value, vendor: m.vendor, role: m.role, caller: m.caller,
    // Only a whole number crosses, and only when the page sent one: a dataset value is a string, a JSON number a number.
    ...(position === undefined ? {} : { position }),
    // Only the literal crosses — the page is the only sender, and a value it never sends is not believed.
    ...(m.control === 'select' ? { control: 'select' as const } : {}),
  };
}

/** A place the page named — a whole number, written as a number or as the digits of a data attribute — or nothing. */
function placeOf(position: unknown): number | undefined {
  const text = typeof position === 'number' ? String(position) : position;

  return typeof text === 'string' && /^\d+$/u.test(text) ? Number(text) : undefined;
}

/**
 * Route one changed control. Pure: the `vscode` call it leads to is the provider's business, and
 * this is the part that was wrong.
 */
export function settingWrite(message: SettingMessage): SettingWrite | undefined {
  const write = routed(message);

  // Carried on EVERY kind, because a dropdown sits in a vendor row and a consultant row
  // as well as among the plain settings — and a refusal is snapped back by the control, not the kind.
  return write === undefined || message.control !== 'select' ? write : { ...write, control: 'select' };
}

function routed(message: SettingMessage): SettingWrite | undefined {
  const { key, value } = message;
  if (!named(key)) {
    return undefined;
  }
  return keyedBy(message, key, value);
}

/** A caller's write: the place of the consultant it is about rides along only when the page named one. */
function callerWrite(key: string, value: unknown, caller: string, position: number | undefined): SettingWrite {
  return { kind: 'caller', key, value, caller, ...(position === undefined ? {} : { position }) };
}

/** The row a control belongs to — a caller, a role or a vendor, in that order — or none, a plain setting. */
function keyedBy(message: SettingMessage, key: string, value: unknown): SettingWrite {
  if (named(message.caller)) {
    return callerWrite(key, value, message.caller, message.position);
  }
  if (named(message.role)) {
    return { kind: 'role', key, value, role: message.role };
  }

  return named(message.vendor) ? { kind: 'vendor', key, value, vendor: message.vendor } : { kind: 'plain', key, value };
}

/** A routing field that is really set: present and not empty. */
function named(field: string | undefined): field is string {
  return field !== undefined && field.length > 0;
}
