import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { redactPrivateKeyBlocks } from '../privateKeyBlocks';

/**
 * A PEM private key inside an ordinary string — a service-account JSON, a fixture, a quoted response
 * body — loses its body header to footer, across real line breaks and JSON-escaped ones, for every
 * variant, and keeps the line count. The mirror of `APrivateKeyBlockIsNeverServedTests` on the server;
 * `run-parity.mjs` holds the two halves to the same bytes over the same shapes.
 *
 * <p>The headers are assembled at run time rather than written down, for the reason `noticeShapes.ts`
 * gives for its Basic credentials: a scanner reading this file as a key would not be wrong about the
 * SHAPE, and the shape is the point.</p>
 */

const REDACTED = '[redacted]';
const BODY_MARKER = 'KEYBODYLINE';

function header(kind: string, suffix = ''): string {
  return `-----BEGIN ${kind}PRIVATE` + ` KEY${suffix}-----`;
}

function footer(kind: string, suffix = ''): string {
  return `-----END ${kind}PRIVATE` + ` KEY${suffix}-----`;
}

function bodyLine(n: number): string {
  return `MIIEvQ${BODY_MARKER}${String(n).padStart(2, '0')}${'AAAA'.repeat(20)}`.slice(0, 64);
}

function pem(kind: string, lines = 3, suffix = ''): string {
  const body = Array.from({ length: lines }, (_, i) => `${bodyLine(i + 1)}\n`).join('');

  return `${header(kind, suffix)}\n${body}${footer(kind, suffix)}\n`;
}

test('a PGP private key block is a private key too', () => {
  assert.ok(!redactPrivateKeyBlocks(pem('PGP ', 3, ' BLOCK'), REDACTED).includes(BODY_MARKER));
});
