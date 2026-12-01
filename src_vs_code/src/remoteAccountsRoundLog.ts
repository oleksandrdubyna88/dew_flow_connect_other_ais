/**
 * The accounts round's log lines, apart from the round itself (`remoteAccountsRound.ts` re-exports them): the one fixed line for a dropped result, the gate that
 * writes a host's line only when it changed.
 */

// ───────────────── the log gate ─────────────────

/** The one fixed line when a host answers again after a failure was written. */
export const answeredLine = (host: string): string => `ConnectOtherAIs: accounts read host=${host} answered again`;

/** The one fixed line for a result that was dropped. */
export const droppedLine = (host: string): string => `ConnectOtherAIs: accounts read host=${host} dropped: stopped, refused or forgotten while it ran`;

/**
 * A host that is down for a day is two lines, not 144: a host's line is written only when it differs from the last one written for it,
 * and a host that answers again after a written line says so once.
 */
export function logGate(write: (line: string) => void): { readonly seamFor: (host: string) => (line: string) => void; readonly answered: (host: string) => void } {
  const last = new Map<string, string>();

  return {
    seamFor: (host) => (line) => {
      if (last.get(host) !== line) {
        last.set(host, line);
        write(line);
      }
    },
    answered: (host) => {
      if (last.delete(host)) {
        write(answeredLine(host));
      }
    },
  };
}
