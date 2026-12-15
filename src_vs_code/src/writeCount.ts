/**
 * The count of writes over ALL the queues of the panel — its own, the roles', the presets', the phrases' — and what a render does with it
 * (`research/PLAN_typing_keeps_the_text.md`, point 4).
 *
 * <p>A render reads the settings, and then reads much else (models, the published version, the sessions) before it paints. A person who typed
 * and left the field in that time would get the OLD text back for a moment. So a render waits until every queue is quiet together, notes the
 * count, reads, and before it paints compares: a write queued since means the settings read are old, and it renders again — a bounded number
 * of times, so steady writes cannot starve the paint.</p>
 */

/** How many times a render starts again because a write was queued while it read. */
export const RENDER_RETRIES = 3;
/** How many passes over the queues a render makes to find them quiet together. */
export const QUIET_ROUNDS = 5;

/** Anything a queue tells that a write was queued. */
export interface WriteSink {
  note(): void;
}

/** A queue made at import time, told later which counts it belongs to (one per provider): until then its writes are told to nobody. */
export class CountForwarder implements WriteSink {
  private readonly targets = new Set<WriteCount>();

  /** @returns what stops this count hearing the queue — a provider that is disposed calls it */
  bind(count: WriteCount): () => void {
    this.targets.add(count);

    return () => { this.targets.delete(count); };
  }

  note(): void {
    this.targets.forEach((count) => { count.note(); });
  }
}

/** A count of the writes queued, never reset. A write is counted when it is QUEUED: a typed one is a write from its first key. */
export class WriteCount implements WriteSink {
  private queued = 0;

  get count(): number {
    return this.queued;
  }

  note(): void {
    this.queued += 1;
  }

  /** Was a write queued after `noted` was taken? */
  since(noted: number): boolean {
    return this.queued !== noted;
  }
}

/**
 * Waits for every queue until a whole pass over them queued nothing, then answers the count at that moment. Bounded: under steady writes it
 * gives up after `rounds` passes and answers the count its LAST pass started at (a write queued during that pass is then newer than the answer, so the read is seen as stale), so the paint that follows is late by a bounded time and no more.
 */
export async function quietTogether(count: WriteCount, waits: readonly (() => Promise<unknown>)[], rounds = QUIET_ROUNDS): Promise<number> {
  let before = count.count;
  for (let round = 0; round < rounds; round += 1) {
    before = count.count;
    await Promise.all(waits.map((wait) => wait()));
    if (!count.since(before)) {
      return before;
    }
  }

  return before;
}

/** What a render does with what it read: go ahead, read again, or leave the paint to a later render. */
export type PaintDecision = 'paint' | 'again' | 'later';

/**
 * Whether what was read when `noted` was taken may be painted.
 *
 * <p>Nothing queued since: paint. Something queued since, but nobody can have typed in a document that was never painted (and the cold start
 * must not wait): paint. Otherwise the text read is older than a write: read again while retries are left, and when they are spent paint
 * NOTHING — `later`, a deferred render, never the old text.</p>
 */
export function paintDecision(count: WriteCount, noted: number, retriesLeft: number, paintedBefore: boolean): PaintDecision {
  if (!count.since(noted) || !paintedBefore) {
    return 'paint';
  }

  return retriesLeft > 0 ? 'again' : 'later';
}
