import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { statSync as statSyncForProbe } from 'node:fs';
import { fileAt, useFileProbe } from '../pathFamily';
import { badEndpoint, endpointConflict } from '../consultantWrite';
import { envBlock, settingWrite, settingsFrom } from '../settingsShape';
import { Runtime } from '../models';
import { Vendor, vendorsFrom } from '../vendors';

// The host's disk, as activation installs it (paths per side, E1.2) — the rule asks it about other-OS spellings.
useFileProbe(fileAt(statSyncForProbe));

/**
 * The Consultant section: who answers each kind of caller, the caps, and the prompt box.
 *
 * <p>Every assertion here is about a decision a PERSON will read off the screen and act on — which
 * vendor is about to be asked, why one is not offered, what an empty box means. The section is pure
 * markup from a value, so all of it is reachable without a running window.</p>
 */

function vendor(id: string, runtime: Runtime = 'codex', enabled = true): Vendor {
  return {
    id,
    runtime,
    model: '',
    baseUrl: '',
    executablePath: '',
    enabled,
    plan: true,
    code: true,
    pricePerMillionIn: 0,
    pricePerMillionOut: 0,
  };
}

/** A reader over a plain object, shaped like the one `settingsShape` hands the parsers. */
const reader = (stored: Record<string, unknown>) => (section: string): unknown => stored[section];

// ---------------------------------------------------------------------------------------------
// A legacy entry resolves into a definition when it is READ (PLAN_the_consultant_has_its_own_vendors, A1)

/** A `coai.vendors` row as `settings.json` holds it — `vendorsFrom` fills in the rest. */
const LUNA_ROW = { id: 'codex', runtime: 'codex', model: 'gpt-5.6-luna' };

// ---------------------------------------------------------------------------------------------
// The one resolution rule, arm by arm

// ---------------------------------------------------------------------------------------------
// What crosses the seam — the DEFINITION, since story B4 measured one against the released server
//
// Measured 2026-09-15 against mcp-v0.22.0 (4fe3cb02), the last released server, whose
// `ConsultantDto` is `(Vendor, Model)`: handed a definition it consulted through the REVIEWER ROW
// with the same id — that row's runtime, endpoint and CLI path — with the entry's model, exactly as
// it did for the legacy pair; a definition whose id had no row was refused "not configured". So the
// wire now carries what the panel resolved, and `consultantSkewNote` says what an older server does
// with it. The replies are recorded verbatim in `research/module_server.md` under B4.

/** What `COAI_CONSULTANTS` carries, parsed — one map, as the server reads it. */
function wire(stored: Record<string, unknown>): Record<string, unknown> {
  const raw = envBlock(settingsFrom(reader(stored)), vendorsFrom(stored['vendors']))['COAI_CONSULTANTS'];

  assert.ok(raw !== undefined, 'the premise: a map that differs from the shipped pairs is on the wire');

  return JSON.parse(raw) as Record<string, unknown>;
}

test('COAI_CONSULTANTS carries the RESOLVED definition — all five fields — never the stored pair', () => {
  // A Codex caller pointed at `codex` — the same vendor, an explicit choice the shipped pair is not —
  // as a legacy entry whose row is tuned. Before B4 this sent `{vendor:"codex", model:""}` and the
  // server re-derived the row's model itself; now the panel's resolution IS what crosses, and an
  // older server drops the three fields it does not know (measured — the block comment above). The
  // KEY ORDER is not asserted here: `panelServerDefaultsAgreement` reads it off the C# DTO, and a
  // second list of the same names beside this one would be the copy that rule forbids.
  const map = wire({ consultants: { codex: { vendor: 'codex', model: '' } }, vendors: [LUNA_ROW] });

  assert.deepEqual(map['codex'], { vendor: 'codex', runtime: 'codex', model: 'gpt-5.6-luna', baseUrl: '', executablePath: '' });
});

test('an UNAVAILABLE entry travels RAW — vendor and model, no runtime — so the server refuses it by name', () => {
  // Rule (c) on the panel is rule (c) on the server: an entry that matched no row and names no
  // runtime must reach the server exactly as stored, so `NothingNamed` can say which id, and must
  // carry NO runtime — a runtime invented here would be a definition the server builds a provider
  // for, sending a working tree to a vendor nobody chose.
  const map = wire({ consultants: { other: { vendor: 'mistral', model: 'large' } }, vendors: [LUNA_ROW] });

  assert.deepEqual(map, { other: { vendor: 'mistral', model: 'large' } });
});

// ---------------------------------------------------------------------------------------------
// The skew note — what an older server does with a definition, said while one is installed

// ---------------------------------------------------------------------------------------------
// The consultant-runtime gate (E5.7 of todo/PLAN_vibe_and_kimi_runtimes_E5.md): a NOTE, never a withheld entry

// ---------------------------------------------------------------------------------------------
// What a changed control writes

test('a caller-keyed control is routed by its caller, not as a vendor called `claude`', () => {
  assert.deepEqual(
    settingWrite({ key: 'consultantRow', value: 'claude', caller: 'codex' }),
    { kind: 'caller', key: 'consultantRow', value: 'claude', caller: 'codex' },
  );
  // And the caller wins over a vendor that rode along: the consultant rows are the only controls
  // that carry one, and a row for the `claude` caller must never be looked up as the `claude` row.
  assert.equal(settingWrite({ key: 'consultantRow', value: 'x', vendor: 'claude', caller: 'claude' })?.kind, 'caller');
});

// ---------------------------------------------------------------------------------------------
// A model of your own: what the name and the URL boxes of *Add a model* refuse (story C6's checks)

test('an id already held at a DIFFERENT endpoint is refused — one name is one credential', () => {
  // Two endpoints under one name would send one key to whichever answered second. The check spans
  // the reviewer rows AND the callers' consultants, because both key the vault by id.
  const rows = [{ ...vendor('mistral'), baseUrl: 'https://api.mistral.ai/v1' }];
  const consultants = { gemini: { vendor: 'acme', runtime: 'codex', model: '', baseUrl: 'https://acme.example/v1' } };

  assert.match(endpointConflict('mistral', 'https://other.example/v1', rows, consultants), /mistral/);
  assert.match(endpointConflict('acme', 'https://other.example/v1', rows, consultants), /acme/);
  assert.equal(endpointConflict('mistral', 'https://api.mistral.ai/v1', rows, consultants), '',
    'the same endpoint under the same name is one vault key used twice, which is the point of a name');
  assert.equal(endpointConflict('brand-new', 'https://new.example/v1', rows, consultants), '');
});

test('an endpoint has to parse as one, and carry no key', () => {
  // `startsWith('http')` accepted `http-not-a-url`: the box closed, the setting was stored, and the
  // person found out the next time they were stuck. (codex, C6's code round.)
  assert.equal(badEndpoint('https://api.example.com/v1'), undefined);
  assert.equal(badEndpoint('  http://localhost:11434/v1  '), undefined);
  assert.match(badEndpoint('http-not-a-url') ?? '', /base URL/);
  assert.match(badEndpoint('') ?? '', /base URL/);
  assert.match(badEndpoint('ftp://example.com/v1') ?? '', /http or https/);
  // A key in the URL lands in settings.json, and a WORKSPACE settings.json is a file people commit.
  assert.match(badEndpoint('https://me:sk-secret@api.example.com/v1') ?? '', /vault entry/);
  assert.match(badEndpoint('https://api.example.com/v1?api_key=sk-secret') ?? '', /vault entry/);
});
