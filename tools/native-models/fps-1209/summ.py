"""Summarise FA_FRAMES lines of one match: usage summ.py LOG [label] -> per-2-minute fps / p95 / slow frames, and totals."""
import re,sys
L=[l for l in open(sys.argv[1],errors='replace') if 'FA_FRAMES' in l and 'scene=Airbase' in l]
rows=[]
for l in L:
    d=dict(re.findall(r'(\w+)=([\d.]+)',l));rows.append({k:float(v) for k,v in d.items()})
if not rows:sys.exit('no rows')
t0=rows[0]['t']
print(sys.argv[2] if len(sys.argv)>2 else '', len(rows),'windows of 10 s')
for i in range(0,len(rows),12):
    g=rows[i:i+12];fr=sum(r['frames'] for r in g);ms=sum(r['frames']*r['avg_ms'] for r in g)
    print(f"min {(g[0]['t']-t0)/60:4.1f}-{(g[-1]['t']-t0+10)/60:4.1f}: fps {1000*fr/ms:5.1f}  worst p95 {max(r['p95'] for r in g):5.1f} ms  slow>50ms {int(sum(r['slow50'] for r in g)):4d}  slow>100ms {int(sum(r['slow100'] for r in g)):3d}  max {max(r['max'] for r in g):.0f} ms")
fr=sum(r['frames'] for r in rows);ms=sum(r['frames']*r['avg_ms'] for r in rows)
print(f"TOTAL {len(rows)*10/60:.1f} min: avg fps {1000*fr/ms:.1f}, frames>50ms {int(sum(r['slow50'] for r in rows))}, >100ms {int(sum(r['slow100'] for r in rows))}, max {max(r['max'] for r in rows):.0f} ms")
