import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import * as nodePath from 'node:path';
import { join } from 'node:path';
import { test } from 'node:test';
import { build, type Plugin } from 'esbuild';

/**
 * `activate()` of the shell's entry only REGISTERS, and sets TWO timers, for the marks and for the step of the window's start (v2 extension.md § 2, epic E2, story S1, task t4; issues #1221 and #1260).
 *
 * <p>The entry bundle is built in memory with the options `scripts/bundle-entries.json` gives it (the same list
 * `npm run bundle` builds from), loaded against a RECORDING `vscode`, and `activate` is called. What it did is a
 * list of calls and reads, and the list may hold only `register*` calls, `context.subscriptions.push` and those two timers. A file
 * read, a spawn, a request, a memento read or write, a configuration read or another timer is a call this recorder sees — the
 * bundle's own `require` is limited to `vscode` and `node:path`, and the globals a start-up could use are replaced
 * by recorders — and the bundle's text is not what is asserted on, so a forbidden call hidden behind a helper still
 * shows.</p>
 *
 * <p>The extension is activated after the start of EVERY window (`onStartupFinished`), so what is not a registration here is paid by everybody. What the timer's step does is in `sshTabsSurviveAReload.test.ts`.</p>
 */

const ROOT = process.cwd();

interface Manifest {
  readonly contributes: { readonly commands: readonly { readonly command: string }[]; readonly views: Record<string, readonly { readonly id: string }[]> };
  readonly activationEvents: readonly string[];
}

const manifest = JSON.parse(readFileSync(join(ROOT, 'package.json'), 'utf8')) as Manifest;

interface Bundles {
  readonly common: Record<string, unknown>;
  readonly bundles: readonly { readonly id: string; readonly entry: string }[];
}

/** The entry bundle's code, built in memory; `planted` replaces the text of `shell/entry.ts` inside the build. */
async function entryCode(planted?: string): Promise<string> {
  const config = JSON.parse(readFileSync(join(ROOT, 'scripts', 'bundle-entries.json'), 'utf8')) as Bundles;
  const bundle = config.bundles.find((one) => one.id === 'extension');
  assert.ok(bundle !== undefined, 'bundle-entries.json has no `extension` bundle');
  const entry = join(ROOT, bundle.entry);
  const plugins: Plugin[] = planted === undefined ? [] : [{
    name: 'planted-entry',
    setup(b) {
      b.onLoad({ filter: /\.ts$/ }, (args) => (args.path === entry ? { contents: planted, loader: 'ts', resolveDir: join(ROOT, 'shell') } : undefined));
    },
  }];
  const result = await build({
    absWorkingDir: ROOT, entryPoints: [bundle.entry], outfile: 'unused.js', bundle: true, write: false, logLevel: 'silent', plugins,
    ...config.common,
  });
  const file = result.outputFiles[0];
  assert.ok(file !== undefined, 'esbuild produced no output');

  return file.text;
}

interface Run {
  readonly calls: readonly string[];
  readonly reads: readonly string[];
  readonly forbidden: readonly string[];
  /** The delay of every timer that `activate` set. */
  readonly timers: readonly number[];
  readonly commandIds: readonly string[];
  readonly pushed: number;
  readonly returned: unknown;
}

/**
 * Runs `activate` of `code` against recorders and answers what it did. `env` is what `process.env` holds: the entry may read
 * exactly one variable from it, COAI_MEASURE (the cold-start measurement's switch); every other read of `process` is forbidden.
 */
function runActivate(code: string, env: Readonly<Record<string, string>> = {}): Run {
  const accessed = new Set<string>();
  const calls: string[] = [];
  const forbidden: string[] = [];
  const timers: number[] = [];
  const commandIds: string[] = [];
  let pushed = 0;

  // A `vscode` whose every member is a recording stand-in: reading one is noted, calling one is noted and answers a disposable.
  const recording = (path: readonly string[]): unknown => new Proxy(function recorder() { /* the target of a call */ }, {
    get: (_target, key) => {
      if (typeof key === 'symbol') {
        return undefined;
      }
      accessed.add([...path, key].join('.'));

      return recording([...path, key]);
    },
    apply: (_target, _this, args: unknown[]) => {
      calls.push(path.join('.'));
      if (path.join('.') === 'commands.registerCommand') {
        commandIds.push(String(args[0]));
      }

      return { dispose: () => undefined };
    },
  });
  const vscodeFake = {
    commands: recording(['commands']), window: recording(['window']), workspace: recording(['workspace']),
    env: recording(['env']), extensions: recording(['extensions']), languages: recording(['languages']),
    ExtensionMode: { Production: 1, Development: 2, Test: 3 },
  };
  const subscriptions = new Proxy([] as unknown[], {
    get: (target, key) => (key === 'push'
      ? (...items: unknown[]) => { pushed += 1; calls.push('subscriptions.push'); return target.push(...items); }
      : Reflect.get(target, key)),
  });
  const context = new Proxy({ subscriptions }, {
    get: (target, key) => {
      if (key !== 'subscriptions') {
        forbidden.push(`context.${String(key)} was read`);
      }

      return Reflect.get(target, key);
    },
  });
  const shout = (name: string) => () => { forbidden.push(`${name} was called`); throw new Error(`${name} is not allowed in activate()`); };
  const fakeRequire = (name: string): unknown => {
    if (name === 'vscode') {
      return vscodeFake;
    }
    if (name === 'node:path' || name === 'path') {
      return nodePath;
    }
    forbidden.push(`require('${name}')`);
    throw new Error(`the entry may not load ${name}`);
  };
  const module = { exports: {} as { activate?: (c: unknown) => unknown } };
  const wrapper = new Function('module', 'exports', 'require', '__dirname', 'setTimeout', 'setInterval', 'setImmediate', 'fetch', 'process', code);
  wrapper(module, module.exports, fakeRequire, join(ROOT, 'dist'), (_run: unknown, ms: number) => timers.push(ms), shout('setInterval'), shout('setImmediate'), shout('fetch'), new Proxy({}, {
    get: (_t, key) => {
      if (key === 'env') {
        return new Proxy({}, { get: (_e, name) => { if (name !== 'COAI_MEASURE') { forbidden.push(`process.env.${String(name)} was read`); } return env[String(name)]; } });
      }
      forbidden.push(`process.${String(key)} was read`);

      return undefined;
    },
  }));
  const activate = module.exports.activate;
  assert.equal(typeof activate, 'function', 'the entry exports no activate');
  const returned = activate?.(context);

  // A member that was read and never called, and is not a step on the way to a call, is a READ of the editor's state.
  const steps = new Set(calls.flatMap((call) => call.split('.').map((_part, at, all) => all.slice(0, at + 1).join('.'))));
  const reads = [...accessed].filter((one) => !steps.has(one));

  return { calls, reads, forbidden, timers, commandIds, pushed, returned };
}

test('what activate registers is what the manifest declares: every command, the sidebar view, the saved-sessions tree, the chat serializer, a uri handler; besides that it sets two timers', async () => {
  const run = runActivate(await entryCode());
  const declared = manifest.contributes.commands.map((one) => one.command);
  const registerCommands = run.calls.filter((call) => call === 'commands.registerCommand');

  assert.equal(registerCommands.length, declared.length, 'the entry registers a different number of commands than package.json declares');
  assert.deepEqual([...run.commandIds].sort(), [...declared].sort(), 'the entry registers other command ids than package.json declares (shell/ids.ts is out of date)');
  assert.deepEqual(run.calls.filter((call) => call !== 'commands.registerCommand' && call !== 'subscriptions.push').sort(),
    ['window.registerTreeDataProvider', 'window.registerUriHandler', 'window.registerWebviewPanelSerializer', 'window.registerWebviewPanelSerializer', 'window.registerWebviewViewProvider']);
  assert.deepEqual([run.forbidden, run.timers], [[], [0, 1000]], 'activate read or started something: it may only register, and set the two timers of the window\'s start');
  const returned = run.returned as { readonly legacy?: unknown; readonly chat?: unknown };
  assert.equal(typeof returned.legacy, 'function', 'activate returns no door for the test host to start the old code');
  assert.equal(typeof returned.chat, 'function', 'activate returns no door for the test host to start the chat module');
});
