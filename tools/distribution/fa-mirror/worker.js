// fa-mirror: second address for the public Freedom Arrow downloads (Lateralus 10 Dec 2026, thread 1567745029781454889: a player's
// network blocks freedomarrow.app). Serves the same R2 bucket at https://fa-mirror.freedomarrow.workers.dev, read-only, and only the
// download folders. The launcher still checks the signed list and every file's SHA-256, so this address can't change what is accepted.
const ALLOW = [/^manifest\/(live|dev)\.signed\.json$/, /^manifest\/live\.json$/, /^gameplay\/[^/]+$/, /^assets\/[^?#]+$/, /^launcher\/[^/]+$/, /^site\/(data\/news\.json|launcher-[^/]+)$/];

function range(header, size) {
  const m = /^bytes=(\d*)-(\d*)$/.exec(header || '');
  if (!m || (m[1] === '' && m[2] === '')) return null;
  if (m[1] === '') { const n = Math.min(+m[2], size); return { offset: size - n, length: n }; }
  const start = +m[1], end = m[2] === '' ? size - 1 : Math.min(+m[2], size - 1);
  if (start >= size || end < start) return 'bad';
  return { offset: start, length: end - start + 1 };
}

// Osama 30 and 31 Dec 2026, thread 1573418243715113213: a player's provider (Comcast) answers for freedomarrow.app, so the game never reached the
// lobbies. The game asks the same paths here when the launcher says so (mod FaSite.cs): the hub goes to the same server as in Worker fa-site, web
// socket included; the two uploads go to fa-site, which checks their key and size.
const HUB = 'https://cyberdeck.tailf7ad82.ts.net', SITE = 'https://freedomarrow.app';

export default {
  async fetch(req, env) {
    const url = new URL(req.url);
    if (url.pathname.startsWith('/hubs/')) return fetch(new Request(HUB + url.pathname + url.search, req));
    if (req.method === 'POST' && (url.pathname === '/logs/upload' || url.pathname === '/replays/upload')) return fetch(new Request(SITE + url.pathname, req));
    if (req.method !== 'GET' && req.method !== 'HEAD') return new Response('Method not allowed', { status: 405, headers: { Allow: 'GET, HEAD' } });
    const key = decodeURIComponent(new URL(req.url).pathname.slice(1));
    if (key === '') return new Response('Freedom Arrow download mirror. Use the launcher: https://freedomarrow.app\n', { headers: { 'Content-Type': 'text/plain' } });
    if (key.includes('..') || !ALLOW.some(r => r.test(key))) return new Response('Not found', { status: 404 });
    const head = await env.BUCKET.head(key);
    if (!head) return new Response('Not found', { status: 404 });
    const size = head.size;
    const r = req.headers.has('Range') ? range(req.headers.get('Range'), size) : null;
    if (r === 'bad') return new Response(null, { status: 416, headers: { 'Content-Range': `bytes */${size}` } });
    const h = new Headers();
    head.writeHttpMetadata(h);
    h.set('ETag', head.httpEtag);
    h.set('Accept-Ranges', 'bytes');
    h.set('Cache-Control', key.startsWith('manifest/') ? 'no-cache' : 'public, max-age=3600');
    if (!h.has('Content-Type')) h.set('Content-Type', 'application/octet-stream');
    if (r) { h.set('Content-Range', `bytes ${r.offset}-${r.offset + r.length - 1}/${size}`); h.set('Content-Length', String(r.length)); }
    else h.set('Content-Length', String(size));
    if (req.method === 'HEAD') return new Response(null, { status: r ? 206 : 200, headers: h });
    const obj = await env.BUCKET.get(key, r ? { range: r } : {});
    if (!obj) return new Response('Not found', { status: 404 });
    return new Response(obj.body, { status: r ? 206 : 200, headers: h });
  }
};
