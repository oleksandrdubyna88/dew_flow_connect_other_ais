import '../../scripts/inRunFolder.cjs';
import * as assert from 'node:assert';
import { test } from 'node:test';
import { TeamServer } from '../teamServers';
import {
  TeamServerState,
  teamServerRow,
} from '../teamServerView';

const SERVER: TeamServer = { id: 'remsoft-dev', name: 'RemSoft Dev', url: 'https://coai.example.com/' };

function state(over: Partial<TeamServerState> = {}): TeamServerState {
  return { server: SERVER, email: '', problem: '', stale: false, ...over };
}

test('a name or an email with markup in it cannot become markup', () => {
  const hostile = teamServerRow(state({
    server: { id: 'x', name: '<img src=x onerror=alert(1)>', url: 'https://s' },
    email: '"><script>alert(1)</script>',
  }));

  assert.ok(!hostile.includes('<img'));
  assert.ok(!hostile.includes('<script>'));
  assert.ok(hostile.includes('&lt;img'));
});
