"""extras.py NATIVE_HOME RUN_DIR : runs on the PC inside pc.sh, before the build. Adds to the test run units of the newest native set with one thing changed (RUN_DIR/extras.json), so that one Unity run can carry them beside the tanks.
One line there: {"set": "pla2", "slug": "catphl16", "new": "catphl16glassa", "row": {the unit's line of the set's config}, "glass": [[old r,g,b,a],[new r,g,b,a]]}. "glass" changes the pane colour in every .fam of the unit and in its flattened materials; "files": {name: file in RUN_DIR/over} puts a new file in place of an input.
A unit that does not fit is left out with a line, the run goes on. Nothing of the real sets is written: inputs are read from in/<set>, the changed copies go to RUN_DIR/in with a new name"""
import json,os,re,shutil,struct,sys
def key(c):return '|'+','.join(f'{x:.4f}' for x in c)
def main(N,R):
    X=json.load(open(R+'/extras.json'));U=json.load(open(R+'/units.json'));out=[]
    for x in X:
        src=f"{N}/in/{x['set']}/";row=json.loads(json.dumps(x['row']));ren={};every=os.listdir(src);hits=0;keys=0
        for f in row['fams']:
            stem=f[:-4];new=stem+'_'+x['new'];ren[f]=new+'.fam';d=open(src+f,'rb').read()
            if 'glass' in x:
                a,b=(struct.pack('<4f',*c) for c in x['glass']);hits+=d.count(struct.pack('<i',0)+a);d=d.replace(struct.pack('<i',0)+a,struct.pack('<i',0)+b)      # no sheet (name of length 0), then the colour
            open(f'{R}/in/{new}.fam','wb').write(d);p=src+stem+'.matflat.json'
            if os.path.exists(p):
                t=json.load(open(p))
                for i in t['items']:
                    if 'glass' in x and i['key'].endswith(key(x['glass'][0])) and i['key'].startswith('|'):i['key']=key(x['glass'][1]);i['preserveSpecular']=True;keys+=1      # a dark pane keeps its whole reflection, as in the pictures Virgil picked from
                json.dump(t,open(f'{R}/in/{new}.matflat.json','w'))
            for m in set(re.findall(rb'([A-Za-z0-9_@.-]+)\.png',d)):
                for e in('','_n','_mask'):
                    g=m.decode()+e+'.fat'
                    if g in every and not os.path.exists(f'{R}/in/{g}'):shutil.copy(src+g,R+'/in/')
        for g,f in x.get('files',{}).items():shutil.copy(f'{R}/over/{f}',f'{R}/in/{g}')
        if 'glass' in x and not(hits and keys):out.append(f"LEFT OUT {x['new']}: no pane of that colour ({hits} in .fam, {keys} in the materials)");continue
        row['fams']=[ren[f] for f in row['fams']];row['slug']=x['new'];row['address']='FA/UKV/'+x['new'];U['units'].append(row);out.append(f"{x['new']}: {len(ren)} models, {hits} panes, {keys} materials")
    json.dump(U,open(R+'/units.json','w'),indent=1);print('EXTRAS',*out,sep='\n  ')
if __name__=='__main__':main(*sys.argv[1:3])
