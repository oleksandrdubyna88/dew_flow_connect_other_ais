/** How the Feature stage shows from what size a feature is reviewed: buttons first, then two numbers with ticks, and three examples (issue #1295). */
import { FEATURE_REVIEW_WHEN, type FeatureSize, type FeatureSizeSettings, featureSizeOf, isReached, MOST } from './featureSize';
import { help, segmentedRadio } from './panelControls';

/** A small feature, one on each side of the limits, and one with many pull requests and few stories. */
function examplesOf(s: FeatureSizeSettings): readonly (readonly [number, number])[] {
  const { featureMinPullRequests: prs, featureMinStories: stories } = s;

  return [[1, Math.max(0, stories - 1)], [s.featureCountPullRequests ? Math.max(1, prs - 1) : 1, stories + 1], [prs, Math.max(0, stories - 2)]];
}

const many = (count: number, one: string, more: string): string => `${count} ${count === 1 ? one : more}`;

function exampleLine(size: FeatureSize, [pullRequests, stories]: readonly [number, number]): string {
  const answer = isReached(size, pullRequests, stories) ? '<span class="good">reviewed</span>' : '<span class="hint">skipped, and recorded</span>';

  return `<div>${many(pullRequests, 'pull request', 'pull requests')}, ${many(stories, 'story', 'stories')}: ${answer}</div>`;
}

function largeBody(s: FeatureSizeSettings): string {
  const row = (tick: 'featureCountPullRequests' | 'featureCountStories', number: 'featureMinPullRequests' | 'featureMinStories', lead: string, what: string): string =>
    `  <div class="check-row feature-size"><label class="check"><input type="checkbox" id="${tick}" data-setting="${tick}" aria-label="count ${what}"${s[tick] ? ' checked' : ''}> ${lead}</label>
    <input type="number" id="${number}" min="1" max="${MOST}" data-setting="${number}" value="${s[number]}" aria-label="${what}, at least"${s[tick] ? '' : ' disabled'}>
    <label for="${number}">${what}</label>${help(number)}</div>`;
  const size = featureSizeOf(s);
  const nothing = size.pullRequests === 0 && size.stories === 0;

  return `  <div class="label">A feature is large when it has</div>
${row('featureCountPullRequests', 'featureMinPullRequests', 'at least', 'pull requests')}
${row('featureCountStories', 'featureMinStories', s.featureCountPullRequests ? 'or at least' : 'at least', 'stories')}
  <div class="examples" id="feature-examples">${nothing
    ? 'Neither is ticked, so no feature is reviewed.'
    : examplesOf(s).map((example) => exampleLine(size, example)).join('')}</div>`;
}

/** What the choice means, in one line, where it needs no numbers. */
const SAID: Readonly<Record<'every' | 'off', string>> = {
  every: 'Every finished feature is reviewed, even one small pull request.',
  off: 'No new review starts, and the record says: skipped. A review that found a blocking problem still needs its second round.',
};

/** The choice and what belongs to it, over the role that reviews a feature. */
export function featureSizeBody(s: FeatureSizeSettings): string {
  return `<div class="field">
  <div class="label">Which features are reviewed ${help('featureReview')}</div>
  ${segmentedRadio('featureReview', s.featureReview, 'Which features are reviewed', FEATURE_REVIEW_WHEN)}
${s.featureReview === 'large' ? largeBody(s) : `  <div class="hint" id="feature-examples">${SAID[s.featureReview]}</div>`}
</div>`;
}
