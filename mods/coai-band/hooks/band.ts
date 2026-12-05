// The view of the coai band (E3 s2 t2): which rows the checked data and the one fault make, in order. Pure; register.tsx draws them.
import type { BandData, Fault } from '../types'
import { consultationLine, failureTitle, phraseLabel } from './coai'

/** One button of the phrase row: `text` is the exact original text of the phrase, `label` only what the button says. */
export type PhraseButton = { key: string; label: string; text: string }

export type BandRow =
  | { kind: 'fault'; line: string }
  | { kind: 'phrases'; buttons: PhraseButton[] }
  | { kind: 'consultation'; key: string; line: string }
  | { kind: 'failure'; key: string; line: string }
  | { kind: 'more'; line: string }

/** The most rows of the band when the surface gives no `maxRows`. */
export const DEFAULT_ROWS = 8

/**
 * The rows, in order: the fault line, the phrase row (one line of buttons), one row for each open failure, one row for each running
 * consultation (a failure before a consultation, so a long list of consultations never hides a failure). At most `maxRows` rows (a band is a strip: it leaves the prompt its room); what does not fit is one dim `+N more`.
 * Nothing at all when there is no fault and the three lists are empty.
 */
export function bandRows(data: BandData | null, fault: Fault | null, maxRows: number = DEFAULT_ROWS): BandRow[] {
  const rows: BandRow[] = []
  if (fault !== null) rows.push({ kind: 'fault', line: fault.line })
  if (data !== null) {
    if (data.phrases.length > 0) {
      rows.push({ kind: 'phrases', buttons: data.phrases.map((p, i) => ({ key: `phrase-${i}`, label: phraseLabel(p.text), text: p.text })) })
    }
    data.failures.forEach((f, i) => rows.push({ kind: 'failure', key: `failure-${i}`, line: failureTitle(f) }))
    data.consultations.forEach((c, i) => rows.push({ kind: 'consultation', key: `consultation-${i}`, line: consultationLine(c) }))
  }
  const room = Math.max(2, Math.floor(maxRows))
  if (rows.length <= room) return rows
  const hidden = rows.length - (room - 1)
  return [...rows.slice(0, room - 1), { kind: 'more', line: `+${hidden} more` }]
}
