import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import * as fs from 'node:fs';
import { test } from 'node:test';
import { ChatLaunch, NEW_CONVERSATION } from '../chatAdapter';
import { agyAdapter, AGY_ARGS } from '../agyAdapter';
import { claudeAdapter, CLAUDE_ARGS } from '../claudeAdapter';
import { codexAdapter } from '../codexAdapter';
import { CHAT_RUNTIMES, launchSpecFor } from '../cliChatLaunch';
import { Vendor } from '../vendors';
import {
  TERMINAL_NO_AGENT, accessOn, agentRefusal, agentRefusalFor,
} from '../chatAccessRules';
import { sourceOfTerminal, type ConversationSource } from '../chatStore';
import { ownedTemp } from './ownedTemp';
import { tempRoot } from './tempRoot';

/**
 * Agent mode — issue #289. A person asked a chat to translate a FILE and the chat could not open one:
 * every local vendor was launched text-only by design. Agent mode is the second launch, chosen per
 * conversation, with full access to the computer (the operator's decision of 2026-09-23). The flags are
 * the ones each CLI's own `--help` printed on that day.
 */

const AGENT: ChatLaunch = { ...NEW_CONVERSATION, access: 'agent' };

function vendor(runtime: Vendor['runtime']): Vendor {
  return {
    id: runtime,
    runtime,
    model: '',
    enabled: true,
    plan: true,
    code: true,
    baseUrl: '',
    executablePath: '',
    pricePerMillionIn: 0,
    pricePerMillionOut: 0,
  };
}

test('text mode is byte-identical to what every vendor was launched with before agent mode existed', () => {
  assert.deepEqual(agyAdapter.argv(NEW_CONVERSATION), AGY_ARGS);
  assert.deepEqual(claudeAdapter.argv(NEW_CONVERSATION), CLAUDE_ARGS);
  assert.deepEqual(codexAdapter.argv(NEW_CONVERSATION), ['exec', '--json', '-', '--skip-git-repo-check']);
});

test('agent mode runs in the conversation\'s workspace; text mode stays in the empty directory', () => {
  const workspace = ownedTemp('coai-agent-ws');
  const empty = ownedTemp('coai-agent-empty');
  try {
    for (const runtime of CHAT_RUNTIMES) {
      assert.equal(launchSpecFor(vendor(runtime), empty, AGENT, '', 'linux', workspace).cwd, workspace, runtime);
      assert.equal(launchSpecFor(vendor(runtime), empty, NEW_CONVERSATION, '', 'linux', workspace).cwd, empty, runtime);
    }
  } finally {
    fs.rmSync(workspace, { recursive: true, force: true });
    fs.rmSync(empty, { recursive: true, force: true });
  }
});

test('agent mode with no workspace is refused rather than let loose in the home directory', () => {
  const spec = launchSpecFor(vendor('claude'), tempRoot(), AGENT, '', 'linux', '');

  assert.equal(spec.executable, '');
  assert.match(spec.refusal, /agent mode needs a workspace folder/i);
});

test('a remote row is never launched in agent mode', () => {
  const remote: Vendor = { ...vendor('claude'), runtime: 'remote' };
  const spec = launchSpecFor(remote, tempRoot(), AGENT, '', 'linux', tempRoot());

  assert.equal(spec.executable, '');
  assert.notEqual(spec.refusal, '');
});

// ---------------------------------------------------------------------------------------------
// The rules the host decides by, the record, the command and the box.
// ---------------------------------------------------------------------------------------------

/** The meaning the three tests below had before a source was asked for: a conversation with no durable origin. */
const NO_SOURCE: ConversationSource = { kind: 'none' };

test('agent mode cannot be switched on or carried into a terminal conversation, and the refusal says why', () => {
  const terminal = sourceOfTerminal('Creds: h / s');

  assert.equal(accessOn(false, 'agent', 'D:/work', terminal), 'text', 'a relaunch carried agent mode into a terminal conversation');
  assert.equal(agentRefusalFor(false, 'D:/work', terminal), TERMINAL_NO_AGENT);
  assert.match(TERMINAL_NO_AGENT, /may be on another machine/);
  assert.equal(agentRefusalFor(false, 'D:/work', NO_SOURCE), '', 'a conversation with no source was refused agent mode');
  assert.equal(agentRefusalFor(true, 'D:/work', NO_SOURCE), agentRefusal(true, 'D:/work'));
});

test('an agent launch tells cmd.exe not to look in the workspace for the programs a shim calls', () => {
  // MEASURED on 2026-09-23: the npm shim `codex.cmd` runs `node` by bare name, and cmd.exe searches the
  // working directory before the PATH — so a cloned repository with `node.cmd` in its root ran THAT
  // file, before the model had decided anything, the moment agent mode put the chat in the workspace.
  // With NoDefaultCurrentDirectoryInExePath=1 the same launch ran the real node. (Our own code review.)
  const workspace = ownedTemp('coai-agent-ws');
  try {
    for (const runtime of CHAT_RUNTIMES) {
      const spec = launchSpecFor(vendor(runtime), tempRoot(), AGENT, 'C:/npm/x.cmd', 'win32', workspace);
      assert.equal(spec.env['NoDefaultCurrentDirectoryInExePath'], '1', runtime);
    }
  } finally {
    fs.rmSync(workspace, { recursive: true, force: true });
  }
});
