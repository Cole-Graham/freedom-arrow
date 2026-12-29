"""Dutch F-16s, Osama 28 Dec 2026, 22:01 to 22:14 PST (V259, V267): "Netherlands should get the MLU and the Block 52, US stat clones", "F-16 MLU can be a F-16V copy". Exact copies of two cards of the base game as they are in the mod:
- F-16AM MLU: the card of 7227 with everything of the F-16V Viper (284). It keeps its unit number; its five own loadouts leave.
- F-16C Block 52: a new card, everything of the F-16C Fighting Falcon (285). The real Dutch F-16s were all F-16A/B, later MLU; a Dutch Block 52 is his wish for the game."""
import osama_mars_1228
SPEC = 92


def apply(t, g, ok, rec):
    f = osama_mars_1228.clone; rec['osama_nl_f16_1228'] = {'F-16AM MLU': f(t, g, ok, 'F-16V Viper', 'NL F-16AM', 'F-16AM MLU', SPEC, into='NL F-16AM'), 'F-16C Block 52': f(t, g, ok, 'F-16C Fighting Falcon', 'NL F-16C Block 52', 'F-16C Block 52', SPEC)}
    return rec['osama_nl_f16_1228']
