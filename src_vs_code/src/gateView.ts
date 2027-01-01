/**
 * How the person likes a gate page (issue #1263): what its texts are when a gate opens, and how the screens of a drawing are
 * chosen. Two settings of the window; the server never hears of them. The words are the page's own (`shared/gate-kit/layout.js`,
 * the menu of `GatePage.cs`).
 */
export const GATE_VIEW_WORDS = {
  texts: ['hidden', 'narrow', 'wide'],
  screens: ['list', 'buttons'],
} as const;

export interface GateView {
  readonly texts: (typeof GATE_VIEW_WORDS.texts)[number];
  readonly screens: (typeof GATE_VIEW_WORDS.screens)[number];
}

/** The setting of each, under `coai.`; the first word is what it is until the person says otherwise. */
export const GATE_VIEW_SETTINGS = { texts: 'gateTexts', screens: 'gateScreens' } as const satisfies Readonly<Record<keyof GateView, string>>;

export const DEFAULT_GATE_VIEW: GateView = { texts: 'hidden', screens: 'list' };

/** The view that is kept; a value nobody knows is the default. */
export function gateViewFrom(read: (setting: string) => unknown): GateView {
  return {
    texts: GATE_VIEW_WORDS.texts.find((one) => one === read(GATE_VIEW_SETTINGS.texts)) ?? DEFAULT_GATE_VIEW.texts,
    screens: GATE_VIEW_WORDS.screens.find((one) => one === read(GATE_VIEW_SETTINGS.screens)) ?? DEFAULT_GATE_VIEW.screens,
  };
}

/** One choice in the gear menu, as the setting it is kept in. */
export interface GateViewChange {
  readonly setting: (typeof GATE_VIEW_SETTINGS)[keyof GateView];
  readonly value: string;
}

/** What a page's message asks to keep, or nothing when it holds any other word. */
export function gateViewChange(set: unknown, value: unknown): GateViewChange | undefined {
  const question = (Object.keys(GATE_VIEW_WORDS) as (keyof GateView)[]).find((one) => one === set);
  const word = question === undefined ? undefined : (GATE_VIEW_WORDS[question] as readonly string[]).find((one) => one === value);

  return question === undefined || word === undefined ? undefined : { setting: GATE_VIEW_SETTINGS[question], value: word };
}
