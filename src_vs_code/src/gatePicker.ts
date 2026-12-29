/**
 * Who chooses at the design gate and the architecture gate (issue #1174, plan section 4): the words this extension writes
 * and the server reads. `shared/gate-picker-vectors.json` holds the same words, and a test on each side reads it.
 */

/** "Wait for me" (`person`, the default) or "Let the models pick" (`models`). */
export type GatePicker = 'person' | 'models';

export const GATE_PICKERS: readonly GatePicker[] = ['person', 'models'];

/** The server keys, per gate. */
export const GATE_PICKER_KEYS = {
  design: 'COAI_DESIGN_GATE_PICKER',
  architecture: 'COAI_ARCHITECTURE_GATE_PICKER',
} as const;

/** Any value that is not a known word is the default, as on the server. */
export function gatePickerOf(value: unknown): GatePicker {
  return value === 'models' ? 'models' : 'person';
}
