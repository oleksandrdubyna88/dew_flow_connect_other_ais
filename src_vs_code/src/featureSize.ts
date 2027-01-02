/**
 * From what size a finished feature is reviewed as a whole: a person's choice, and the two numbers it becomes for the server (issue #1295).
 * `featureSizeView.ts` draws it.
 *
 * <p>The server knows two numbers only (`FeatureSize` in C#): either one is enough, 0 is not counted, and two zeros switch the review off. A zero is
 * hard to read, so a person gets words and ticks, and this is the one place where they become numbers. A server that is older gets the same two.</p>
 */
export type FeatureReviewWhen = 'large' | 'every' | 'off';

/** The five settings, as `CoaiSettings` holds them. */
export interface FeatureSizeSettings {
  readonly featureReview: FeatureReviewWhen;
  readonly featureCountPullRequests: boolean;
  readonly featureMinPullRequests: number;
  readonly featureCountStories: boolean;
  readonly featureMinStories: number;
}

export interface FeatureSize {
  readonly pullRequests: number;
  readonly stories: number;
}

export const FEATURE_REVIEW_WHEN: readonly (readonly [FeatureReviewWhen, string])[] = [['large', 'Large features'], ['every', 'Every feature'], ['off', 'Off']];

/** The largest number the server can read; it takes a larger one for no answer and uses its own 3. */
export const MOST = 2_147_483_647;

export function asFeatureReview(value: unknown): FeatureReviewWhen {
  return FEATURE_REVIEW_WHEN.find(([id]) => id === value)?.[0] ?? 'large';
}

/** The two numbers the server is given. Every feature has one pull request, so 1 means every one. */
export function featureSizeOf(s: FeatureSizeSettings): FeatureSize {
  return SIZES[s.featureReview](s);
}

const SIZES: Readonly<Record<FeatureReviewWhen, (s: FeatureSizeSettings) => FeatureSize>> = {
  off: () => ({ pullRequests: 0, stories: 0 }),
  every: () => ({ pullRequests: 1, stories: 0 }),
  large: (s) => ({ pullRequests: s.featureCountPullRequests ? s.featureMinPullRequests : 0, stories: s.featureCountStories ? s.featureMinStories : 0 }),
};

/** The server's own rule, asked here for the examples only. */
export function isReached(size: FeatureSize, pullRequests: number, stories: number): boolean {
  return reaches(pullRequests, size.pullRequests) || reaches(stories, size.stories);
}

const reaches = (count: number, least: number): boolean => least > 0 && count >= least;
