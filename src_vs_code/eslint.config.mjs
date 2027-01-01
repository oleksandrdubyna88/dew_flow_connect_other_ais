// The linter this package could not have until today.
//
// WHY IT COULD NOT. `typescript-eslint` declares peer `typescript: ">=4.8.4 <6.1.0"` — true of
// `latest` (8.70.0) and of the alpha canary alike, checked against the registry. This package was on
// `typescript ^7.0.2`, so the parser refused to install; forced past that with `--legacy-peer-deps`
// it refuses at RUN time too, and by name: "typescript-eslint does not support TS 7.0", pointing at
// issue #10940. So the largest TypeScript package in the family had no linter at all.
//
// WHY 6.0.3, AND NOT THE 5.9.3 THE FIRST MEASUREMENT CHOSE. TypeScript 7 arrived here as an ordinary
// `chore(deps)` bump (7c08d6a8), and on the morning of 2026-09-18 this source typechecked clean on
// 5.9.3 — measured, and the suite passed 3583 to 0. It stopped being true the same day:
// `codeHighlight.ts` landed on main with `shiki@^4.4.3`, which is ESM-only (`"type": "module"`) and
// is imported by subpath from a CommonJS module. `require()` of an ESM package is legal under TS 7's
// semantics and not under 5.9.3, which reports TS1479 five times — and the page depends on the
// SYNCHRONOUS `createHighlighterCoreSync`, so `await import()` would be a redesign of that feature
// rather than a fix belonging in a CI change.
//
// `typescript@6.0.3` is the one version that does BOTH: it compiles this source with ZERO errors,
// shiki included, and it satisfies the parser's `<6.1.0`. Measured: 3756 tests to 0.
//
// THE TYPE-AWARE RULE IS THE POINT. `no-floating-promises` cannot be had from a syntax-only config,
// and it is the rule the hardening plan names. A plain `eslint` would have passed a gate having
// dropped the one rule the gate was for, which is why this waited for the compiler to move instead
// of shipping a weaker check.
//
// THE RULE SET IS READ OFF THE SOURCE, not chosen. This code already carried `eslint-disable`
// comments naming `no-control-regex`, `no-new-func` and `no-await-in-loop`, written against a config
// that never existed. Only the first is enabled by a preset. `no-new-func` is switched on for
// production only, where it costs nothing and means something — all twenty-four `new Function` sites
// are in tests, which is how a page script is executed at all. `no-await-in-loop` is NOT switched
// on: it reports 73 times here, and five decorative markers are not evidence that a codebase wants a
// rule it violates seventy-three times; those five directives were removed instead.
// `reportUnusedDisableDirectives` makes any marker that has stopped applying an error rather than a
// silent exemption.
//
// TWO OF THE THREE ARE NOW HERE, and the third still is not. The sibling extensions carry a boundary
// set — `complexity: 4`, `max-lines-per-function: 50`, `no-console`. When this file was written they
// reported 451, 49 and 109 here, and the note reasoned that 451 is not a boundary but a wholesale
// rejection of how the package is written. That reasoning was right and its conclusion has expired:
// the way to hold new code to a rule the old code breaks is not an exemption, it is a SUPPRESSIONS
// FILE, and ESLint 10 has one.
//
// So `complexity` and `max-lines-per-function` are on for `src/**`, off for `src/test/**` (tests
// narrate, the same reason `max-lines` is off there), and `eslint-suppressions.json` records the
// violations that already existed — measured 2026-09-21 at 770 across 236 files, of which 615 in
// production. `npm run lint` needs NO flag: ESLint reads the file from its default location, which
// was measured rather than assumed. New code is held to both rules with nothing for anyone to
// remember, and `suppressionsOnlyShrink.test.ts` refuses a suppression that was not there before,
// so the file cannot become a place to hide a new violation.
//
// | purpose | command |
// |---|---|
// | regenerate the baseline | `npx eslint src --suppress-rule complexity --suppress-rule max-lines-per-function` |
// | drop entries whose violation was fixed | `npx eslint src --prune-suppressions` |
//
// `no-console` is STILL not here: 109 violations, and no equivalent argument has been made for it.
import js from '@eslint/js';
import globals from 'globals';
import tseslint from 'typescript-eslint';

const CODE = ['src/**/*.ts', 'shell/**/*.ts', 'pages/**/*.ts'];
const CHILD_PROCESS = /^(node:)?child_process$/u.source;
const CHILD_PROCESS_MESSAGE = 'Only src/processLauncher.ts starts or ends a process: its timeout and its tree kill exist once. Go through launch().';

/** Each import that has exactly one sanctioned importer: the file, the module pattern, the name and why. */
const SOLE_IMPORTERS = [
  {
    file: 'src/panelProvider.ts', group: ['**/wslNetwork'], importNames: ['writeWslconfig'],
    message: 'writeWslconfig rewrites a global networking file: only the panel command, with the person\'s consent, may call it (src/panelProvider.ts).',
  },
  {
    file: 'src/extension.ts', group: ['**/roundsDbRead'], importNames: ['serverRunAt'],
    message: 'serverRunAt reads a directory other than this window\'s: only the move verification in src/extension.ts may.',
  },
];

/** The rules for one file: child_process banned unless it is the launcher, and every sole import banned unless it is that file's. */
function bansFor(file) {
  const launcher = file === 'src/processLauncher.ts';
  const patterns = SOLE_IMPORTERS.filter((one) => one.file !== file).map(({ group, importNames, message }) => ({ group, importNames, message }));
  const paths = launcher ? [] : ['child_process', 'node:child_process'].map((name) => ({ name, message: CHILD_PROCESS_MESSAGE }));
  const syntax = launcher ? [] : [
    { selector: `ImportExpression[source.value=/${CHILD_PROCESS}/]`, message: CHILD_PROCESS_MESSAGE },
    { selector: `ImportExpression > TemplateLiteral.source[expressions.length=0][quasis.0.value.raw=/${CHILD_PROCESS}/]`, message: CHILD_PROCESS_MESSAGE },
    { selector: `CallExpression[callee.name='require'][arguments.0.value=/${CHILD_PROCESS}/]`, message: CHILD_PROCESS_MESSAGE },
  ];
  return {
    'no-restricted-imports': ['error', { paths, patterns }],
    ...(syntax.length > 0 ? { 'no-restricted-syntax': ['error', ...syntax] } : {}),
  };
}

/** The import bans as config blocks: one for the code at large, one per sanctioned file. Tests are left out: they drive these modules. */
function oneRoadIn() {
  const special = ['src/processLauncher.ts', ...SOLE_IMPORTERS.map((one) => one.file)];
  return [
    { files: CODE, ignores: ['src/test/**', ...special], rules: bansFor('') },
    ...special.map((file) => ({ files: [file], rules: bansFor(file) })),
  ];
}

export default tseslint.config(
  {
    // `out/` is compiled output, the `.mjs` scripts are not in the TypeScript project, and
    // `src/generated/` is written by `prepare-gate.mjs` during the build.
    ignores: ['out/**', 'dist/**', 'node_modules/**', 'scripts/**', 'src/generated/**'],
  },
  {
    // A disable that has stopped being needed is an exemption nobody granted: once a refactor makes
    // it unnecessary, the stale marker keeps exempting the code silently. Making that an error turns
    // "remove it when it no longer applies" from prose into a check.
    linterOptions: { reportUnusedDisableDirectives: 'error' },
  },
  js.configs.recommended,
  ...tseslint.configs.recommended,
  {
    // `shell/` is the thin entry and its modules (v2 E2): held to the same rules as `src/`, with its own tsconfig (`shell/tsconfig.json`); `pages/` is the browser code of the pages
    // built on the kit (v2 epoch 4 E4), with `pages/tsconfig.json`.
    files: ['src/**/*.ts', 'shell/**/*.ts', 'pages/**/*.ts'],
    languageOptions: {
      parserOptions: { projectService: true, tsconfigRootDir: import.meta.dirname },
    },
    rules: {
      // `node:test`'s `test`/`it`/`describe` return a promise BY DESIGN and are not meant to be
      // awaited — without this exemption the rule reports 3,544 times in `src/test` and says nothing
      // about any of them. Naming the package rather than the identifier means a local function
      // called `test` is still checked.
      '@typescript-eslint/no-floating-promises': ['error', {
        allowForKnownSafeCalls: [
          {
            from: 'package',
            package: 'node:test',
            name: ['test', 'it', 'describe', 'suite', 'before', 'after', 'beforeEach', 'afterEach'],
          },
        ],
      }],
      // A leading underscore is this codebase's existing way of saying "bound and deliberately
      // unused" — `_`, `_done`, `_gone`. Encoding that here is reading the convention off the source
      // rather than asking four call sites to change to suit a default.
      '@typescript-eslint/no-unused-vars': ['error', {
        argsIgnorePattern: '^_',
        varsIgnorePattern: '^_',
        caughtErrorsIgnorePattern: '^_',
        // `const { run, ...rest } = record` binds `run` for the sole purpose of leaving it OUT of
        // `rest`. That is the idiom, not an oversight — and it is the one thing spelling these
        // options out turned off, because the base rule's default for it is `false`.
        ignoreRestSiblings: true,
      }],

      // Free where it counts: the extension does not build code at runtime and never should, and
      // measured across `src`, every one of the twenty-four `new Function` sites is in a TEST, where
      // it is how a page script gets executed at all. So the guard is real in production and off in
      // the tests, rather than nine decorative `eslint-disable` comments for a rule nobody enabled.
      'no-new-func': 'error',

      'max-lines': ['error', { max: 800, skipBlankLines: false, skipComments: false }],
      complexity: ['error', 4],
      'max-lines-per-function': ['error', 50],
    },
  },
  // ONE ROAD IN, per import. These were source scans in the tests; the linter holds them now. Flat config REPLACES a rule's options
  // per file rather than merging them, so each file that is allowed one import gets its own block with the other bans, and these
  // blocks come before the entry's firewall below, which replaces them for its five files with its stricter list.
  ...oneRoadIn(),
  {
    // THE ENTRY'S FIREWALL, source half (v2 extension.md § 2). The five files that make `dist/extension.js` (entry, lazy, ids, measure, startMarks) may import `vscode`,
    // `node:path` and each other, and nothing else: no `fs`, no process, no network, nothing under `src/`. The regex bans every
    // specifier except those. `scripts/entry-firewall.mjs` is the other half: it reads what esbuild actually bundled, which
    // also catches a `require()` this rule cannot see.
    files: ['shell/entry.ts', 'shell/lazy.ts', 'shell/ids.ts', 'shell/measure.ts', 'shell/startMarks.ts'],
    rules: {
      'no-restricted-imports': ['error', {
        patterns: [{
          regex: '^(?!(vscode|node:path|\\./(entry|lazy|ids|measure|startMarks))$)',
          message: 'The shell entry may import only vscode, node:path and its own siblings (entry, lazy, ids, measure, startMarks); load anything else lazily from a module.',
        }],
      }],
    },
  },
  {
    // `lazy.ts` is the one file that calls `require`, and with a computed path: that is what loading a module lazily IS.
    // The entry and the ids may not call it at all.
    files: ['shell/entry.ts', 'shell/ids.ts', 'shell/measure.ts', 'shell/startMarks.ts'],
    rules: { 'no-restricted-globals': ['error', { name: 'require', message: 'Only shell/lazy.ts loads modules.' }] },
  },
  {
    files: ['shell/lazy.ts'],
    rules: { '@typescript-eslint/no-require-imports': 'off' },
  },
  {
    // Tests narrate: one file holds one scenario end to end, and splitting it to satisfy a line count
    // hides the story the test exists to tell. And a test page script is executed by `new Function`,
    // which is the only way to run one outside a webview.
    files: ['src/test/**/*.ts'],
    rules: {
      'max-lines': 'off',
      'no-new-func': 'off',
      // One scenario told end to end is one function, and the assertions are the story. Splitting a
      // test to satisfy a line count hides what it exists to say — the same argument as `max-lines`
      // above, one level down.
      complexity: 'off',
      'max-lines-per-function': 'off',
    },
  },
  {
    // The `.test.mjs` files are node scripts, not part of the TypeScript program: they get node's
    // globals and none of the type-aware rules, which have no program to consult for them.
    files: ['**/*.mjs'],
    languageOptions: { globals: globals.node },
  },
);
