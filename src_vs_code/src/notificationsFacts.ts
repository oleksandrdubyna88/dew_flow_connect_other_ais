import { escapeHtml } from './escapeHtml';
import type { NoticeFinding } from './notifications';
import { SECRET_FINDING_CODES, type Grouped } from './notificationsRead';

/**
 * What a row of the notifications page says beyond its title (v2 epoch 4 E4 s4 t2, t3): the findings of a secret notice, and the facts of the notice `coder-tool-unknown`.
 *
 * <p>Pure markup, and every value is escaped — a finding's context, a vendor, a model name and a tool name came out of a ledger written by another process, and the names of a tool come out of the output of a
 * program. <b>No row here has an action</b>: no button, no link; a finding stops nothing and a refused coder is looked at by a person. <b>Nothing is guessed:</b> a fact is shown only when the notice's own words
 * hold it in the form the server writes them, else the row says that the facts could not be read.</p>
 */

/** What is said of a secret notice that has no `findings` field: it comes from a server that gave no line context. */
export const NO_LINE_CONTEXT = 'This server gives no line context.';

/** The code of the notice a refused coder writes. */
export const TOOL_UNKNOWN_CODE = 'coder-tool-unknown';

/** What is said of a notice of the tool code whose detail is not in the form the server writes. */
export const FACTS_NOT_READ = 'The facts of this notice could not be read from its detail.';

const lineSaid = (line: number): string => (line === 0 ? 'the output as a whole' : `line ${line}`);

function findingHtml(finding: NoticeFinding): string {
  const head = `${escapeHtml(finding.class)}, ${lineSaid(finding.line)}: `;
  const tail = finding.context === undefined ? escapeHtml(finding.note ?? 'no context') : `<code>${escapeHtml(finding.context)}</code>`;

  return `<li>${head}${tail}</li>`;
}

/** The findings of a secret notice, one line each — the class, the line and the context the server made — or the sentence for a notice that has none. */
export function findingsHtml(row: Grouped): string {
  return row.findings === undefined
    ? `<p class="facts">${escapeHtml(NO_LINE_CONTEXT)}</p>`
    : `<ul class="facts findings">${row.findings.map(findingHtml).join('')}</ul>`;
}

/** The form of the detail of `coder-tool-unknown` (`RoleJobNotices.CoderToolUnknown`): the vendor, the two model names, the CLI release, then the reason's own sentence. */
const DETAIL = /^Vendor (.+?); model as asked (.+?), as resolved (.+?); installed CLI release (.+?); (.+)$/su;
const NAMES = /^tool names outside the known set of 11: (.+?)\. The coder (?:was|ran)\b/su;
const NOT_WHOLE = 'the list of tools the CLI printed';
const NOT_READ = '(not read)';

interface Facts {
  readonly vendor: string;
  readonly asked: string;
  readonly resolved: string;
  readonly cli: string;
  readonly reason: string;
  readonly tools: string;
}

/** The facts the words of a notice hold, or `undefined` when they are not in the form the server writes. */
export function factsOf(detail: string): Facts | undefined {
  const found = DETAIL.exec(detail);
  if (found === null) {
    return undefined;
  }
  // every group of the pattern is required, so each of the five is there
  const [vendor, asked, resolved, cli, rest] = found.slice(1) as [string, string, string, string, string];
  const reading = readingOf(rest);

  return reading === undefined ? undefined : { vendor, asked, resolved, cli: cli === NOT_READ ? 'not read' : cli, ...reading };
}

/** The reason and the tools the sentence after the CLI release holds: the names the server shows, or that the inventory was not read whole and no name is shown. */
function readingOf(rest: string): Pick<Facts, 'reason' | 'tools'> | undefined {
  const names = NAMES.exec(rest)?.[1];
  if (names !== undefined) {
    return { reason: 'a tool outside the known set', tools: names };
  }

  return rest.startsWith(NOT_WHOLE) ? { reason: 'the tool inventory could not be read whole', tools: 'no name is shown' } : undefined;
}

const fact = (name: string, value: string): string => `<li><span class="fact-name">${escapeHtml(name)}:</span> ${escapeHtml(value)}</li>`;

/** The job of a notice of the tool code: its subject is `<job>/<vendor>-<model as asked>`. */
const jobOf = (subject: string): string => subject.split('/')[0] ?? subject;

/** The facts of a refused coder, labelled; or the sentence that they could not be read. */
export function toolFactsHtml(row: Grouped): string {
  const facts = factsOf(row.detail ?? '');
  if (facts === undefined) {
    return `<p class="facts">${escapeHtml(FACTS_NOT_READ)}</p>`;
  }

  return `<ul class="facts">${[
    fact('Job', jobOf(row.subject)), fact('Vendor', facts.vendor), fact('Model as asked', facts.asked), fact('Model as resolved', facts.resolved),
    fact('Installed CLI version', facts.cli), fact('Reason', facts.reason), fact('Tools', facts.tools),
  ].join('')}</ul>`;
}

/** What goes under the title of a row: the findings of a secret notice, the facts of a refused coder, nothing for any other row. */
export function extrasHtml(row: Grouped): string {
  if (SECRET_FINDING_CODES.includes(row.code)) {
    return findingsHtml(row);
  }

  return row.code === TOOL_UNKNOWN_CODE ? toolFactsHtml(row) : '';
}
