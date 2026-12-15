import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import * as crypto from 'node:crypto';
import * as http from 'node:http';
import type { AddressInfo } from 'node:net';
import type { Duplex } from 'node:stream';
import { test } from 'node:test';
import { Cdp, FrameReader, frameOf, listTargets } from './host/cdp';

/** The protocol client of the typing scenario (`host/cdp.ts`), against a server of this test's own: the one road it has, since no editor runs here. */

const ACCEPT = (key: string): string => crypto.createHash('sha1').update(`${key}258EAFA5-E914-47DA-95CA-C5AB0DC85B11`).digest('base64');

/** A server that answers every command with its own method and params, and sends an event first. */
function serve(): Promise<{ readonly port: number; readonly close: () => void }> {
  const sockets = new Set<Duplex>();
  const server = http.createServer((request, reply) => {
    if (request.url === '/json/list') {
      reply.end(JSON.stringify([{ id: 'a', type: 'page', url: 'vscode-file://workbench.html', webSocketDebuggerUrl: 'ws://127.0.0.1/x' }]));
    } else {
      reply.statusCode = 404;
      reply.end();
    }
  });
  server.on('upgrade', (request, socket) => {
    sockets.add(socket);
    socket.write(`HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: ${ACCEPT(String(request.headers['sec-websocket-key']))}\r\n\r\n`);
    const reader = new FrameReader();
    const hello = { done: false };
    socket.on('data', (bytes: Buffer) => {
      for (const text of reader.push(bytes, () => undefined)) {
        const sent = JSON.parse(text) as { id: number; method: string; params: unknown };
        if (sent.method === 'Echo.me' && !hello.done) {
          hello.done = true;
          socket.write(frameOf(1, Buffer.from(JSON.stringify({ method: 'Hello.event', params: { n: 1 } })), false));
        }
        const answer = sent.method === 'Fail.now' ? { id: sent.id, error: { message: 'nope' } } : { id: sent.id, result: { method: sent.method, params: sent.params } };
        // Split in two writes, so that a frame arrives in pieces.
        const whole = frameOf(1, Buffer.from(JSON.stringify(answer)), false);
        socket.write(whole.subarray(0, 3));
        setTimeout(() => socket.write(whole.subarray(3)), 5);
      }
    });
  });

  return new Promise((resolve) => {
    server.listen(0, '127.0.0.1', () => { resolve({ port: (server.address() as AddressInfo).port, close: () => { sockets.forEach((one) => { one.destroy(); }); server.closeAllConnections(); server.close(); } }); });
  });
}

test('a command is answered with its own reply, an event is heard, a refusal is the protocol\'s words, and a long message crosses', async () => {
  const { port, close } = await serve();
  let opened: Cdp | undefined;
  try {
    const cdp = await Cdp.connect(`ws://127.0.0.1:${port}/devtools/page/a`);
    opened = cdp;
    const events: string[] = [];
    cdp.onEvent((message) => { events.push(String(message.method)); });

    assert.deepEqual(await cdp.send('Echo.me', { text: 'é' }), { method: 'Echo.me', params: { text: 'é' } });
    const long = 'x'.repeat(70_000);
    assert.equal(((await cdp.send('Echo.me', { long })) as { params: { long: string } }).params.long.length, 70_000);
    await assert.rejects(cdp.send('Fail.now'), /nope/);
    assert.deepEqual(events, ['Hello.event']);
    cdp.close();
    await assert.rejects(cdp.send('Echo.me'), /closed/);
  } finally {
    opened?.close();
    close();
  }
});

test('a target list the editor cuts off half way is rejected, so the driver can retry', async () => {
  const server = http.createServer((_request, reply) => {
    reply.writeHead(200, { 'content-type': 'application/json', 'content-length': '500' });
    reply.write('[{"id":"a","type"');
    setTimeout(() => { reply.destroy(); }, 20);
  });
  await new Promise<void>((resolve) => { server.listen(0, '127.0.0.1', resolve); });
  try {
    await assert.rejects(listTargets((server.address() as AddressInfo).port, 3000), /cut its answer off|aborted|socket/u);
  } finally {
    server.close();
    server.closeAllConnections();
  }
});

test('a port that lists its targets is read, and one that is not there is said', async () => {
  const { port, close } = await serve();
  try {
    assert.equal((await listTargets(port))[0]?.type, 'page');
  } finally {
    close();
  }
  await assert.rejects(Cdp.connect(`ws://127.0.0.1:${port}/devtools/page/a`, 1000));
});
