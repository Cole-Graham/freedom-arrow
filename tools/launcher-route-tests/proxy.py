"""CONNECT proxy for the route tests. RULES (JSON in the environment): host -> list of byte limits, one per connection in order (the last one repeats);
null = no limit, 0 = never answers. A connection at its limit stays open and sends nothing more;
a negative limit: after that many bytes it only drips (2 KB every 3 s)."""
import asyncio, collections, json, os, sys
RULES, seen = json.loads(os.environ['RULES']), collections.Counter()

async def pipe(r, w, limit=None):
    n = 0
    try:
        while data := await r.read(65536):
            if limit is not None and limit < 0:
                if n > -limit:
                    for i in range(0, len(data), 2048): w.write(data[i:i + 2048]); await w.drain(); await asyncio.sleep(3)
                    n += len(data); continue
            elif limit is not None and n + len(data) > limit:
                w.write(data[:max(0, limit - n)]); await w.drain(); await asyncio.sleep(3600)
            n += len(data); w.write(data); await w.drain()
    except (ConnectionError, asyncio.CancelledError): pass
    finally: w.close()

async def client(r, w):
    line = (await r.readline()).decode()
    if not line: w.close(); return   # run.sh looks whether the port answers
    while (await r.readline()) not in (b'\r\n', b''): pass
    host, port = line.split()[1].rsplit(':', 1); rule = RULES.get(host, [None]); limit = rule[min(seen[host], len(rule) - 1)]; seen[host] += 1
    try: ur, uw = await asyncio.open_connection(host, int(port))
    except OSError: w.close(); return
    w.write(b'HTTP/1.1 200 OK\r\n\r\n'); await w.drain()
    up = asyncio.create_task(pipe(r, uw)); down = asyncio.create_task(pipe(ur, w, limit))
    await up; down.cancel()

async def main():
    s = await asyncio.start_server(client, '127.0.0.1', int(sys.argv[1])); await s.serve_forever()
asyncio.run(main())
