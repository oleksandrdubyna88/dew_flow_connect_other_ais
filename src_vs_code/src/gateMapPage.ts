/**
 * The page of the map of the gates (issue #1274): the way of a piece of work from top to bottom, each stop a button, and the card of the stop that
 * was pressed. The host draws the parts and the page's script only puts them in, so a changed setting or a new count keeps the open card, the focus
 * and the scroll. No import of `vscode`.
 */
import { escapeHtml } from './escapeHtml';
import type { CountedStore, GateCounts, StopCount } from './gateCounts';
import { type Asked, factsOf, type MapSettings, type Stop, type StopFacts, STOPS } from './gateMapModel';
import { type Ending, ENDINGS, filled, mapWords, type MapWords, type StopKey } from './gateMapWords';
import { HELP_LANGUAGE_LABELS, HELP_LANGUAGES, type HelpLanguage } from './helpContent';
import { TEXT_CONTROLS_CSS, textControlsHtml, textControlsScript, textControlsStyle, type TextSettings } from './textControls';

export interface MapView extends MapSettings {
  readonly language: HelpLanguage;
  readonly counts: GateCounts;
}

/** The four parts of the page that change while it is open. */
export interface MapParts {
  readonly top: string;
  readonly strip: string;
  readonly road: string;
  readonly cards: string;
}

export const mapParts = (view: MapView): MapParts => {
  const words = mapWords(view.language);
  const facts = Object.fromEntries(STOPS.map((stop) => [stop.key, factsOf(stop, view)])) as Record<StopKey, StopFacts>;

  return {
    top: topHtml(words, view.language),
    strip: stripHtml(words, view.counts),
    road: roadHtml(words, facts, view),
    cards: STOPS.map((stop) => cardHtml(stop, words, facts[stop.key], view)).join(''),
  };
};

const act = (name: string, label: string, kind = ''): string => `<button type="button" class="act ${kind}" data-act="${name}">${escapeHtml(label)}</button>`;

// ---- the top and the strip

function topHtml(words: MapWords, language: HelpLanguage): string {
  const line = (kind: string, text: string): string => `<span><i class="line ${kind}"></i>${escapeHtml(text)}</span>`;
  const sign = (kind: string, text: string, meaning: string): string => `<span><b class="sign ${kind}">${escapeHtml(text)}</b> ${escapeHtml(meaning)}</span>`;
  const languages = HELP_LANGUAGES.map((one) => `<option value="${one}"${one === language ? ' selected' : ''}>${HELP_LANGUAGE_LABELS[one]}</option>`).join('');

  return `<h1>${escapeHtml(words.title)}</h1><div class="key">${line('go', words.onward)}${line('plain', words.unapproved)}${line('back', words.back)}${line('skip', words.skip)}`
    + `${sign('person', words.you, words.waitsForYou)}${sign('models', words.models, words.theyChoose)}</div><select id="language" data-act="language" aria-label="Language">${languages}</select>`;
}

type Strips = { readonly [State in GateCounts['state']]: (words: MapWords, counts: Extract<GateCounts, { readonly state: State }>) => string };

const again = (words: MapWords): string => act('recount', words.recount);
const install = (words: MapWords): string => act('install', words.install);

const STRIPS: Strips = {
  counting: (words) => escapeHtml(words.counting),
  counted: (words, { store }) => `${filled(escapeHtml(words.counted), ...named(store))} ${act('recount', words.recount, 'link')}`,
  none: (words) => wrong(words.noServer, install(words)),
  old: (words, { here }) => wrong(words.oldServer, here ? install(words) : again(words)),
  late: (words) => wrong(words.late, again(words)),
  unread: (words, { why }) => wrong(filled(words.unread, why.replace(/\.$/, '')), again(words)),
};

const stripHtml = <State extends GateCounts['state']>(words: MapWords, counts: Extract<GateCounts, { readonly state: State }>): string =>
  (STRIPS[counts.state] as (words: MapWords, counts: GateCounts) => string)(words, counts);

const named = ({ label, folder }: CountedStore): readonly string[] => [`<b>${escapeHtml(label)}</b>`, `<span class="folder">${escapeHtml(folder)}</span>`];
const wrong = (sentence: string, button: string): string => `<div class="wrong">${escapeHtml(sentence)} ${button}</div>`;

// ---- the road

/** Where each stop stands on the wide map. The stops beside the way stand in their own frame. */
const TOP: Readonly<Record<StopKey, number>> = { PlanReview: 16, ArchitectureGate: 112, DesignGate: 208, CodeReview: 352, TestsReview: 448, ManualTests: 544, FeatureReview: 688, cons: 70, consask: 156, DocumentReview: 242 };
const HEIGHT = 826;
const WIDTH = 690;
/** The map was measured at this size of the text; every length of it follows the text when a person makes that larger. */
const TEXT_PX = 13;
const em = (px: number): string => `${Number((px / TEXT_PX).toFixed(3))}em`;
/** The middle of the way, and its left and right side. */
const [MIDDLE, LEFT, RIGHT] = [268, 150, 386];

/** An arrow of the way itself. `of` names the ways of the machine (`gateMap.generated.ts`) that it draws; an arrow without one only leads over a milestone. */
interface Arrow {
  readonly kind: 'go' | 'plain' | 'back' | 'skip';
  readonly path: string;
  readonly of?: readonly string[];
}

const down = (from: number, to: number, of: readonly string[] = []): Arrow => ({ kind: 'go', path: `M${MIDDLE} ${from} V${to}`, of });
/** Onward without an approval, beside {@link down}. */
const downPlain = (from: number, to: number): Arrow => ({ kind: 'plain', path: `M${MIDDLE - 22} ${from} V${to}` });
const past = (from: number, to: number, end: number, of: readonly string[] = []): Arrow => ({ kind: 'skip', path: `M${MIDDLE + 2} ${from} H404 V${to} H${end}`, of });
const loop = (key: StopKey): Arrow => ({
  kind: 'back', path: `M${LEFT} ${TOP[key] + 44} C${LEFT - 34} ${TOP[key] + 52} ${LEFT - 34} ${TOP[key] + 6} ${LEFT - 3} ${TOP[key] + 14}`, of: [`${key}>${key}`],
});

const ARROWS: readonly Arrow[] = [
  down(74, 108, ['PlanReview>ArchitectureGate']), downPlain(74, 108),
  down(170, 204, ['ArchitectureGate>DesignGate']),
  down(266, 299, ['DesignGate>CodeReview']), down(327, 348),
  past(91, 187, MIDDLE + 6, ['PlanReview>DesignGate']),
  past(187, 314, RIGHT - 30, ['ArchitectureGate>CodeReview', 'PlanReview>CodeReview']),
  down(410, 444, ['CodeReview>Done', 'Done>TestsReview']), downPlain(410, 444),
  { kind: 'back', path: `M${RIGHT} 477 H400 Q406 477 406 471 V387 Q406 381 400 381 H${RIGHT + 5}`, of: ['TestsReview>CodeReview', 'Done>CodeReview'] },
  down(506, 540, ['TestsReview>Done']), downPlain(506, 540),
  { kind: 'back', path: `M${RIGHT} 573 H400 Q406 573 406 567 V387 Q406 381 400 381 H${RIGHT + 5}` },
  down(602, 635), { kind: 'skip', path: `M${MIDDLE - 24} 525 H132 V650 H${LEFT + 30}` },
  down(663, 684), past(674, 803, MIDDLE + 56),
  down(746, 787, ['FeatureReview>Done']), downPlain(746, 787),
  ...(['PlanReview', 'ArchitectureGate', 'DesignGate', 'CodeReview', 'TestsReview', 'FeatureReview'] as const).map(loop),
];

const arrowHtml = ({ kind, path, of = [] }: Arrow): string => `<path class="${kind}" d="${path}" marker-end="url(#to-${kind})"${of.length === 0 ? '' : ` data-way="${of.join(' ')}"`}/>`;
const markerHtml = (kind: string): string => `<marker id="to-${kind}" class="${kind}" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="7" markerHeight="7" orient="auto"><path d="M0 0 L10 5 L0 10 z"/></marker>`;

function roadHtml(words: MapWords, facts: Readonly<Record<StopKey, StopFacts>>, view: MapView): string {
  const note = (kind: string, top: number, text: string): string => `<div class="note ${kind}" style="top:${em(top)}"><span>${escapeHtml(text)}</span></div>`;
  const mile = (top: number, text: string): string => `<div class="mile" style="top:${em(top)}"><span>${escapeHtml(text)}</span></div>`;
  const stop = (one: Stop): string => stopHtml(one, words, facts[one.key], view);
  const at = (key: StopKey): string => stop(STOPS.find((one) => one.key === key)!);
  const backs = STOPS.flatMap((one) => (words.backTo[one.key] === undefined ? [] : [note('backNote', TOP[one.key] + 10, words.backTo[one.key]!)]));

  return `<svg viewBox="0 0 ${WIDTH} ${HEIGHT}" aria-hidden="true"><defs>${['go', 'plain', 'back', 'skip'].map(markerHtml).join('')}</defs>${ARROWS.map(arrowHtml).join('')}</svg>`
    + `<div class="way">${at('PlanReview')}${at('ArchitectureGate')}${at('DesignGate')}${mile(301, words.writing)}${at('CodeReview')}${at('TestsReview')}${at('ManualTests')}${mile(637, words.pullRequest)}${at('FeatureReview')}${mile(790, words.release)}</div>`
    + `${backs.join('')}${note('skipNote', 128, words.noArchitecture)}${note('skipNote', 232, words.noDesign)}${note('againNote', 412, words.codeAgain)}${note('againNote', 548, words.manualAgain)}${note('pastNote', 572, words.noManual)}${note('skipNote', 708, words.noFeature)}`
    + `<div class="beside"><p>${escapeHtml(words.aside)}</p>${STOPS.filter((one) => one.when === 'aside').map(stop).join('')}</div>`;
}

const PICKER_SIGN = { person: 'person', models: 'models' } as const;

function stopHtml({ key, when }: Stop, words: MapWords, { off, picker }: StopFacts, view: MapView): string {
  const sign = picker === undefined ? '' : `<b class="sign ${PICKER_SIGN[picker]}">${escapeHtml(picker === 'person' ? words.you : words.models)}</b>`;

  return `<button type="button" class="stop ${when}${off ? ' off' : ''}" id="stop-${key}" data-stop="${key}" aria-pressed="false" aria-controls="card-${key}" style="top:${em(TOP[key])}">`
    + `<strong>${escapeHtml(words.stops[key].name)}</strong><small>${escapeHtml(useOfStop(words, key, view)[0]!)}</small>${sign}</button>`;
}

// ---- the use

function useOfStop(words: MapWords, key: StopKey, { counts, language }: MapView): readonly string[] {
  switch (counts.state) {
    case 'counting': return [words.counting];
    case 'counted': return useOf(words, counts.stops[key], language);
    default: return [words.noCounts];
  }
}

/** How many, when last, how many skipped. A stop that this database does not track says so: a nought would say that it never ran. */
function useOf(words: MapWords, count: StopCount | undefined, language: HelpLanguage): readonly string[] {
  return count?.count === undefined
    ? [words.notTracked]
    : [timesOf(words, count.count), ...when(count.last !== '', () => filled(words.last, dayOf(count.last, language))), ...when(count.skipped > 0, () => filled(words.skipped, count.skipped))];
}

const timesOf = (words: MapWords, count: number): string => (count === 0 ? words.noRecord : filled(words.times, count));
const when = (is: boolean, said: () => string): readonly string[] => (is ? [said()] : []);

const dayOf = (utc: string, language: HelpLanguage): string => new Date(utc).toLocaleDateString(language, { day: 'numeric', month: 'short', year: 'numeric' });

// ---- the card

const GREEN: readonly Ending[] = ['proceed', 'answered', 'chosen', 'passed'];
const ORANGE: readonly Ending[] = ['revise', 'neither', 'failed', 'cannot_run', 'automate'];
/** The endings that the log writes with this very word. */
const SAID: readonly Ending[] = ['proceed', 'revise', 'good_enough', 'not_reviewed', 'skipped', 'neither'];

const colourOf = (ending: Ending): string => (GREEN.includes(ending) ? 'go' : ORANGE.includes(ending) ? 'back' : 'plain');
const pills = (names: readonly string[], kind = ''): string => names.map((name) => `<span class="pill ${kind}">${escapeHtml(name)}</span>`).join('');
const part = (title: string, body: string): string => `<h3>${escapeHtml(title)}</h3>${body}`;
const said = (sentence: string): string => `<p>${escapeHtml(sentence)}</p>`;

function cardHtml(stop: Stop, words: MapWords, facts: StopFacts, view: MapView): string {
  const own = words.stops[stop.key];
  const endings = ENDINGS.flatMap((ending) => (own.next[ending] === undefined ? [] : [endingHtml(ending, own.next[ending])]));

  return `<section class="card" id="card-${stop.key}" data-card="${stop.key}" aria-labelledby="stop-${stop.key}" hidden><h2>${escapeHtml(own.name)}${stop.tools.filter((tool) => tool !== own.name).map((tool) => ` <code>${tool}</code>`).join('')}</h2>${said(own.when)}`
    + part(words.who, whoHtml(words, facts))
    + part(words.whatTheySee, said(own.sees))
    + part(words.steps, `<ol class="steps">${own.steps.map((step) => `<li>${escapeHtml(step)}</li>`).join('')}</ol>`)
    + part(words.next, endings.join(''))
    + part(words.limits, [...limitsOf(words, facts), ...(own.rule === undefined ? [] : [own.rule])].map(said).join(''))
    + part(words.use, said(useOfStop(words, stop.key, view).join(' · ')))
    + `<div class="acts">${act('settings', words.settings)}${act('log', words.log, 'secondary')}</div></section>`;
}

const endingHtml = (ending: Ending, sentence: string): string =>
  `<div class="ending ${colourOf(ending)}" data-ending="${ending}"><i></i><span>${escapeHtml(sentence)}${SAID.includes(ending) ? ` <code>${ending}</code>` : ''}</span></div>`;

function whoHtml(words: MapWords, { asked, roles, leftOut, off, picker }: StopFacts): string {
  const you = when(picker === 'person', () => `<b class="sign person">${escapeHtml(words.you)}</b>`).join('');
  const people = asked.length === 0 ? [`<p>${you}</p>`] : asked.map((one) => `<p>${askedHtml(words, one)}${you}</p>`);

  return [
    ...when(off, () => `<p class="isOff">${escapeHtml(words.off)}</p>`),
    ...people,
    ...when(roles.length > 1, () => `<p>${pills(roles, 'role')}</p>`),
    ...when(leftOut.length > 0, () => `<p class="leftOut">${escapeHtml(words.leftOut)} ${pills(leftOut, 'out')}</p>`),
  ].join('');
}

const askedHtml = (words: MapWords, { by, names }: Asked): string => (by === undefined ? '' : `${escapeHtml(by)}: `) + (names.length === 0 ? escapeHtml(words.nobody) : pills(names));

const limitsOf = (words: MapWords, { rounds, turns, questions }: StopFacts): readonly string[] => [
  ...(rounds ?? []).map(({ roles, most, open }, _at, all) => (all.length > 1 ? `${roles.join(', ')}: ` : '') + filled(words.roundsNow, most, open)),
  ...when(turns !== undefined, () => filled(words.turnsNow, turns!)),
  ...when(questions !== undefined, () => filled(words.questionsNow, questions!)),
];

// ---- the page

export function gateMapHtml(view: MapView, nonce: string, text: TextSettings): string {
  const { top, strip, road, cards } = mapParts(view);

  return `<!DOCTYPE html>
<html lang="${view.language}">
<head>
<meta charset="utf-8">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; script-src 'nonce-${nonce}';">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>${escapeHtml(mapWords(view.language).title)}</title>
<style>
body { ${textControlsStyle(text.size, text.tone)} }
${TEXT_CONTROLS_CSS}
${CSS}
</style>
</head>
<body>
<div class="controls">${textControlsHtml(text.size, text.tone)}</div>
<header id="top">${top}</header>
<div id="strip" role="status">${strip}</div>
<main><div id="road">${road}</div><div id="cards">${cards}</div></main>
<script nonce="${nonce}">${SCRIPT}</script>
</body>
</html>`;
}

/** Under this width of the page, in heights of its text, the card goes under the map; under the second one the map is a plain column. */
const CARD_BELOW = 1080 / TEXT_PX;
const ONE_COLUMN = 735 / TEXT_PX;

const CSS = `
body { --go: var(--vscode-charts-green, #5fb884); --back: var(--vscode-charts-orange, #f0a35e); --plain: var(--vscode-descriptionForeground, #9aa0ab); --you: var(--vscode-charts-yellow, #ffd866); --ai: var(--vscode-charts-blue, #9cdcfe);
  --box: var(--vscode-editorWidget-background, #26282d); --edge: var(--vscode-widget-border, #3a3d45);
  font-family: var(--vscode-font-family); color: var(--coai-text); background: var(--vscode-editor-background); margin: 0; padding: 12px 22px 24px; }
button { font: inherit; cursor: pointer; }
button:focus-visible, select:focus-visible { outline: 2px solid var(--vscode-focusBorder, #4daafc); outline-offset: 2px; }
.controls { float: right; }
#top { display: flex; flex-wrap: wrap; align-items: center; gap: 8px 18px; }
h1 { font-size: 1.35em; margin: 0; }
.key { display: flex; flex-wrap: wrap; gap: 6px 16px; flex: 1 1 300px; font-size: .92em; color: var(--plain); }
.line { display: inline-block; width: 26px; border-top: 2.5px solid var(--plain); vertical-align: middle; margin-right: 5px; }
.line.go { border-color: var(--go); } .line.back { border-color: var(--back); } .line.skip { border-top-style: dashed; }
.sign { font-size: .85em; font-weight: 600; color: #1b1c1f; background: var(--you); border-radius: 9px; padding: 1px 8px; }
.sign.models { background: var(--ai); }
select { font: inherit; background: var(--vscode-dropdown-background); color: var(--vscode-dropdown-foreground); border: 1px solid var(--vscode-dropdown-border, transparent); padding: 4px 6px; }
#strip { margin: 10px 0 14px; font-size: .95em; color: var(--plain); }
#strip b { color: var(--vscode-foreground); } .folder { overflow-wrap: anywhere; }
.wrong { background: var(--vscode-inputValidation-warningBackground, #3a2f14); color: var(--vscode-foreground); border: 1px solid var(--vscode-inputValidation-warningBorder, #b89500); border-radius: 6px; padding: 8px 12px; }
.act { background: var(--vscode-button-background); color: var(--vscode-button-foreground); border: 0; border-radius: 3px; padding: 5px 12px; }
.act.secondary { background: var(--vscode-button-secondaryBackground); color: var(--vscode-button-secondaryForeground); }
.act.link { background: none; color: var(--vscode-textLink-foreground); padding: 0 4px; }
main { display: flex; gap: 14px; align-items: flex-start; }
#road { position: relative; width: ${em(WIDTH)}; height: ${em(HEIGHT)}; flex: none; }
#road > svg { position: absolute; left: 0; top: 0; width: 100%; height: 100%; }
svg path { fill: none; stroke-width: 2.2; stroke: var(--plain); } svg .go { stroke: var(--go); } svg .back { stroke: var(--back); } svg .skip { stroke-width: 1.6; stroke-dasharray: 5 4; }
marker path { stroke: none; fill: var(--plain); } marker.go path { fill: var(--go); } marker.back path { fill: var(--back); }
.stop { position: absolute; left: ${em(LEFT)}; width: ${em(RIGHT - LEFT)}; height: ${em(58)}; box-sizing: border-box; text-align: left; color: var(--vscode-foreground); background: var(--box); border: 1.5px solid var(--go);
  border-radius: 10px; padding: ${em(5)} ${em(12)}; overflow: hidden; }
.stop:hover { background: var(--vscode-list-hoverBackground, #2e3137); }
.stop strong, .stop small { display: block; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; } .stop small { color: var(--plain); font-size: .88em; margin-top: 2px; }
.stop .sign { position: absolute; right: 9px; top: 7px; }
.stop.sometimes { border-style: dashed; } .stop.off strong { opacity: .65; }
.stop.on { background: var(--vscode-list-activeSelectionBackground, #163a5c); color: var(--vscode-list-activeSelectionForeground, #fff); border-color: var(--vscode-focusBorder, #4daafc); } .stop.on small { color: inherit; }
.mile { position: absolute; left: ${em(LEFT)}; width: ${em(RIGHT - LEFT)}; text-align: center; }
.mile span { display: inline-block; font-size: .92em; background: var(--vscode-editor-background); border: 1px solid var(--edge); border-radius: 12px; padding: 2px 12px; }
.note { position: absolute; line-height: 1.15; color: var(--plain); } .note span { font-size: .88em; } .backNote { left: 0; width: ${em(112)}; text-align: right; color: var(--back); }
.pastNote { left: 0; width: ${em(124)}; text-align: right; }
.skipNote { left: ${em(410)}; width: ${em(78)}; } .againNote { left: ${em(412)}; width: ${em(130)}; color: var(--back); }
.beside { position: absolute; left: ${em(492)}; top: ${em(16)}; width: ${em(198)}; height: ${em(300)}; box-sizing: border-box; border: 1px solid var(--edge); border-radius: 12px; }
.beside p { margin: 8px 10px; font-size: .9em; line-height: 1.25; color: var(--plain); } .beside .stop { left: ${em(7)}; width: ${em(182)}; margin-top: ${em(-16)}; border-color: #8f7fd0; }
#cards { flex: 1; min-width: 0; }
.card { background: var(--box); border: 1px solid var(--edge); border-radius: 12px; padding: 14px 18px; line-height: 1.45; } .card[hidden] { display: none; }
.card h2 { font-size: 1.2em; margin: 0; } .card h3 { font-size: .92em; margin: 14px 0 4px; color: var(--plain); } .card p { margin: 4px 0; }
code { font-family: var(--vscode-editor-font-family, monospace); font-size: .9em; color: var(--vscode-textPreformat-foreground); background: var(--vscode-textPreformat-background, transparent); border-radius: 3px; padding: 0 4px; }
.pill { display: inline-block; border: 1px solid var(--edge); background: var(--vscode-editor-background); border-radius: 10px; padding: 1px 10px; margin: 2px 4px 2px 0; overflow-wrap: anywhere; }
.pill.out { text-decoration: line-through; } .leftOut { color: var(--plain); } .isOff { color: var(--back); }
.steps { display: flex; flex-wrap: wrap; gap: 4px; list-style: none; padding: 0; margin: 4px 0; } .steps li { background: var(--vscode-editor-background); border-radius: 5px; padding: 2px 8px; } .steps li + li::before { content: '→ '; color: var(--plain); }
.ending { display: flex; gap: 9px; padding: 5px 0; border-top: 1px solid var(--edge); } .ending i { flex: none; width: 10px; height: 10px; border-radius: 50%; margin-top: 6px; background: var(--plain); } .ending.go i { background: var(--go); } .ending.back i { background: var(--back); }
.acts { display: flex; flex-wrap: wrap; gap: 8px; margin-top: 14px; }
body.below main { flex-direction: column; } body.below #cards { width: 100%; }
body.column #road { width: 100%; height: auto; } body.column #road > svg, body.column .note { display: none; }
body.column .stop, body.column .mile { position: relative; left: 0; top: 0 !important; width: 100%; height: auto; margin: 0 0 8px; } body.column .mile { text-align: left; }
body.column .beside { position: static; width: auto; height: auto; padding: 0 7px; } body.column .beside .stop { left: 0; width: 100%; margin-top: 0; }
`;

/**
 * The page's own part: which card is open, and the presses. Everything it draws comes from the host in parts, and after each of them the open card,
 * the focus and the scroll are as they were.
 */
const SCRIPT = `
(function () {
  const vscode = acquireVsCodeApi();
  const kept = vscode.getState();
  let open = kept && typeof kept.open === 'string' ? kept.open : 'PlanReview';
  const drawn = {};
  let waiting = '';
  const byId = (id) => document.getElementById(id);
  const all = (selector) => Array.prototype.slice.call(document.querySelectorAll(selector));
  function show(key) {
    if (!byId('card-' + key)) { key = 'PlanReview'; }
    open = key;
    all('[data-card]').forEach((card) => { card.hidden = card.getAttribute('data-card') !== key; });
    all('[data-stop]').forEach((stop) => {
      const on = stop.getAttribute('data-stop') === key;
      stop.classList.toggle('on', on);
      stop.setAttribute('aria-pressed', String(on));
    });
    vscode.setState({ open: key });
  }
  function fit() {
    const width = document.body.clientWidth / (parseFloat(getComputedStyle(document.body).fontSize) || ${TEXT_PX});
    document.body.classList.toggle('below', width < ${CARD_BELOW});
    document.body.classList.toggle('column', width < ${ONE_COLUMN});
  }
  // What had the focus is named by what it does: the element itself is drawn anew.
  function focusOf(at) {
    if (!at || !at.closest) { return ''; }
    const stop = at.closest('[data-stop]');
    if (stop) { return '#stop-' + stop.getAttribute('data-stop'); }
    const button = at.closest('[data-act]');
    if (!button) { return ''; }
    const card = at.closest('[data-card]');
    return (card ? '#card-' + card.getAttribute('data-card') + ' ' : '') + '[data-act="' + button.getAttribute('data-act') + '"]';
  }
  document.addEventListener('click', (event) => {
    const stop = event.target.closest('[data-stop]');
    if (stop) {
      show(stop.getAttribute('data-stop'));
      if (document.body.classList.contains('below')) { byId('card-' + open).scrollIntoView({ block: 'start' }); }
      return;
    }
    const button = event.target.closest('button[data-act]');
    if (button) { vscode.postMessage({ type: button.getAttribute('data-act'), stop: open }); }
  });
  document.addEventListener('change', (event) => {
    if (event.target.id === 'language') { vscode.postMessage({ type: 'language', language: event.target.value }); }
  });
  ${textControlsScript()}
  window.addEventListener('message', (event) => {
    const message = event.data;
    if (message && message.type === 'uiScale') { fit(); }
    if (!message || message.type !== 'draw') { return; }
    // A part that says the same stays: an open list of languages or a selected text in it is not lost to a count that lands.
    const focus = focusOf(document.activeElement) || waiting;
    ['top', 'strip', 'road', 'cards'].filter((part) => drawn[part] !== message.parts[part]).forEach((part) => {
      byId(part).innerHTML = drawn[part] = message.parts[part];
    });
    document.documentElement.setAttribute('lang', message.language);
    show(open);
    const again = focus ? document.querySelector(focus) : null;
    // Count again is away while it counts, and has the focus again when it is back.
    waiting = again ? '' : focus;
    if (again && again !== document.activeElement) { again.focus({ preventScroll: true }); }
  });
  if (typeof ResizeObserver === 'function') { new ResizeObserver(fit).observe(document.body); }
  show(open);
  fit();
  vscode.postMessage({ type: 'ready' });
})();
`;
