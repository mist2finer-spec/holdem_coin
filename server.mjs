// Relay for two players who cannot reach each other directly. One opens a room and gets a code, one joins with it; from then on every binary message of one
// goes to the other as it is. It knows nothing of the game and keeps nothing. Codes and addresses are never written out.
//
// Text messages, client: "open" | "join CODE".  Server: "room CODE" (opened, alone) | "go" (both are here) | "left" (the guest has gone, the room waits again)
//   | "no wrong" | "no full" | "no busy" | "no later" (too many wrong codes) | "no version" | "end old" | "end host" | "end quiet" | "end restart" | "end limit"
// The code travels in a message and not in the address line, because hosts write address lines into their logs.
import http from 'node:http';
import { randomInt, randomBytes, createHash } from 'node:crypto';
import { pathToFileURL } from 'node:url';
import { WebSocketServer } from 'ws';

export const VERSION = 1;
const LETTERS = '23456789ABCDEFGHJKMNPQRSTVWXYZ'; // no 0 O 1 I L U
export const CODE = 6;                           // 30^6 = 729 million

export const defaults = {
  rooms: 8, sockets: 40, perAddress: 6,          // at one time
  packet: 1208,                                  // the largest packet of the game and its seal
  perSecond: 150, burst: 240,                    // messages of one player: 60 in a match, a little more while a record is sent
  bytesPerSecond: 48 * 1024,
  wrongEach: 5, wrongAll: 120, wrongFor: 10 * 60_000, // wrong codes of one address, of everybody, within this time
  hello: 10_000, alone: 10 * 60_000, quiet: 60_000, life: 2 * 3600_000,
  beat: 20_000,
  held: 16 * 1024,                               // more than this not yet taken by the other side: only the newest packet waits, older ones are dropped
  behindCloudflare: !!process.env.RENDER,
  total: 1024 * 1024 * 1024,                     // bytes sent since the start; no new rooms after that
};

export function makeRelay(options = {}, say = () => {}) {
  const o = { ...defaults, ...options }, rooms = new Map(), salt = randomBytes(16), wrong = new Map(), count = { opened: 0, passed: 0, dropped: 0, bytes: 0 };
  let wrongAll = 0, stopping = false;
  const server = http.createServer((req, res) => {
    const ok = req.method === 'GET' && (req.url === '/healthz' || req.url === '/');
    res.writeHead(ok ? 200 : 404, { 'Content-Type': 'application/json', 'Cache-Control': 'no-store' });
    res.end(ok ? `{"relay":${VERSION}}` : '{}');
  });
  server.headersTimeout = 10_000; server.requestTimeout = 10_000; server.maxConnections = o.sockets * 3;
  const wss = new WebSocketServer({ noServer: true, maxPayload: o.packet, perMessageDeflate: false, clientTracking: true });

  // Only to count: a hash with a salt that is made anew at every start. On Render the line comes through Cloudflare, which writes cf-connecting-ip itself;
  // x-forwarded-for may begin with whatever the caller has invented. Anywhere else no header is believed.
  const who = req => createHash('sha256').update(salt).update(String(o.behindCloudflare && req.headers['cf-connecting-ip'] || req.socket.remoteAddress)).digest('base64');

  server.on('upgrade', (req, socket, head) => {
    socket.on('error', () => socket.destroy());
    const refuse = line => { socket.end(`HTTP/1.1 ${line}\r\nConnection: close\r\nContent-Length: 0\r\n\r\n`); };
    if (stopping || req.url !== '/play') return refuse('404 Not Found');
    if (req.headers.origin) return refuse('403 Forbidden');  // a web page; the game sends none
    const from = who(req); let same = 0; for (const c of wss.clients) if (c.from === from) same++;
    if (wss.clients.size >= o.sockets || same >= o.perAddress) return refuse('503 Service Unavailable');
    wss.handleUpgrade(req, socket, head, ws => { ws.from = from; greet(ws); });
  });

  const tell = (ws, text) => { if (ws && ws.readyState === 1) ws.send(text); };
  const bye = (ws, text) => { if (!ws) return; tell(ws, text); ws.room = null; ws.close(1000); setTimeout(() => ws.terminate(), 2000).unref(); };
  const other = ws => ws.room && (ws.room.host === ws ? ws.room.guest : ws.room.host);

  function close(room, why) { if (!rooms.delete(room.code)) return; say(`room closed (${why}), ${rooms.size} open`); bye(room.host, 'end ' + why); bye(room.guest, 'end ' + why); }

  function greet(ws) {
    ws.alive = true; ws.room = null; ws.since = Date.now(); ws.tokens = o.burst; ws.bytes = o.bytesPerSecond; ws.at = ws.since; ws.next = null;
    ws.on('pong', () => { ws.alive = true; });
    ws.on('error', () => ws.terminate());
    ws.on('message', (data, binary) => {
      const now = Date.now(), past = (now - ws.at) / 1000; ws.at = now;
      ws.tokens = Math.min(o.burst, ws.tokens + past * o.perSecond) - 1; ws.bytes = Math.min(o.bytesPerSecond * 2, ws.bytes + past * o.bytesPerSecond) - data.length;
      if (ws.tokens < 0 || ws.bytes < 0) { const r = ws.room; if (r) leave(ws); return bye(ws, 'end limit'); }
      if (binary) pass(ws, data, now); else if (data.length > 32 || ws.room) { if (!ws.room) bye(ws, 'no version'); } else ask(ws, data.toString('latin1'), now);
    });
    ws.on('close', () => { if (ws.room) leave(ws); });
  }

  function leave(ws) {
    const r = ws.room; ws.room = null;
    if (ws === r.host) { r.host = null; close(r, 'host'); } else { r.guest = null; r.since = Date.now(); tell(r.host, 'left'); } // the same code lets the friend in again
  }

  function ask(ws, text, now) {
    if (text === 'open') {
      if (rooms.size >= o.rooms || count.bytes > o.total) return bye(ws, 'no busy');
      let code; do { code = ''; for (let i = 0; i < CODE; i++) code += LETTERS[randomInt(LETTERS.length)]; } while (rooms.has(code));
      rooms.set(code, ws.room = { code, host: ws, guest: null, opened: now, since: now }); count.opened++; say(`room opened, ${rooms.size} open`); return tell(ws, 'room ' + code);
    }
    const m = /^join ([0-9A-Z]{1,12})$/.exec(text); if (!m) return bye(ws, 'no version');
    const w = wrong.get(ws.from);
    if (w >= o.wrongEach || wrongAll >= o.wrongAll) return bye(ws, 'no later'); // also with the right code: otherwise one could go on trying
    const r = rooms.get(m[1]);
    if (!r) { wrong.set(ws.from, (w || 0) + 1); wrongAll++; return bye(ws, 'no wrong'); }
    if (r.guest) return bye(ws, 'no full');
    r.guest = ws; ws.room = r; r.since = now; say('room complete'); tell(r.host, 'go'); tell(ws, 'go');
  }

  function pass(ws, data, now) {
    const to = other(ws); if (!to || to.readyState !== 1) return; ws.room.since = now;
    if (to.next !== null || to.bufferedAmount > o.held) { if (to.next !== null) count.dropped++; to.next = data; return; }
    put(to, data);
  }
  function put(to, data) {
    count.passed++; count.bytes += data.length;
    to.send(data, { binary: true }, () => { if (to.next !== null && to.bufferedAmount <= o.held && to.readyState === 1) { const d = to.next; to.next = null; put(to, d); } });
  }

  const sweep = setInterval(() => {
    const now = Date.now();
    for (const r of [...rooms.values()]) if (now - r.opened > o.life) close(r, 'old'); else if (!r.guest && now - r.since > o.alone) close(r, 'old'); else if (r.guest && now - r.since > o.quiet) close(r, 'quiet');
    for (const ws of wss.clients) if (!ws.room && now - ws.since > o.hello) ws.terminate();
  }, Math.min(1000, o.hello / 2));
  const beat = setInterval(() => { for (const ws of wss.clients) { if (!ws.alive) { ws.terminate(); continue; } ws.alive = false; ws.ping(); } }, o.beat);
  const forget = setInterval(() => { wrong.clear(); wrongAll = 0; }, o.wrongFor);

  function stop() {
    if (stopping) return; stopping = true; clearInterval(sweep); clearInterval(beat); clearInterval(forget);
    for (const r of [...rooms.values()]) close(r, 'restart'); for (const ws of wss.clients) ws.close(1001); server.close(); setTimeout(() => { for (const ws of wss.clients) ws.terminate(); server.closeAllConnections(); }, 1500).unref();
  }
  return { server, rooms, count, stop, clients: wss.clients };
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const relay = makeRelay({}, line => console.log(line)), port = Number(process.env.PORT || 8090), host = process.env.RELAY_HOST || (process.env.PORT ? '0.0.0.0' : '127.0.0.1'); // at home only this machine
  relay.server.on('error', e => { console.error('cannot listen: ' + e.code); process.exit(1); });
  relay.server.listen(port, host, () => console.log('relay ready'));
  for (const s of ['SIGTERM', 'SIGINT']) process.on(s, () => { relay.stop(); setTimeout(() => process.exit(0), 2500).unref(); });
}
