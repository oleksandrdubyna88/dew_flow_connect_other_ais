import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { catalogHtml } from '../catalogPage';
import { panelState, withoutSeq } from './panelPageHarness';
import { Node, runPageHtml } from './pageScriptHarness';

/**
 * The Settings page, RUN (research/PLAN_one_model_catalog.md, E3.1): six tabs and their sub-tabs, one place held by
 * the host, and the one confirm dialog. Every assertion watches the page's own
 * script over nodes read OUT OF its own markup.
 */

const state = () => panelState('reviewers');

/** A dialog as the page's script uses one: it opens modally and closes. */
class Dialog extends Node {
  open = false;
  textContent = '';

  showModal(): void {
    this.open = true;
  }

  close(): void {
    this.open = false;
  }
}

interface Running {
  readonly tabs: readonly Node[];
  readonly panes: readonly Node[];
  readonly page: ReturnType<typeof runPageHtml>;
  readonly dialog: Dialog;
  readonly go: Dialog;
  readonly keep: Dialog;
}

/** Every strip's tabs, each under a node for its strip — so the arrow keys move within ONE strip, as on the page. */
function tabsOf(html: string): Node[] {
  return [...html.matchAll(/<div class="tabs" role="tablist"[^>]* data-strip="([^"]+)">([\s\S]*?)<\/div>/g)].flatMap(([, strip, buttons]) => {
    const parent = new Node({ strip: strip! }, 'DIV');

    return [...buttons!.matchAll(/data-tab="([^"]+)"/g)].map((found) => new Node({ tab: found[1]! }, 'BUTTON').under(parent));
  });
}

function panesOf(html: string): Node[] {
  return [...html.matchAll(/<(?:section|div) [^>]*data-pane="([^"]+)"[^>]*>/g)].map((found) => {
    const pane = new Node({ pane: found[1]! }, 'SECTION');
    pane.hidden = / hidden>$/.test(found[0]);

    return pane;
  });
}

function run(place: string, asks: readonly Node[] = []): Running {
  const html = catalogHtml(state(), 'test-nonce', place);
  const tabs = tabsOf(html);
  const panes = panesOf(html);
  const dialog = new Dialog({}, 'DIALOG');
  const go = new Dialog({}, 'BUTTON');
  const keep = new Dialog({}, 'BUTTON');
  const page = runPageHtml(html, {
    '[data-tab]': tabs,
    '[data-pane]': panes,
    '#confirm-dialog': [dialog],
    '#confirm-title': [new Dialog({}, 'H2')],
    '#confirm-body': [new Dialog({}, 'P')],
    '#confirm-go': [go],
    '#confirm-keep': [keep],
    '[data-asks]': asks,
  });

  return { tabs, panes, page, dialog, go, keep };
}

test('a button that asks opens the one dialog and sends nothing until the action button is pressed', () => {
  const asks = new Node({ asks: 'removeVendor', id: 'codex-2', askTitle: 'Remove codex-2?', askBody: 'b', askAction: 'Remove', askDanger: 'true' }, 'BUTTON');
  const running = run('models', [asks]);

  running.page.fire('click', asks);
  assert.equal(running.dialog.open, true, 'the dialog did not open');
  assert.equal(running.go.textContent, 'Remove');
  assert.equal(running.go.className, 'primary danger');
  assert.deepEqual(running.page.posted.filter((m) => m['type'] === 'command'), [], 'nothing is sent on the first click');

  running.go.click();

  assert.equal(running.dialog.open, false);
  assert.deepEqual(running.page.posted.filter((m) => m['type'] === 'command').map(withoutSeq), [{ type: 'command', command: 'removeVendor', id: 'codex-2' }]);
});
