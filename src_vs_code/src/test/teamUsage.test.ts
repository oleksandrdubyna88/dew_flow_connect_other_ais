import '../../scripts/inRunFolder.cjs';
import * as assert from 'node:assert';
import { test } from 'node:test';
import { TeamServerState, teamUsageBlock } from '../teamServerView';

const SERVER = { id: 'remsoft-dev', name: 'RemSoft Dev', url: 'https://coai.example.com' };

function state(over: Partial<TeamServerState> = {}): TeamServerState {
  return { server: SERVER, email: 'a@b.c', problem: '', stale: false, ...over };
}

const short = (n: number): string => String(n);

test('a vendor name with markup in it cannot become markup', () => {
  const html = teamUsageBlock(state({
    usage: { window: 'today', vendors: [{ vendor: '<script>x</script>', tokensIn: 1, tokensOut: 1, runs: 1, failed: 0, seconds: 1 }] },
  }), short);

  assert.ok(!html.includes('<script>'));
});
