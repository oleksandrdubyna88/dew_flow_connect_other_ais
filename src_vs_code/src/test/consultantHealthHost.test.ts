import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { type CheckRunResult } from '../consultantHealth';
import { ConsultantHealthHost, type HealthHostPorts } from '../consultantHealthHost';
import { textCopier } from '../copyText';

/**
 * The Check button and the snippet's Copy, on ports — the host half of E5.3.
 *
 * <p>A Check is one real, PAID turn, so the rules worth a test are the ones that keep it from running when nobody meant
 * it to: a refused confirmation runs nothing, a second press while one is asked or running runs nothing, a stray id
 * runs nothing. And the in-flight flag this window keeps is optimistic only — it must clear however the run ends, or a
 * button stays disabled for ever (`durable-status.md` rule 4).</p>
 */

/** What the fake ports record. */
interface Box {
  readonly confirms: { title: string; detail: string; go: string }[];
  readonly runs: string[];
  readonly wrote: string[];
  readonly said: string[];
  readonly posted: string[];
  readonly announced: { kind: string; sentence: string }[];
  settled: number;
  renders: number;
}

interface Kit extends Box {
  readonly host: ConsultantHealthHost;
  /** Ends the oldest run still waiting, with this result — or with a throw. */
  finish(result: CheckRunResult | Error): Promise<void>;
}

function kit(answer: boolean | Promise<boolean> = true, writeText: (text: string) => Promise<void> = () => Promise.resolve()): Kit {
  const waiting: { resolve: (result: CheckRunResult) => void; reject: (error: Error) => void }[] = [];
  const box: Box = { confirms: [], runs: [], wrote: [], said: [], posted: [], announced: [], settled: 0, renders: 0 };
  const ports: HealthHostPorts = {
    confirm: (title, detail, go) => {
      box.confirms.push({ title, detail, go });
      return Promise.resolve(answer);
    },
    runCheck: (kind) => {
      box.runs.push(kind);
      return new Promise((resolve, reject) => { waiting.push({ resolve, reject }); });
    },
    settled: () => { box.settled += 1; },
    announce: (kind, sentence) => { box.announced.push({ kind, sentence }); },
    render: () => { box.renders += 1; },
    nowUtc: () => '2026-10-03T10:05:00.000Z',
    copier: textCopier({ writeText: (text) => { box.wrote.push(text); return writeText(text); }, say: (message) => { box.said.push(message); return { dispose: () => undefined }; } }),
  };
  const host = new ConsultantHealthHost(ports);

  return Object.assign(box, {
    host,
    finish: async (result: CheckRunResult | Error) => {
      const one = waiting.shift();
      if (result instanceof Error) {
        one?.reject(result);
      } else {
        one?.resolve(result);
      }
      await new Promise((resolve) => setImmediate(resolve));
    },
  });
}

const ABOUT = { vendor: 'antigravity', model: 'gemini-3.1-pro-high' };

test('a refused confirmation runs nothing and marks nothing as checking', async () => {
  const one = kit(false);
  await one.host.check('claude', ABOUT);

  assert.equal(one.confirms.length, 1);
  assert.deepEqual(one.runs, [], 'a paid turn ran that the person declined');
  assert.deepEqual(one.host.checking(), []);
});

test('a second press while checking runs once', async () => {
  const one = kit();
  await one.host.check('claude', ABOUT);
  await one.host.check('claude', ABOUT);

  assert.deepEqual(one.runs, ['claude'], 'two presses were two paid turns');
});

// ---------- the whole-branch review of PLAN_the_consultant_works_on_every_vendor.md (2026-10-03), P ----------
