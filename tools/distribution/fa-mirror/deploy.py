#!/usr/bin/env python3
"""Deploy worker.js as the fa-mirror Worker (R2 bucket freedomarrow, read-only) on fa-mirror.freedomarrow.workers.dev.
Token: ~/.config/ba-codex/cf-workers-token. Rollback: delete the script (DELETE .../workers/scripts/fa-mirror)."""
import json,sys,uuid,urllib.request,pathlib
A='41ba7b086a69145231f5ed4c7305f776';S='fa-mirror';API=f'https://api.cloudflare.com/client/v4/accounts/{A}/workers/scripts/{S}'
tok=pathlib.Path('~/.config/ba-codex/cf-workers-token').expanduser().read_text().strip()
src=pathlib.Path(__file__).with_name('worker.js').read_bytes()
meta={'main_module':'worker.js','compatibility_date':'2026-11-01','bindings':[{'type':'r2_bucket','name':'BUCKET','bucket_name':'freedomarrow'}]}
b=uuid.uuid4().hex
body=(f'--{b}\r\nContent-Disposition: form-data; name="metadata"\r\nContent-Type: application/json\r\n\r\n{json.dumps(meta)}\r\n'
      f'--{b}\r\nContent-Disposition: form-data; name="worker.js"; filename="worker.js"\r\nContent-Type: application/javascript+module\r\n\r\n').encode()+src+f'\r\n--{b}--\r\n'.encode()
H={'Authorization':'Bearer '+tok}
d=json.load(urllib.request.urlopen(urllib.request.Request(API,data=body,method='PUT',headers={**H,'Content-Type':'multipart/form-data; boundary='+b})))
print('deploy',d['success'],d.get('errors'))
d=json.load(urllib.request.urlopen(urllib.request.Request(API+'/subdomain',data=json.dumps({'enabled':True,'previews_enabled':False}).encode(),method='POST',headers={**H,'Content-Type':'application/json'})))
print('workers.dev route',d['success'],d.get('errors'))
