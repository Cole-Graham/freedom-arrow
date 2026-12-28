"""FN MTL-30: the detail benchmark for every weapon icon (Lateralus 28 Dec 2026, picked from five levels: "4 - I like the butt lines, but not the grip lines", then grip version A).
Coordinates are grid px. Every part is on the FN photo that Lateralus sent (docs/credits, make_mtl30_fn.py); the grip follows the photo's curve."""
import draw
from draw import Icon


def draw_icon():
    i = Icon(5, 229, 0, 90); big = draw.G == 1          # the small drawing leaves out what would touch at half size
    i.part((5, 30), (7, 28), (17, 28), (21, 21), (61, 21), (61, 23), (55, 26), (50, 31), (50, 41), (43, 41), (36, 46), (19, 58), (17, 60), (11, 60), (8, 58))     # stock
    i.part((49, 29), (59, 29), (59, 30), (67, 30), (67, 36), (59, 36), (59, 37), (49, 37))                                                                      # buffer tube
    i.part((67, 28), (70, 25), (77, 23), (91, 18), (202, 18), (208, 25), (208, 33), (206, 40), (148, 40), (139, 43), (138, 46), (106, 46), (76, 40), (67, 36))   # receiver, handguard
    i.part((76, 39), (107, 39), (107, 46), (94, 46), (94, 53), (92, 53.4), (91, 55), (90, 58), (87.4, 67.4), (88, 69.3), (87, 70.4), (80, 68.8), (75.7, 67), (80, 54.5), (81, 52),
           (82.4, 50.2), (83, 48.8), (83, 47.3), (82.4, 46), (81.4, 45), (79.6, 44), (79.6, 41), snap=False)                                                     # frame and grip
    i.part((93, 45), (108, 45), (108, 53), (99, 54), (97, 54), (93, 53))                                                                                        # trigger guard
    i.hole((94, 46), (106, 46), (107, 47), (107, 51.6), (99, 53), (96, 51), (94.6, 49.4), (94, 48), snap=False)
    i.part((107, 44), (138, 44), (137, 63), (107, 66)).part((109, 64), (134, 62), (134, 70), (109, 72))                                                         # magazine housing, magazine
    i.part((206, 29), (212, 29), (212, 36), (206, 36)).part((211, 28), (229, 28), (229, 38), (211, 38))                                                         # barrel, brake
    i.hole((17, 39), (33, 39), (33, 42), (19, 53), (17, 52))                                                                                                    # stock opening
    i.seam((76, 39), (106, 39), (106, 45)).seam((80, 41), (82.4, 41), (84.4, 41.8), (86, 43.2), (87, 45), (93, 45), (93, 52), snap=False)                        # receiver edge, thumb curve
    i.seam((107, 45), (138, 45)).seam((108, 65), (136, 62)).seam((149, 20), (149, 39)).seam((211, 29), (211, 37))
    i.panel((110, 28), (134, 28), (137, 31), (137, 35), (134, 37), (110, 37))                                                                                   # ejection port
    i.over((98, 45), (99.6, 45), (99, 48), (100, 51), (99, 51.4), (98, 48.4))                                                                                   # trigger
    i.seam((78, 23), (206, 23)).seam((59, 30), (59, 35)).seam((125, 28), (125, 36)).seam((220, 30), (220, 35))                                                  # rail base, tube step, bolt, brake
    i.pbox(155, 26, 187, 29).pbox(189, 25, 206, 30).pbox(188, 32, 206, 38).dash(168, 34, 175, 35).dash(178, 34, 185, 35)                                        # charging slot, sight arm, side rail
    if big:
        i.seam((9, 29), (12, 59)).seam((14, 35), (48, 35)).seam((216, 28), (216, 37)).seam((224, 30), (224, 35)).dash(89, 42, 93, 43)                           # butt plate, cheek riser, brake, safety
        for x in range(92, 200, 4): i.box(x, 17, x + 2, 19)                                                                                                     # rail teeth
        for x in (191, 194, 197, 200, 203): i.seam((x, 33), (x, 36))                                                                                            # side rail ribs
        for y in range(32, 56, 4): i.dash(6 + (y - 28) // 12, y, 8 + (y - 28) // 12, y + 1)                                                                      # butt lines
        i.over((22, 43), (32, 39), (33, 40), (22, 45)).seam((114, 65), (114, 71)).seam((124, 64), (124, 70)).seam((133, 46), (132, 62))                         # stock lever, magazine ribs
    return i
