import { escapeHtml } from './escapeHtml';

/**
 * Settings › Setup › Role models (issue #1163, owner 2026-12-29): coai's own role table — which model each job that coai itself starts
 * (`start_role`, `start_work`) runs, in the order it tries them — read-only, and beside it what each AI app has built in, so a person can
 * set their main AI's own helpers in that app instead. coai no longer sends this table to the main AI.
 *
 * <p>The table is `coai-mcp --roles --format json`, read by the host; this module only reads its answer and draws it. Pure.</p>
 *
 * <p>The vendor texts come ONLY from the research of 2026-12-29 (fetched that day): https://code.claude.com/docs/en/sub-agents ,
 * https://code.claude.com/docs/en/model-config , https://www.claude.com/blog/claude-model-and-effort-level-in-claude-code ,
 * https://learn.chatgpt.com/docs/agent-configuration/subagents , https://learn.chatgpt.com/docs/models ,
 * https://developers.openai.com/codex/guides/agents-md , https://antigravity.google/docs/subagents/?tab=cli ,
 * https://antigravity.google/docs/models , https://geminicli.com/docs/cli/model-routing/ . Check them again before changing a line.</p>
 */

/** The server's mode that answers the table. */
export const ROLES_ARGS: readonly string[] = ['--roles', '--format', 'json'];

/** The day the vendor texts were checked against the vendors' own pages. */
export const CHECKED_ON = '2026-12-29';

/** One role and its models, in the order coai's job tries them. */
export interface RoleModelsRow {
  readonly role: string;
  /** `vendor/model`, first to last. */
  readonly models: readonly string[];
}

/** What the host read: the table, or why there is none. */
export type RoleModelsRead =
  | { readonly kind: 'table'; readonly rows: readonly RoleModelsRow[]; readonly bands: readonly string[]; readonly unrecognised: readonly string[] }
  | { readonly kind: 'none'; readonly why: string };

const isObject = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null && !Array.isArray(value);
const text = (value: unknown): string => (typeof value === 'string' ? value : '');
const isNumber = (value: unknown): value is number => typeof value === 'number';

function modelOf(entry: unknown): string {
  return isObject(entry) && text(entry['model']).length > 0 ? `${text(entry['vendor'])}/${text(entry['model'])}` : '';
}

function rowsOf(roles: Record<string, unknown>): readonly RoleModelsRow[] {
  return Object.entries(roles).map(([role, value]) => ({
    role,
    models: (isObject(value) && Array.isArray(value['models']) ? value['models'] : []).map(modelOf).filter((one) => one.length > 0),
  }));
}

/** A band whose bounds are numbers, as `min–max: vendor/model`; any other shape is left out. */
function bandOf(band: Record<string, unknown>): string {
  const [min, max] = [band['min'], band['max']];

  return isNumber(min) && isNumber(max) ? `${min}–${max}: ${modelOf(band)}` : '';
}

function bandsOf(bands: unknown): readonly string[] {
  return (Array.isArray(bands) ? bands : []).filter(isObject).map(bandOf).filter((one) => one.length > 0);
}

/** The server's sentences for settings it could not read (their defaults stand). */
function unrecognisedOf(problems: unknown): readonly string[] {
  return (Array.isArray(problems) ? problems : []).filter(isObject).map((problem) => text(problem['sentence'])).filter((one) => one.length > 0);
}

/**
 * The answer of the server's `--roles --format json`, read. Exit 64 is a server from before the mode; anything that is not the object says so.
 */
export function readRoleModels(code: number, output: string): RoleModelsRead {
  const answer = code === 0 ? answerOf(output) : undefined;

  return answer === undefined
    ? { kind: 'none', why: whyNone(code) }
    : { kind: 'table', rows: rowsOf(answer.roles), bands: bandsOf(answer['complexityBands']), unrecognised: unrecognisedOf(answer['unrecognised']) };
}

/** The server's object with its `roles`, or `undefined` when the text is not that object. */
function answerOf(output: string): (Record<string, unknown> & { readonly roles: Record<string, unknown> }) | undefined {
  const parsed = parsedJson(output);

  return isObject(parsed) && isObject(parsed['roles']) ? { ...parsed, roles: parsed['roles'] } : undefined;
}

function parsedJson(output: string): unknown {
  try {
    return JSON.parse(output);
  } catch {
    return undefined;
  }
}

/** Exit 64 is a server from before the mode. */
const whyNone = (code: number): string =>
  (code === 64 ? 'The installed server is too old to show this table: update the server.' : `The server did not answer the table (exit ${code}).`);

/** The settings the server could not read, each in its own sentence: the table below shows the default for them. */
function unrecognisedHtml(sentences: readonly string[]): string {
  return sentences.length === 0 ? '' : `<p class="hint" data-role-settings-unread>Not used (the default stands): ${sentences.map(escapeHtml).join(' ')}</p>`;
}

function tableHtml(read: RoleModelsRead | undefined): string {
  if (read === undefined) {
    return '<p class="hint">Reading the table…</p>';
  }
  if (read.kind === 'none') {
    return `<p class="hint">${escapeHtml(read.why)}</p>`;
  }
  const rows = read.rows.map((row) => `<tr><th scope="row">${escapeHtml(row.role)}</th><td>${row.models.length === 0 ? '<span class="hint">no model set</span>' : row.models.map((one) => `<code>${escapeHtml(one)}</code>`).join(' → ')}</td></tr>`).join('');
  const bands = read.bands.length === 0 ? '' : `<p class="hint">Coder by task complexity: ${read.bands.map(escapeHtml).join('; ')}.</p>`;

  return `${unrecognisedHtml(read.unrecognised)}<table class="map" data-role-models><thead><tr><th scope="col">Role</th><th scope="col">Models, in the order coai tries them</th></tr></thead><tbody>${rows}</tbody></table>${bands}`;
}

/** One built-in role of a vendor: its name, what it is, when to use it, and what is special about it. */
interface VendorRole {
  readonly name: string;
  readonly what: string;
  readonly useFor: string;
  readonly traits: string;
}

interface VendorSection {
  readonly id: string;
  readonly title: string;
  readonly roles: readonly VendorRole[];
  /** Short lines that are true for every role of this vendor. */
  readonly notes: readonly string[];
}

const CLAUDE: VendorSection = {
  id: 'claude',
  title: 'Claude Code (Anthropic)',
  roles: [
    { name: 'Explore', what: 'Searches and reads the code.', useFor: 'Finding where something is before a change.', traits: 'Read-only: it cannot change files. Uses the main model (Opus on a subscription or the Console); you can give it a smaller model such as haiku in an agent file.' },
    { name: 'Plan', what: 'Prepares a plan before changes are made.', useFor: 'Thinking a change through first.', traits: 'Uses the main model.' },
    { name: 'general-purpose', what: 'A helper for a whole task with several steps.', useFor: 'A part of the work you can hand off and check later.', traits: 'Uses the main model.' },
    { name: 'Your own agents', what: 'Files in .claude/agents/*.md.', useFor: 'A job you give often, with its own instructions.', traits: 'Set model: (sonnet, opus, haiku, fable, a full id, or inherit) and effort: (low to max) in the file.' },
  ],
  notes: [
    'Every subagent starts with an empty context: it sees only the prompt it is given, not your conversation. Write everything it needs into that prompt.',
    'Model order: the model named in the call, then model: in the agent file, then CLAUDE_CODE_SUBAGENT_MODEL, then the main model. CLAUDE_CODE_SUBAGENT_MODEL_FORCE=1 forces one model on all of them.',
    'Other built-in agents: claude (catch-all), statusline-setup (Sonnet), claude-code-guide (Haiku), web-fetch (Haiku). A fork uses the main model.',
    'Anthropic\'s advice: Opus for most coding, Sonnet for lighter well-scoped tasks, Haiku for simple tasks, Fable for the hardest and longest tasks; keep the default effort for most work.',
    'If a model is down: fallbackModel (up to three models). opusplan uses Opus while planning and Sonnet for the work.',
  ],
};

const CODEX: VendorSection = {
  id: 'codex',
  title: 'Codex (OpenAI GPT)',
  roles: [
    { name: 'default', what: 'The general agent.', useFor: 'Anything no other agent fits.', traits: 'The docs do not say which model it uses.' },
    { name: 'worker', what: 'Writes code and fixes.', useFor: 'Making a change.', traits: 'The docs do not say which model it uses.' },
    { name: 'explorer', what: 'Reads a lot of code.', useFor: 'Finding out how the code works.', traits: 'The docs do not say which model it uses.' },
    { name: 'Your own agents', what: 'One TOML file each in .codex/agents/ or ~/.codex/agents/.', useFor: 'A job you give often, with its own instructions.', traits: 'Needs name, description and developer_instructions; model and model_reasoning_effort are optional.' },
  ],
  notes: [
    'Codex starts a subagent only when you ask for one, or when AGENTS.md or a skill tells it to. It does not hand work off on its own.',
    'A subagent uses the main agent\'s model and effort, unless the call names one or agents.default_subagent_model is set.',
    'OpenAI\'s advice: Sol for everyday work ("start with Sol"), Luna for fast, narrow, repeated work, Astra for hard investigations across services. Terra is for writing, pictures and computer use, not for coding.',
  ],
};

const AGY: VendorSection = {
  id: 'agy',
  title: 'Antigravity (agy, Google)',
  roles: [
    { name: 'Orchestrator', what: 'Two models in one conversation: a larger planner reads (read-only) and writes the plan; a faster executor makes the changes and runs builds and tests.', useFor: 'Most day-to-day development (Google\'s advice).', traits: 'The planner takes over again if checks fail twice, an interface acts in an unexpected way, or a design question is open. Defaults: planner Gemini Neon, executor Gemini Helium; set both with /model. Paid plans only (not Free or Plus).' },
    { name: 'Built-in subagents', what: 'research, browser, image-generator, self.', useFor: 'The planner hands work to them by their description.', traits: 'Same model rule as your own agents below.' },
    { name: 'Your own agents', what: 'Files in .agents/agents/<name>.md or ~/.gemini/config/agents/.', useFor: 'A job you give often, with its own instructions.', traits: 'model: takes ONLY inherit, flash or pro (default inherit) — a tier, not a model name.' },
  ],
  notes: [
    'Gemini CLI was replaced by Antigravity CLI on 2026-06-18.',
    'Gemini Argon is for Enterprise plans only.',
  ],
};

function roleHtml(role: VendorRole): string {
  return `<li><b>${escapeHtml(role.name)}</b> — ${escapeHtml(role.what)} <i>Use for:</i> ${escapeHtml(role.useFor)} <i>Note:</i> ${escapeHtml(role.traits)}</li>`;
}

function vendorHtml(section: VendorSection): string {
  return `<details class="more" data-vendor-roles="${section.id}"><summary><span class="what">${escapeHtml(section.title)}</span></summary>`
    + `<ul>${section.roles.map(roleHtml).join('')}</ul>`
    + `<ul>${section.notes.map((note) => `<li>${escapeHtml(note)}</li>`).join('')}</ul></details>`;
}

/** The place: coai's table, then the three vendors' built-in roles, each closed until opened. */
export function roleModelsHtml(read: RoleModelsRead | undefined): string {
  return `<h3>coai's role models</h3>
<p class="hint">The models the jobs that coai itself starts (start_role, start_work) run, per role. If one stops, coai tries the next. Change them with the setting COAI_ROLES_MODELS. coai does not send this table to your main AI.</p>
${tableHtml(read)}
<h3>What each AI app has built in</h3>
<p class="hint">Your main AI's own helpers are set in that app, not in coai. Checked ${CHECKED_ON}.</p>
${[CLAUDE, CODEX, AGY].map(vendorHtml).join('\n')}`;
}
