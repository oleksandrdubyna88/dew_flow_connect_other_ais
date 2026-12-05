// The type contract of the coai band: what `coai-mcp --band-json` answers (after the mod has checked it) and what the band keeps in `$.state`.

/** One phrase: its id and the exact text the person wrote (new lines and tabs included). */
export type Phrase = { id: string; text: string }

/** One consultation that runs now: a `cons` (status asking or open) or a `consask` (status consulting). */
export type Consultation = { id: string; kind: 'cons' | 'consask'; status: string; repo: string; branch: string; vendor: string; model: string }

/** One open failure of the server (class failure, the last day). Every field is a string, empty when the server sent none. */
export type Failure = { utc: string; code: string; title: string; detail: string; cure: string }

/** The three lists of `--band-json`, checked: a field of the wrong type is an empty string, a list of the wrong type is empty. */
export type BandData = { phrases: readonly Phrase[]; consultations: readonly Consultation[]; failures: readonly Failure[] }

/** Why the last call gave no band: `old` exit 64, `missing` no program, `timeout`, `failed` another exit, `unreadable` an answer that is not the band, `unset` no path in the mod config. */
export type FaultKind = 'old' | 'missing' | 'timeout' | 'failed' | 'unreadable' | 'unset'

/** The one short line of a fault, already clean. */
export type Fault = { kind: FaultKind; line: string }

declare module 'claude-code' {
  interface PluginState {
    'coai-band': { data: BandData | null; fault: Fault | null }
  }
}
