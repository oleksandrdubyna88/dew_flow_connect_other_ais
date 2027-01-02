/**
 * What a page does not know yet, by the name of the part (issue #1291): still being read, or asked and not answered. A part that is not named is known, and no
 * map at all means that everything is, which is what every caller that builds a state by hand means.
 */
export type Parts = Readonly<Record<string, 'reading' | 'failed'>>;

interface WithParts {
  readonly parts?: Parts | undefined;
}

export const isReading = (state: WithParts, part: string): boolean => state.parts?.[part] === 'reading';

export const isKnown = (state: WithParts, part: string): boolean => state.parts?.[part] === undefined;

const SIDEBAR: readonly string[] = ['bugz', 'features'];

/** Everything the sidebar's own cards wait for has answered, or will not. */
export const sidebarFilled = ({ parts = {} }: WithParts): boolean => !Object.entries(parts).some(([part, how]) => how === 'reading' && (SIDEBAR.includes(part) || part.startsWith('engine:')));

/** The line that stands in the place of a part nobody knows yet, or '' when it is known. */
export function notKnownLine(state: WithParts, part: string, failed: string): string {
  const how = state.parts?.[part];
  if (how === undefined) {
    return '';
  }

  return `<p class="hint" role="status">${how === 'reading' ? 'Reading…' : failed}</p>`;
}
