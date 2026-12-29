/**
 * The conventions source every install starts with — the owner's public rules repository (owner's answer, 2026-12-29).
 *
 * <p>Its own module because two readers need it and neither should import the other: the settings (`settingsShape.ts`,
 * which writes `COAI_CONVENTIONS_SOURCE` only when the setting differs from it) and the snippet (`claudeSnippet.ts`,
 * which fills it in without asking). The server ships the same default (`ConventionsCopy`).</p>
 */
export const DEFAULT_CONVENTIONS_SOURCE = 'https://github.com/oleksandrdubyna88/dew_flow_conventions';
