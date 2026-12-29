import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { ChatCatalog, chatProvidersFrom, chatProvidersFromPresets, legacyPick, modelToRun, resolveChatPick } from '../chatModels';
import { chatRunSpec } from '../chatPresets';
import { Vendor } from '../vendors';
import { requestBody } from '../remoteAsk';
import { serverVendorOf } from '../teamServers';

/**
 * Provider first, then model — and the provider is a ROW.
 *
 * <p><b>That is the whole design, and it was not the plan's.</b> The plan recommended resolving a
 * chosen runtime to "the first enabled row of that runtime". Three vendors' reviewers rejected that
 * independently on one round: two `codex` rows with different executables, prices or base URLs are
 * two different backends, and picking whichever comes first is a coin toss that bills the wrong one
 * with nothing on screen saying which. A fourth finding extended it to Team servers, where one
 * server hosts several vendor rows (`<server>-codex`, `<server>-claude`) and a server id alone
 * cannot say which vendor is to answer.</p>
 *
 * <p>So a provider IS a configured vendor row, local and remote alike, and resolution is a lookup by
 * row id rather than a search by runtime. Nothing here is ambiguous because nothing here searches.</p>
 */

function vendor(over: Partial<Vendor> = {}): Vendor {
  return {
    id: 'antigravity',
    runtime: 'antigravity',
    model: 'gemini-3.7-flash-high',
    enabled: true,
    plan: true,
    code: true,
    baseUrl: '',
    executablePath: '',
    pricePerMillionIn: 0,
    pricePerMillionOut: 0,
    ...over,
  };
}

const CATALOG: ChatCatalog = {
  discoveredCodex: [{ id: 'gpt-5.2', label: 'gpt-5.2' }, { id: 'gpt-5.2-mini', label: 'gpt-5.2-mini' }],
  discoveredAgy: [{ id: 'gemini-3.7-flash-high', label: 'gemini-3.7-flash-high' }],
  teamServers: [],
};

test('a model valid under ANOTHER provider is refused, because the pair is checked as a pair', () => {
  // The security half. A stale or tampered choice of a Claude model against the `agy` row would
  // otherwise pass a model-only membership check and route a Claude model through the wrong CLI,
  // which `vendor-routing.md` forbids by name. (codex, the plan round.)
  const vendors = [
    vendor({ id: 'claude', runtime: 'claude', model: 'sonnet' }),
    vendor({ id: 'agy', runtime: 'antigravity', model: 'gemini-3.7-flash-high' }),
  ];
  const list = chatProvidersFrom(vendors, CATALOG);

  const picked = resolveChatPick(vendors, list, 'agy', 'sonnet');

  assert.strictEqual(picked.ok, false, 'a model this provider does not offer must not resolve');
  // The WHOLE sentence. A refusal that merely mentions the model would still pass while a low-level
  // message replaced the short, actionable one a person is meant to read. (CodeRabbit, PR #200.)
  assert.strictEqual(
    picked.ok === false ? picked.refusal : '',
    'agy does not offer sonnet',
    'the refusal is no longer the short sentence this feature owns',
  );
});

test('an empty setting IS the first provider that can answer, which is what the picker promises', () => {
  // THE GUARANTEE CHANGED, because the old one was never kept. This test used to assert the SHAPE
  // `{providerId: '', ...}` under the title "so the first provider can answer as it always did" — and
  // nothing downstream made that true: `resolveChatPick(vendors, list, '', '')` finds no provider
  // with an empty id and refuses with `" is not a model this conversation can be sent to any more"`,
  // a sentence with a leading space and no name in it. `coai.chatModel` is EMPTY by default and the
  // panel labels that option "The first one that can answer", so a fresh installation pressing the
  // keybinding got that refusal. Found by the code round (gemini) while it was asking a narrower
  // question about `chatModelName`.
  const vendors = [
    vendor({ id: 'codex', runtime: 'codex', model: 'gpt-5.2' }),
    vendor({ id: 'agy', runtime: 'antigravity', model: 'gemini-3.7-flash-high' }),
  ];
  const list = chatProvidersFrom(vendors, CATALOG);

  assert.deepStrictEqual(legacyPick(list, vendors, ''), { providerId: 'codex', modelId: 'gpt-5.2', candidates: [] });
  assert.strictEqual(resolveChatPick(vendors, list, 'codex', 'gpt-5.2').ok, true, 'the resolved pair is still refused');
});

test('a model of ANOTHER vendor is not offered by this provider — vendor-routing.md is MANDATORY', () => {
  // The antigravity subscription bundles Gemini, Claude and GPT-OSS behind one CLI, so
  // `claude-sonnet-4-6` is selectable there — and `vendor-routing.md` forbids selecting it there by
  // name: the same model sits on an unlimited Claude subscription while every agy call is drawn
  // against a quota that is neither unlimited nor cheap. That rule cost three cells of the
  // 2026-09-01 comparison campaign to learn, and the waste was invisible in the results.
  const vendors = [vendor({ id: 'agy', runtime: 'antigravity', model: 'gemini-3.7-flash-high' })];
  const list = chatProvidersFrom(vendors, {
    ...CATALOG,
    discoveredAgy: [
      { id: 'gemini-3.8-flash-low', label: 'Gemini 3.8 Flash (Low)' },
      { id: 'claude-sonnet-4-6', label: 'Claude Sonnet 4.6 (Thinking)' },
    ],
  });
  const offered = list.providers[0]!.models.map((one) => one.id);

  assert.ok(offered.includes('gemini-3.8-flash-low'), 'the row lost the models it is actually for');
  assert.ok(!offered.includes('claude-sonnet-4-6'), 'a Claude model is offered through agy, which the routing rule forbids');
});

/**
 * What actually goes on the wire for a resolved Team-server pick.
 *
 * <p>The gate refused a contract case that only asserts the server ACCEPTS the request, and it was
 * right: a request can be accepted while the field is missing, empty, or carrying the prefixed row
 * id, and a stricter server would then reject it later for a reason nobody could trace. So the VALUE
 * is asserted, at the point where the row becomes the payload, for both ways the value can be
 * arrived at. (codex, gemini and the local reviewer, the plan round.)</p>
 *
 * <p>This is the field this family lost once for three releases, with both suites green.</p>
 */

test('a resolved remote pick puts the server\u2019s own vendor name on the wire, when the row records one', () => {
  const row = vendor({ id: 'srv1-codex', runtime: 'remote', model: 'gpt-5.2', remoteVendor: 'codex' });

  const body = requestBody(serverVendorOf(row, 'srv1'), 'gpt-5.3', 'explain this', 60);

  assert.strictEqual(body['vendor'], 'codex', 'the wire carries the vendor name, never the row id');
  assert.strictEqual(body['model'], 'gpt-5.3', 'and the CHOSEN model, not the row\u2019s configured one');
});

test('a model that was ASKED for and is not offered is REFUSED by name, never swapped', () => {
  const models = [{ id: 'a', label: 'A' }];
  const answer = modelToRun(models, 'gone', 'a');

  // The WHOLE sentence, not merely that there was one: a refusal a person cannot act on is the thing
  // this rule exists to replace, and a lower-level message could take its place without failing a
  // test that only checked the status. (CodeRabbit, PR #200.)
  assert.deepStrictEqual(answer, {
    ok: false,
    refusal: 'gone is not one of the models this reviewer offers any more.',
  });
});

/**
 * A saved value from BEFORE the chat had its own models must not end in a nameless refusal.
 *
 * <p>Reported 2026-09-11, with the toast in the screenshot: `" is not a model this conversation can
 * be sent to any more"` — a leading space and no name, because the name it was built from was an
 * empty string. `coai.chatModel` still held a reviewer ROW id, which after the architecture change
 * names nothing in this feature's world: `legacyPick` could resolve it to neither a provider nor a
 * model, answered with an empty provider, and `resolveChatPick` built a sentence out of it.</p>
 *
 * <p>Two rules, and the second one is the general guard: a value that names nothing HERE is not a
 * choice at all, so the first saved model answers, exactly as an empty setting does; and no refusal
 * is ever built from an empty name.</p>
 */
test('a saved reviewer id names nothing here, so the first saved model answers', () => {
  const presets = [
    { id: 'p1', name: 'Terra', main: false, runtime: 'codex' as const, model: 'gpt-5.6-terra', executablePath: '', baseUrl: '' },
    { id: 'p2', name: 'Fast', main: false, runtime: 'codex' as const, model: 'gpt-5.2-mini', executablePath: '', baseUrl: '' },
  ];
  const list = chatProvidersFromPresets(presets, CATALOG);
  const specs = presets.map(chatRunSpec);

  assert.deepStrictEqual(legacyPick(list, specs, 'gemini'), { providerId: 'p1', modelId: 'gpt-5.6-terra', candidates: [] });
});
