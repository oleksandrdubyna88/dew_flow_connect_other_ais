import * as crypto from 'node:crypto';
import * as http from 'node:http';
import type { Duplex } from 'node:stream';

/**
 * A Chrome DevTools protocol connection with nothing but Node's own modules (`research/PLAN_typing_keeps_the_text.md`: the one thing
 * the extension-host API cannot do is press a key in a webview, and the editor is Electron, so its remote-debugging port can).
 *
 * <p>No `ws` package and no global `WebSocket`: the extension host's Node may not have one (Node 20 has it behind a flag), and a new
 * dependency for one scenario is a cost this repository does not pay. A WebSocket client is a handshake and two frame shapes, small
 * enough to be read here and tested against a server of the test's own (`cdpClient.test.ts`).</p>
 */

/** A message of the protocol, as it arrives: a reply (`id`) or an event (`method`). */
export interface CdpMessage {
  readonly id?: number;
  readonly method?: string;
  readonly params?: Record<string, unknown>;
  readonly result?: Record<string, unknown>;
  readonly error?: { readonly message?: string };
  readonly sessionId?: string;
}

/** The text frames of a byte stream, assembled; the rest of a frame waits for more bytes. */
export class FrameReader {
  private buffer = Buffer.alloc(0);

  private partial: Buffer[] = [];

  /** Takes bytes; answers the complete text messages, and pings and closes through `control`. */
  push(bytes: Buffer, control: (opcode: number, payload: Buffer) => void): string[] {
    this.buffer = Buffer.concat([this.buffer, bytes]);
    const messages: string[] = [];
    for (let frame = this.take(); frame !== undefined; frame = this.take()) {
      if (frame.opcode >= 8) {
        control(frame.opcode, frame.payload);
        continue;
      }
      this.partial.push(frame.payload);
      if (frame.fin) {
        messages.push(Buffer.concat(this.partial).toString('utf8'));
        this.partial = [];
      }
    }

    return messages;
  }

  /** One whole frame off the front of the buffer, or nothing while it is not all here. */
  private take(): { readonly fin: boolean; readonly opcode: number; readonly payload: Buffer } | undefined {
    const head = this.buffer;
    if (head.length < 2) {
      return undefined;
    }
    const masked = (head[1]! & 0x80) !== 0;
    const small = head[1]! & 0x7f;
    const lengthBytes = small === 126 ? 2 : small === 127 ? 8 : 0;
    const offset = 2 + lengthBytes;
    if (head.length < offset + (masked ? 4 : 0)) {
      return undefined;
    }
    const length = lengthBytes === 0 ? small : Number(lengthBytes === 2 ? head.readUInt16BE(2) : head.readBigUInt64BE(2));
    const start = offset + (masked ? 4 : 0);
    if (head.length < start + length) {
      return undefined;
    }
    const payload = Buffer.from(head.subarray(start, start + length));
    if (masked) {
      const mask = head.subarray(offset, offset + 4);
      payload.forEach((byte, index) => { payload[index] = byte ^ mask[index % 4]!; });
    }
    const frame = { fin: (head[0]! & 0x80) !== 0, opcode: head[0]! & 0x0f, payload };
    this.buffer = Buffer.from(head.subarray(start + length));

    return frame;
  }
}

/** One frame, as a client sends it (always masked) or as a server does (never). */
export function frameOf(opcode: number, payload: Buffer, masked: boolean): Buffer {
  const length = payload.length;
  const head = length < 126 ? Buffer.from([0x80 | opcode, length]) : length < 65_536
    ? Buffer.from([0x80 | opcode, 126, length >> 8, length & 0xff])
    : Buffer.concat([Buffer.from([0x80 | opcode, 127]), (() => { const eight = Buffer.alloc(8); eight.writeBigUInt64BE(BigInt(length)); return eight; })()]);
  if (!masked) {
    return Buffer.concat([head, payload]);
  }
  const mask = crypto.randomBytes(4);
  head[1] = head[1]! | 0x80;

  return Buffer.concat([head, mask, Buffer.from(payload.map((byte, index) => byte ^ mask[index % 4]!))]);
}

type Waiter = { readonly resolve: (value: Record<string, unknown>) => void; readonly reject: (reason: Error) => void };

/** One open connection: `send` answers the reply of that command, events go to the listeners. */
export class Cdp {
  private next = 1;

  private readonly waiting = new Map<number, Waiter>();

  private readonly listeners = new Set<(message: CdpMessage) => void>();

  private closed = false;

  private constructor(private readonly socket: Duplex) {
    const reader = new FrameReader();
    socket.on('data', (bytes: Buffer) => {
      for (const text of reader.push(bytes, (opcode, payload) => { this.control(opcode, payload); })) {
        this.arrived(JSON.parse(text) as CdpMessage);
      }
    });
    socket.on('close', () => { this.ended(new Error('the debugging connection closed')); });
    socket.on('error', (error: Error) => { this.ended(error); });
  }

  /** Opens `ws://host:port/path`, or says why it could not, within `ms`. */
  static connect(url: string, ms = 10_000): Promise<Cdp> {
    const target = new URL(url);

    return new Promise<Cdp>((resolve, reject) => {
      const request = http.request({
        host: target.hostname,
        port: target.port,
        path: target.pathname + target.search,
        headers: { Connection: 'Upgrade', Upgrade: 'websocket', 'Sec-WebSocket-Version': '13', 'Sec-WebSocket-Key': crypto.randomBytes(16).toString('base64') },
        timeout: ms,
      });
      request.on('upgrade', (_reply, socket, head) => {
        // The timeout above bounds the handshake. A debugging connection is idle for as long as a scenario waits (31 s of focus, here).
        socket.setTimeout(0);
        const cdp = new Cdp(socket);
        if (head.length > 0) {
          socket.emit('data', head);
        }
        resolve(cdp);
      });
      request.on('response', (reply) => { reject(new Error(`${url} did not upgrade: HTTP ${String(reply.statusCode)}`)); });
      request.on('timeout', () => { request.destroy(new Error(`${url} did not answer within ${Math.round(ms / 1000)}s`)); });
      request.on('error', reject);
      request.end();
    });
  }

  /** A command and its reply, or the protocol's own words for why not; `ms` bounds the wait. */
  send(method: string, params: Record<string, unknown> = {}, sessionId?: string, ms = 15_000): Promise<Record<string, unknown>> {
    if (this.closed) {
      return Promise.reject(new Error(`${method}: the debugging connection is closed`));
    }
    const id = this.next++;
    const message = JSON.stringify({ id, method, params, ...(sessionId === undefined ? {} : { sessionId }) });

    return new Promise<Record<string, unknown>>((resolve, reject) => {
      const timer = setTimeout(() => { this.waiting.delete(id); reject(new Error(`${method}: no reply within ${Math.round(ms / 1000)}s`)); }, ms);
      this.waiting.set(id, {
        resolve: (value) => { clearTimeout(timer); resolve(value); },
        reject: (reason) => { clearTimeout(timer); reject(reason); },
      });
      this.socket.write(frameOf(1, Buffer.from(message, 'utf8'), true));
    });
  }

  /** Hears every message that is not a reply. */
  onEvent(listener: (message: CdpMessage) => void): void {
    this.listeners.add(listener);
  }

  close(): void {
    if (!this.closed) {
      this.socket.write(frameOf(8, Buffer.alloc(0), true));
      this.socket.end();
    }
    this.ended(new Error('closed'));
  }

  private control(opcode: number, payload: Buffer): void {
    if (opcode === 9) {
      this.socket.write(frameOf(10, payload, true));
    } else if (opcode === 8) {
      this.socket.end();
    }
  }

  private arrived(message: CdpMessage): void {
    const waiter = message.id === undefined ? undefined : this.waiting.get(message.id);
    if (waiter !== undefined && message.id !== undefined) {
      this.waiting.delete(message.id);
      if (message.error === undefined) {
        waiter.resolve(message.result ?? {});
      } else {
        waiter.reject(new Error(message.error.message ?? 'the protocol refused the command'));
      }

      return;
    }
    this.listeners.forEach((listener) => { listener(message); });
  }

  private ended(reason: Error): void {
    this.closed = true;
    for (const waiter of this.waiting.values()) {
      waiter.reject(reason);
    }
    this.waiting.clear();
  }
}

/** The debuggable targets the editor lists on its port, or the reason it did not answer. */
export function listTargets(port: number, ms = 5000): Promise<readonly { readonly id: string; readonly type: string; readonly url: string; readonly webSocketDebuggerUrl?: string }[]> {
  return new Promise((resolve, reject) => {
    const request = http.get({ host: '127.0.0.1', port, path: '/json/list', timeout: ms }, (reply) => {
      const chunks: Buffer[] = [];
      reply.on('data', (chunk: Buffer) => chunks.push(chunk));
      // An answer cut off after its headers ends with 'aborted' or 'close' and never with 'end': it must reject, or the caller waits for ever.
      reply.on('error', reject);
      reply.on('close', () => { reject(new Error(`127.0.0.1:${port} cut its answer off`)); });
      reply.on('end', () => {
        try {
          resolve(JSON.parse(Buffer.concat(chunks).toString('utf8')) as never);
        } catch (error) {
          reject(error instanceof Error ? error : new Error(String(error)));
        }
      });
    });
    request.on('timeout', () => { request.destroy(new Error(`127.0.0.1:${port} did not answer within ${Math.round(ms / 1000)}s`)); });
    request.on('error', reject);
  });
}
