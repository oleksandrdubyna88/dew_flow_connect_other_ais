import { jsonForScript } from './webviewHtml';

/**
 * The part of the Settings page's script that shows a page of the kit inside a tab (research/PLAN_settings_tabs.md, D2 and D5): a pane that names a `data-module` is an empty root until the tab is
 * first shown; then the page's bundle (`dist/pages/<id>.js`) and the two stylesheets are loaded, and the bundle's `mount` is called with the connection of THAT attempt.
 *
 * <p>It is a FACTORY, `createEmbeddedHost(env)`, so a test runs it against a DOM with the browser's pieces handed in (`env`): nothing here reads a global. {@link embeddedScript} is the factory and
 * the one call that wires it to the real document.</p>
 *
 * <p><b>The load state of a module</b> is `idle | loading | mounted | failed`, held here and never in the markup. A trigger (a tab shown, the Retry button) acts only in `idle` and `failed`.
 * `mounted` is set only after `mount` returned. Every attempt has a number and a timeout; a callback of an older attempt changes nothing. Each shared asset (the page's script, `kit.css`,
 * `pages.css`) has a state of its own, so a failed one is made again and a loaded one is never made twice, and `mount` is called only when every asset of the attempt has loaded.</p>
 *
 * <p><b>The connection</b> of an attempt is `{ post, onMessage, save, dispose }`. `dispose` removes its listeners and silences it; it runs when `mount` throws, when the attempt times out, when the
 * host says the module failed and when the document goes away. `save(record)` merges into `embedded[id]` of the webview's saved state and touches nothing else in it.</p>
 */

/** The longest one attempt to load a module may take, in milliseconds. */
export const LOAD_MS = 15_000;

/** The factory opens: the pieces of the browser it is handed. */
const opening = (): string => `
  function createEmbeddedHost(env) {
    const doc = env.doc;
    const win = env.win;
    const api = env.api;
    const assets = {};
    const modules = {};
    const headOf = () => doc.head || doc.body;
`;

/** Who is the host, and the shared asset loader. */
const hostCheck = (): string => `
    // As pages/connect.ts used to read it from the editor's own webview host: a genuine message has the page's own origin and comes from the outer frame — neither null nor this window — and
    // a frame whose origin is the opaque 'null' has no genuine message, since every opaque frame has that origin.
    function isHost(event) {
      return event.origin === win.origin && win.origin !== 'null' && event.source !== null && event.source !== undefined && event.source !== win;
    }

    function settle(record, ok) {
      const waiting = record.waiting.splice(0);
      for (const waiter of waiting) { waiter.done(ok); }
    }

    function dropElement(element) {
      if (element && typeof element.remove === 'function') { element.remove(); }
    }

    // One shared asset: loaded once, made again after a failure, awaited by every attempt that needs it. A waiter is { module, attempt, done }: it is live while that attempt of that module is still loading.
    function loadAsset(name, kind, waiter) {
      let record = assets[name];
      if (record && record.state === 'loaded') { waiter.done(true); return; }
      if (!record || record.state === 'failed') {
        record = { state: 'loading', element: null, waiting: [] };
        assets[name] = record;
        const made = record;
        const element = doc.createElement(kind === 'script' ? 'script' : 'link');
        if (kind === 'script') {
          element.setAttribute('src', env.base + '/' + name);
        } else {
          element.setAttribute('rel', 'stylesheet');
          element.setAttribute('href', env.base + '/' + name);
        }
        made.element = element;
        element.onload = () => { if (assets[name] === made && made.element === element) { made.state = 'loaded'; settle(made, true); } };
        element.onerror = () => {
          if (assets[name] === made && made.element === element) { made.state = 'failed'; dropElement(element); settle(made, false); }
        };
        headOf().appendChild(element);
      }
      record.waiting.push(waiter);
    }`;

/** The connection of one mount attempt. */
const connection = (): string => `
    function savedOf(id) {
      const state = api.getState();
      return state && state.embedded ? state.embedded[id] : undefined;
    }

    // The connection of one mount attempt.
    function connectionFor(module) {
      let live = true;
      const listeners = [];
      const onWindow = (event) => {
        const data = event.data;
        if (!live || !isHost(event) || !data || data.type !== 'embedded' || data.page !== module.id || data.failed === true) { return; }
        for (const listener of listeners.slice()) { listener(data.message); }
      };
      win.addEventListener('message', onWindow);
      return {
        post: (message) => { if (live) { api.postMessage({ type: 'embedded', page: module.id, message }); } },
        onMessage: (listener) => { if (live) { listeners.push(listener); } },
        save: (record) => {
          if (!live) { return; }
          const state = api.getState() || {};
          const all = Object.assign({}, state.embedded);
          const mine = Object.assign({}, all[module.id]);
          for (const key of Object.keys(record)) {
            if (record[key] === null) { delete mine[key]; } else { mine[key] = record[key]; }
          }
          all[module.id] = mine;
          api.setState(Object.assign({}, state, { embedded: all }));
        },
        dispose: () => {
          live = false;
          listeners.length = 0;
          if (typeof win.removeEventListener === 'function') { win.removeEventListener('message', onWindow); }
        },
      };
    }
`;

/** The error pane and the end of an attempt in failed. */
const view = (): string => `
    function showError(module, reason) {
      module.root.textContent = '';
      const sentence = doc.createElement('p');
      sentence.setAttribute('role', 'alert');
      sentence.textContent = 'The ' + module.id + ' tab could not be shown: ' + reason + '.';
      const retry = doc.createElement('button');
      retry.setAttribute('type', 'button');
      retry.setAttribute('data-embedded-retry', module.id);
      retry.textContent = 'Retry';
      retry.addEventListener('click', () => { if (module.state === 'failed') { begin(module); } });
      module.root.appendChild(sentence);
      module.root.appendChild(retry);
    }

    // An asset this module's attempt was waiting for, that nobody else waits for any more, is taken away so a late answer finds nothing to change; one another module still waits for stays loading.
    function abandonAssets(module) {
      for (const name of module.names) {
        const record = assets[name];
        if (!record || record.state !== 'loading') { continue; }
        record.waiting = record.waiting.filter((waiter) => waiter.module.state === 'loading' && waiter.module.attempt === waiter.attempt);
        if (record.waiting.length === 0) { dropElement(record.element); record.element = null; record.state = 'failed'; }
      }
    }

    // Ends the attempt in 'failed'. What only this attempt waited for is abandoned (a timeout, an asset that failed, the host's word): else a Retry would wait on a request nobody is watching.
    function fail(module, reason, abandon) {
      env.clearTimeout(module.timer);
      if (module.connection) { module.connection.dispose(); module.connection = null; }
      module.state = 'failed';
      module.attempt += 1;
      if (abandon) { abandonAssets(module); }
      showError(module, reason);
    }
`;

/** Mounting and beginning an attempt. */
const mounting = (): string => `
    function mount(module) {
      env.clearTimeout(module.timer);
      const entry = win.coaiEmbedded && win.coaiEmbedded[module.id];
      if (!entry || typeof entry.mount !== 'function') { fail(module, 'its script did not register the page', false); return; }
      module.root.textContent = '';
      const connection = connectionFor(module);
      module.connection = connection;
      try {
        entry.mount(module.root, connection, savedOf(module.id));
      } catch (error) {
        fail(module, 'it stopped while starting (' + (error && error.message ? error.message : String(error)) + ')', false);
        return;
      }
      module.state = 'mounted';
    }

    function begin(module) {
      module.state = 'loading';
      module.attempt += 1;
      const attempt = module.attempt;
      module.root.textContent = '';
      const waiting = doc.createElement('p');
      waiting.setAttribute('role', 'status');
      waiting.textContent = 'Loading…';
      module.root.appendChild(waiting);
      if (!env.base) { fail(module, 'the extension gave this page no address for its files', false); return; }
      const needed = [['kit.css', 'link'], ['pages.css', 'link'], [module.id + '.js', 'script']];
      module.names = needed.map((one) => one[0]);
      let left = needed.length;
      module.timer = env.setTimeout(() => {
        if (module.state === 'loading' && module.attempt === attempt) { fail(module, 'it did not finish loading in ' + Math.round(env.loadMs / 1000) + ' seconds', true); }
      }, env.loadMs);
      for (const one of needed) {
        loadAsset(one[0], one[1], { module, attempt, done: (ok) => {
          if (module.state !== 'loading' || module.attempt !== attempt) { return; }
          if (!ok) { fail(module, one[0] + ' could not be loaded', true); return; }
          left -= 1;
          if (left === 0) { mount(module); }
        } });
      }
    }
`;

/** The modules of the page, the host's own messages and the one answer. */
const modules = (): string => `
    function moduleFor(element) {
      const id = element.getAttribute('data-module');
      if (!modules[id]) {
        const root = doc.createElement('div');
        element.appendChild(root);
        modules[id] = { id, root, state: 'idle', attempt: 0, timer: null, connection: null, names: [] };
      }
      return modules[id];
    }

    // The host says a module's page failed on its side (the pages module could not be loaded): the page is taken down and the pane says so.
    win.addEventListener('message', (event) => {
      const data = event.data;
      if (!isHost(event) || !data || data.type !== 'embedded' || data.failed !== true) { return; }
      const module = modules[data.page];
      if (module && (module.state === 'mounted' || module.state === 'loading')) {
        fail(module, typeof data.text === 'string' ? data.text : 'the extension could not serve it', module.state === 'loading');
      }
    });
    win.addEventListener('pagehide', () => {
      for (const id of Object.keys(modules)) {
        if (modules[id].connection) { modules[id].connection.dispose(); modules[id].connection = null; }
      }
    });

    return {
      show: (place) => {
        for (const element of doc.querySelectorAll('[data-module]')) {
          const pane = element.closest('[data-pane]');
          if (!pane || pane.getAttribute('data-pane') !== place) { continue; }
          const module = moduleFor(element);
          if (module.state === 'idle' || module.state === 'failed') { begin(module); }
        }
      },
    };
  }`;

/** The factory, as the source of a script: `createEmbeddedHost(env)` answers `{ show(place) }`. */
export function embeddedFactory(): string {
  return [opening(), hostCheck(), connection(), view(), mounting(), modules()].join('');
}

/**
 * The factory and its one call, for the Settings page's script (`document`, `window` and `vscode` are the page's own). `embeddedShow(place)` is what `showPlace` calls; `base` is the webview address
 * of \`dist/pages\` ('' when the host gave none, which fails a module tab with a sentence rather than loading nothing in silence).
 */
export function embeddedScript(base: string): string {
  return `${embeddedFactory()}
  const embeddedHost = createEmbeddedHost({
    doc: document, win: window, api: vscode, base: ${jsonForScript(base)}, loadMs: ${LOAD_MS},
    setTimeout: (run, ms) => setTimeout(run, ms), clearTimeout: (id) => clearTimeout(id),
  });
  function embeddedShow(place) { embeddedHost.show(place); }`;
}
