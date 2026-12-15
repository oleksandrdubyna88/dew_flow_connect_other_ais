import { jsonForScript } from '../../webviewHtml';
import { Cdp, listTargets, type CdpMessage } from './cdp';

/**
 * Drives one page inside a webview of the REAL editor through its remote-debugging port: finds the document that holds a marker, runs script in it, and
 * presses real keys (`Input.dispatchKeyEvent`). The extension-host API has no call that does any of this, which is why the typing scenario is built on it.
 *
 * <p>A VS Code webview is an iframe inside an iframe of the workbench page, and whether the browser keeps it in the workbench's process or in one of its own
 * is the browser's business. So nothing here assumes: every listed target is connected, every child target is attached through `Target.setAutoAttach` with
 * `flatten`, every execution context is remembered, and a document is FOUND by asking each one whether it holds the marker. Contexts come and go with every
 * repaint (the page is replaced whole), so a document is found again for every call.</p>
 */

interface Where {
  readonly cdp: Cdp;
  /** Which connection: two top-level targets have contexts of the same numbers, and must not overwrite or clear each other. */
  readonly connection: number;
  readonly session: string | undefined;
  readonly context: number;
}

const wait = (ms: number): Promise<void> => new Promise((wake) => setTimeout(wake, ms));

export class WebviewDriver {
  private readonly contexts = new Map<string, Where>();

  private readonly connections: Cdp[] = [];

  private constructor() {}

  /** Connects to the editor's port, or says why it cannot, within `ms`. */
  static async open(port: number, ms = 60_000): Promise<WebviewDriver> {
    const deadline = Date.now() + ms;
    let lastReason = 'no target was listed';
    while (Date.now() < deadline) {
      const driver = new WebviewDriver();
      try {
        if (await driver.connectAll(port)) {
          return driver;
        }
      } catch (error) {
        lastReason = error instanceof Error ? error.message : String(error);
      }
      // Whatever was opened before a later target failed is closed before the next try, and before the final error.
      driver.close();
      await wait(500);
    }
    throw new Error(`no debuggable page on 127.0.0.1:${port} within ${Math.round(ms / 1000)}s (${lastReason}): did the editor honour --remote-debugging-port?`);
  }

  /** Every listed page and iframe target connected; false while no page is listed yet. */
  private async connectAll(port: number): Promise<boolean> {
    const targets = (await listTargets(port)).filter((one) => one.webSocketDebuggerUrl !== undefined && (one.type === 'page' || one.type === 'iframe'));
    if (!targets.some((one) => one.type === 'page')) {
      return false;
    }
    for (const target of targets) {
      await this.attach(await Cdp.connect(target.webSocketDebuggerUrl ?? ''), undefined, this.connections.length);
    }

    return true;
  }

  close(): void {
    this.connections.forEach((one) => { one.close(); });
    this.connections.length = 0;
    this.contexts.clear();
  }

  /** Runs `expression` in the document that holds `marker` (a selector), found now; its value comes back as JSON. */
  async evaluate<T>(marker: string, expression: string, ms = 30_000): Promise<T> {
    const where = await this.find(marker, ms);
    const answer = await where.cdp.send('Runtime.evaluate', { expression, contextId: where.context, returnByValue: true, awaitPromise: true }, where.session);
    const failed = answer['exceptionDetails'] as { exception?: { description?: string }; text?: string } | undefined;
    if (failed !== undefined) {
      throw new Error(`the page refused the script: ${failed.exception?.description ?? failed.text ?? 'unknown'}`);
    }

    return (answer['result'] as { value: T }).value;
  }

  /** Types `text` as key presses, one per character. There is no other road: keys that reach nothing are the scenario's failure to report. */
  async type(marker: string, text: string): Promise<void> {
    const where = await this.find(marker, 30_000);
    for (const character of text) {
      await where.cdp.send('Input.dispatchKeyEvent', { type: 'keyDown', key: character, text: character, unmodifiedText: character }, where.session);
      await where.cdp.send('Input.dispatchKeyEvent', { type: 'keyUp', key: character }, where.session);
    }
  }

  /** The document that holds `marker`, asked of every context there is; it may be a moment in coming, and in coming back after a repaint. */
  private async find(marker: string, ms: number): Promise<Where> {
    const deadline = Date.now() + ms;
    const probe = `!!document.querySelector(${jsonForScript(marker)})`;
    for (;;) {
      for (const where of [...this.contexts.values()]) {
        if (await this.holds(where, probe)) {
          return where;
        }
      }
      if (Date.now() >= deadline) {
        throw new Error(`no document in the editor holds ${marker} (waited ${Math.round(ms / 1000)}s; ${this.contexts.size} contexts were looked at)`);
      }
      await wait(200);
    }
  }

  private async holds(where: Where, probe: string): Promise<boolean> {
    try {
      const answer = await where.cdp.send('Runtime.evaluate', { expression: probe, contextId: where.context, returnByValue: true }, where.session, 5000);

      return (answer['result'] as { value?: unknown }).value === true;
    } catch {
      return false;
    }
  }

  /** One connection or one attached session: contexts remembered, children attached, the page made to believe it has focus. */
  private async attach(cdp: Cdp, session: string | undefined, connection: number): Promise<void> {
    if (session === undefined) {
      this.connections.push(cdp);
      cdp.onEvent((message) => { this.heard(cdp, connection, message); });
    }
    await cdp.send('Runtime.enable', {}, session);
    await cdp.send('Emulation.setFocusEmulationEnabled', { enabled: true }, session).catch(() => undefined);
    await cdp.send('Target.setAutoAttach', { autoAttach: true, waitForDebuggerOnStart: false, flatten: true }, session).catch(() => undefined);
  }

  private heard(cdp: Cdp, connection: number, message: CdpMessage): void {
    const session = message.sessionId;
    const prefix = `${connection}:${String(session)}:`;
    const params = message.params ?? {};
    if (message.method === 'Runtime.executionContextCreated') {
      const context = (params['context'] as { id: number }).id;
      this.contexts.set(`${prefix}${context}`, { cdp, connection, session, context });
    } else if (message.method === 'Runtime.executionContextDestroyed') {
      this.contexts.delete(`${prefix}${String(params['executionContextId'])}`);
    } else if (message.method === 'Runtime.executionContextsCleared') {
      [...this.contexts.keys()].filter((key) => key.startsWith(prefix)).forEach((key) => { this.contexts.delete(key); });
    } else if (message.method === 'Target.attachedToTarget') {
      void this.attach(cdp, params['sessionId'] as string, connection).catch(() => undefined);
    }
  }
}
