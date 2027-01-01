"""Heavy AA for the European specs that have none. Osama 1 Jan 2027 02:47: "Italy needs heavy AA", "same with France and Netherlands" (Virgil V881). Every number is the base game's row; dev builds only.
- Netherlands (and Germany): the Patriot PAC-3 both countries have.
- Italy and France, SAMP/T: every number of Singapore's Aster 30 SAMP/T, which stands on the PAC-3: one name has one set of numbers (Virgil V904 7). No model of the launcher yet, it shows the Patriot's."""
import osama_mars_1228
TEXT = 'Placeholder model: Patriot launcher. Stats and price are a first proposal.'
CARDS = {'NL Patriot PAC-3': ('Patriot PAC-3', 'Patriot PAC-3', 92), 'IT SAMP/T': ('SAMP/T', 'SG Aster 30', 90), 'FR SAMP/T Mamba': ('SAMP/T Mamba', 'SG Aster 30', 24)}   # internal name: (card name, the unit it copies, spec)


def apply(t, g, ok, rec, dev):
    if not dev: return 'dev builds only'
    rec['osama_heavy_aa_0101'] = {n: {k: v for k, v in osama_mars_1228.clone(t, g, ok, src, n, hud, spec).items() if k != 'options'} for n, (hud, src, spec) in CARDS.items()}
    for n, v in rec['osama_heavy_aa_0101'].items():
        if 'SAMP' in n: g.put('Units', v['unit'], {'Description': TEXT})
    return rec['osama_heavy_aa_0101']
