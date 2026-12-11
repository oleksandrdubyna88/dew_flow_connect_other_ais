import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { promises as fsp } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';
import { consultSettingsFrom } from '../consultSettings';
import { type AlsoMemory, lostAlso } from '../consultantAlsoMemory';
import { type PressPorts, pressConsultant, pressFor } from '../consultantManyHost';
import { DEFAULT_VENDORS, type Vendor } from '../vendors';
import { ownedTemp } from './ownedTemp';

/**
 * E2.S3 (host half) of todo/PLAN_cons_asks_several_consultants.md: one press is one write of `coai.consultants` and its consequences — the
 * health files that follow a changed first consultant, then the memory of the `also` — and a refused press does none of them.
 */

const row = (id: string): Vendor => ({ ...DEFAULT_VENDORS[0]!, id, runtime: 'codex', plan: false, code: false, uses: ['consultant'] });
const ROWS: readonly Vendor[] = [...DEFAULT_VENDORS, row('codex-2'), row('agy-2'), row('deep-high')];

/** A host over a stored map, a data folder and a memory — everything the press does is recorded. */
function host(initial: Record<string, unknown>, dataDir = ''): { ports: PressPorts; saved: unknown[]; memory: () => AlsoMemory; stored: () => Record<string, unknown>; replaceStored: (next: Record<string, unknown>) => void } {
  let stored = initial;
  let memory: AlsoMemory = {};
  const saved: unknown[] = [];

  return {
    saved,
    memory: () => memory,
    stored: () => stored,
    replaceStored: (next) => { stored = next; },
    ports: {
      stored: () => stored,
      rows: () => ROWS,
      save: (value) => { saved.push(value); stored = value as Record<string, unknown>; return Promise.resolve(); },
      dataDir: () => dataDir,
      memory: { read: () => memory, write: (next) => { memory = next; return Promise.resolve(); } },
    },
  };
}

test('a command and its id are decoded the way the page writes them, and nothing else is', () => {
  assert.deepEqual(pressFor('removeConsultant', 'claude:1'), { kind: 'remove', caller: 'claude', position: 1 });
  assert.deepEqual(pressFor('promoteConsultant', 'codex:2'), { kind: 'promote', caller: 'codex', position: 2 });
  assert.deepEqual(pressFor('restoreAlso', 'claude'), { kind: 'restore', caller: 'claude' });
  assert.equal(pressFor('removeVendor', 'claude:1'), undefined, 'a command that is not this module\'s');
  assert.equal(pressFor('removeConsultant', undefined), undefined);
  assert.equal(pressFor('removeConsultant', ':1'), undefined);
  const odd = pressFor('removeConsultant', 'claude:x');
  assert.ok(odd?.kind === 'remove' && Number.isNaN(odd.position), 'a place that is not digits reaches the pure write, which refuses it');
});

test('choosing at the next free place adds a consultant: one write, and the memory now holds the also', async () => {
  const { ports, saved, memory } = host({ claude: { vendor: 'codex-2' } });

  const refusal = await pressConsultant({ kind: 'choose', caller: 'claude', position: 1, rowId: 'agy-2' }, ports);

  assert.equal(refusal, '');
  assert.deepEqual(saved, [{ claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }] } }], 'one write');
  assert.deepEqual(memory(), { claude: { first: 'codex-2', also: [{ vendor: 'agy-2' }] } });
});

test('a refused press writes nothing, moves nothing and remembers nothing', async () => {
  const { ports, saved, memory } = host({ claude: { vendor: 'codex-2' } });

  assert.match(await pressConsultant({ kind: 'remove', caller: 'claude', position: 0 }, ports), /asks one model/);
  assert.match(await pressConsultant({ kind: 'choose', caller: 'claude', position: 1, rowId: 'codex-2' }, ports), /already one of/);
  assert.match(await pressConsultant({ kind: 'promote', caller: 'claude', position: Number.NaN }, ports), /There is no place/);
  assert.deepEqual(saved, []);
  assert.deepEqual(memory(), {});
});

test('the add picker chosen on its prompt asks for nothing: no write, so no repaint and the page puts the control back', async () => {
  const { ports, saved } = host({ claude: { vendor: 'codex-2' } });

  assert.equal(await pressConsultant({ kind: 'choose', caller: 'claude', position: 1, rowId: '' }, ports), '');
  assert.deepEqual(saved, []);
});

test('removing the first consultant: one write, the second one\'s health files take the caller\'s key, and the memory forgets the removed list', async () => {
  const dir = ownedTemp('coai-many-host');
  const health = join(dir, 'consultations', 'health');
  await fsp.mkdir(health, { recursive: true });
  await fsp.writeFile(join(health, 'claude.answer.json'), '{"owner":"first"}', 'utf8');
  await fsp.writeFile(join(health, 'also-claude-agy-2.answer.json'), '{"owner":"second"}', 'utf8');
  const { ports, saved, memory } = host({ claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }] } }, dir);

  const refusal = await pressConsultant({ kind: 'remove', caller: 'claude', position: 0 }, ports);

  assert.equal(refusal, '');
  assert.deepEqual(saved, [{ claude: { vendor: 'agy-2' } }], 'the second is the first now, and an also of none is gone');
  // Would read 'first' if the files were left where they were: the page would show the removed consultant's answer under the new one.
  assert.equal(JSON.parse(await fsp.readFile(join(health, 'claude.answer.json'), 'utf8')).owner, 'second');
  await assert.rejects(fsp.readFile(join(health, 'also-claude-agy-2.answer.json'), 'utf8'), /ENOENT/);
  assert.deepEqual(memory(), {}, 'a removal made here is never offered back');
});

test('promoting a further consultant swaps the health files with it, and the memory keeps the new order', async () => {
  const dir = ownedTemp('coai-many-host-promote');
  const health = join(dir, 'consultations', 'health');
  await fsp.mkdir(health, { recursive: true });
  await fsp.writeFile(join(health, 'claude.check.json'), '{"owner":"first"}', 'utf8');
  await fsp.writeFile(join(health, 'also-claude-agy-2.check.json'), '{"owner":"second"}', 'utf8');
  const { ports, memory } = host({ claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }] } }, dir);

  assert.equal(await pressConsultant({ kind: 'promote', caller: 'claude', position: 1 }, ports), '');

  assert.equal(JSON.parse(await fsp.readFile(join(health, 'claude.check.json'), 'utf8')).owner, 'second');
  assert.equal(JSON.parse(await fsp.readFile(join(health, 'also-claude-codex-2.check.json'), 'utf8')).owner, 'first');
  assert.deepEqual(memory(), { claude: { first: 'agy-2', also: [{ vendor: 'codex-2' }] } });
});

test('an older window drops the also: the note appears, nothing is restored until Put them back is pressed, and then the list is back', async () => {
  const h = host({ claude: { vendor: 'codex-2' } });
  await pressConsultant({ kind: 'choose', caller: 'claude', position: 1, rowId: 'agy-2' }, h.ports);
  // An older extension saves a pick of the same first consultant over the whole entry — what its `consultantPickWrites` writes.
  h.replaceStored({ claude: { vendor: 'codex-2' } });
  const writesBefore = h.saved.length;
  const lost = (): readonly string[] | undefined => lostAlso(h.memory(), 'claude', consultSettingsFrom((key) => ({ consultants: h.stored(), vendors: ROWS } as Record<string, unknown>)[key]).stored['claude']!);

  assert.deepEqual(lost(), ['agy-2'], 'the guard sees the models are gone while the first consultant is the same');
  assert.equal(h.saved.length, writesBefore, 'noticing writes nothing');

  assert.equal(await pressConsultant({ kind: 'restore', caller: 'claude' }, h.ports), '');

  assert.deepEqual(h.stored(), { claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }] } });
  assert.equal(lost(), undefined, 'the models are back, so nothing is lost');
});

test('a removal made here is not offered back: the first consultant is the same, the also is gone, and the note does not appear', async () => {
  const h = host({ claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }] } });

  await pressConsultant({ kind: 'remove', caller: 'claude', position: 1 }, h.ports);

  assert.equal(lostAlso(h.memory(), 'claude', consultSettingsFrom((key) => ({ consultants: h.stored(), vendors: ROWS } as Record<string, unknown>)[key]).stored['claude']!), undefined);
});
