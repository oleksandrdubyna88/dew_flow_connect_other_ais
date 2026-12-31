/**
 * The language of the gate texts (issue #1248): what this extension writes and the server reads. `shared/gate-language-vectors.json`
 * holds the same key, codes and readings, and a test on each side reads it.
 */
export const GATE_LANGUAGES = ['en', 'ru', 'uk', 'de', 'es'] as const;
export type GateLanguage = (typeof GATE_LANGUAGES)[number];

/** The server key. */
export const GATE_LANGUAGE_KEY = 'COAI_GATE_LANGUAGE';

/** The code a value means, case and spaces ignored; anything that is not a known code is English, as on the server. */
export function gateLanguageOf(value: unknown): GateLanguage {
  const word = typeof value === 'string' ? value.trim().toLowerCase() : '';

  return GATE_LANGUAGES.find((one) => one === word) ?? 'en';
}
