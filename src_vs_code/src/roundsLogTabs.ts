import { TEAM_TAB_BUTTON, TEAM_TAB_LABEL } from './teamServerTabPage';

const OWN = [
  { id: 'rounds', label: 'Rounds' },
  { id: 'conversations', label: 'Conversations' },
  { id: 'consultations', label: 'Consultations' },
  { id: 'questions', label: 'Questions' },
  { id: 'gates', label: 'Gates' },
  { id: 'usage', label: 'What each AI has used' },
  { id: 'spots', label: 'What it keeps missing' },
] as const;

/** The tabs of the rounds log, in their order: the page draws them from here, and the help must write about each (issue #1275). */
export const LOG_TABS = [...OWN, { id: 'team', label: TEAM_TAB_LABEL }] as const;

/** The buttons of the tabs; the first is open. */
export const LOG_TABS_HTML = OWN.map(({ id, label }, i) => `<button type="button" class="tab${i === 0 ? ' on' : ''}" data-tab="${id}">${label}</button>`).join('') + TEAM_TAB_BUTTON;
