import sys,json,os,urllib.request,urllib.parse
sys.path.insert(0,'/home/sam/tars/work/ba-dev/replicas/codex/bin')
from virgil_google import api,access_token
DR='https://www.googleapis.com/drive/v3/files'
def ls(fid):
    q=urllib.parse.quote(f"'{fid}' in parents and trashed=false")
    return api(f'{DR}?q={q}&fields=files(id,name,mimeType,size,md5Checksum)&pageSize=1000&supportsAllDrives=true&includeItemsFromAllDrives=true')['files']
def walk(fid,out):
    os.makedirs(out,exist_ok=True)
    for f in ls(fid):
        p=os.path.join(out,f['name'])
        if f['mimeType']=='application/vnd.google-apps.folder':walk(f['id'],p);continue
        print(f['name'],f.get('size'),flush=True)
        if os.path.exists(p) and os.path.getsize(p)==int(f.get('size',-1)):continue
        r=urllib.request.Request(f"{DR}/{f['id']}?alt=media&supportsAllDrives=true",headers={'Authorization':'Bearer '+access_token()})
        with urllib.request.urlopen(r) as s,open(p,'wb') as o:
            while b:=s.read(1<<20):o.write(b)
walk(sys.argv[1],sys.argv[2])
