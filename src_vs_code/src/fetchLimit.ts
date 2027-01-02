/**
 * How long a page's question to the network may take: a release list, a registry entry, a price list. `fetch` has no limit of its own, and a proxy that
 * takes the connection and says nothing held the Settings page for as long as the operating system allowed (issue #1291).
 */
export const SMALL_ANSWER_MS = 15_000;

/** The same for a price list, which is a file of some megabytes. The page does not wait for it: the boxes say "Reading…" and then a dash until it is there. */
export const LARGE_ANSWER_MS = 60_000;
