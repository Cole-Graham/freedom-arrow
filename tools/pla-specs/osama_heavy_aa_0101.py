"""Heavy AA for the European specs that have none. Osama 1 Jan 2027 02:47: "Italy needs heavy AA", "same with France and Netherlands" (Virgil V881). Every number is the base game's row; dev builds only.
- Netherlands (and Germany): the Patriot PAC-3 both countries have.
- Italy and France, SAMP/T: wait for Virgil. Singapore's Aster 30 stands on the PAC-3 already, and one name has one set of numbers (C814)."""
import osama_mars_1228
CARDS = {'NL Patriot PAC-3': ('Patriot PAC-3', 'Patriot PAC-3', 92)}   # internal name: (card name, the unit it copies, spec)


def apply(t, g, ok, rec, dev):
    if not dev: return 'dev builds only'
    rec['osama_heavy_aa_0101'] = {n: {k: v for k, v in osama_mars_1228.clone(t, g, ok, src, n, hud, spec).items() if k != 'options'} for n, (hud, src, spec) in CARDS.items()}; return rec['osama_heavy_aa_0101']
