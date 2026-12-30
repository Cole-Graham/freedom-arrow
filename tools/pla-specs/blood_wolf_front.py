"""Blood Wolves emblem: a wolf's head from the front, mouth open (Osama 29 Dec 2026 16:31, "can you make this the blood wolves icon", his photo of the yellow patch; Virgil V340). Drawn by hand after the patch, left
half in the patch's own pixels, the right half is its mirror. White on clear, 256 x 160, one shape for the normal and the _OUTLINE icon. usage: blood_wolf_front.py OUT.svg"""
import sys
W, K = 'fill="#fff"', 'fill="#000"'
HALF = [  # (colour, path); the middle of the head is x = 172
 # head with ears, mane and jaw
 (W, 'M172 86 L150 82 C140 72 122 60 106 50 L64 22 C58 40 58 66 60 88 L46 118 L52 120 C44 140 34 152 18 164 L32 166 C26 184 16 198 0 210 L18 214 C16 230 12 242 6 254 L24 250 C24 266 22 280 16 294 L36 284 C38 300 38 314 34 332 '
     'L54 312 C58 326 60 340 58 356 L76 330 L88 340 C96 360 108 380 124 396 C138 410 156 420 172 422 Z'),
 # inner ear
 (K, 'M73 44 L112 74 C100 82 90 92 84 106 L72 96 C70 80 70 62 73 44 Z'),
 (W, 'M80 62 L100 78 C92 84 87 90 84 97 L80 92 Z'),
 # forehead: middle line and the mark over the brow
 (K, 'M172 104 L166 108 C165 130 167 152 168 172 L172 176 Z'),
 (K, 'M156 104 C140 100 124 108 116 122 C130 120 138 126 144 140 L152 146 C156 132 158 118 156 104 Z'),
 # eye: dark slanted socket, white eye, pupil
 (K, 'M92 134 C108 138 134 150 154 172 L150 186 C132 190 112 184 102 168 C97 158 94 146 92 134 Z'),
 (W, 'M108 152 C122 156 136 164 144 174 C132 179 118 175 111 165 Z'),
 (K, 'M127 160 a6.5 6.5 0 1 0 .1 0 Z'),
 # line from the eye along the muzzle
 (K, 'M100 188 C114 198 128 204 142 206 L138 214 C122 212 106 204 96 194 Z'),
 # nose
 (K, 'M172 206 L152 206 C146 208 144 214 148 220 C152 228 160 236 172 238 Z'),
 (K, 'M172 236 L169 236 L169 250 L172 250 Z'),
 # dark band between mane and cheek
 (K, 'M64 168 L84 176 C74 188 72 200 78 212 L58 206 C66 226 80 240 96 252 C102 276 108 300 118 324 L122 366 C108 352 98 336 92 318 L82 300 L78 306 C76 288 70 272 58 262 L52 264 C48 240 44 224 34 212 L50 206 C52 192 56 180 64 168 Z'),
 # mouth
 (K, 'M172 256 L146 254 C134 252 124 246 116 238 C116 262 122 292 132 318 C138 346 150 372 172 386 Z'),
 # upper teeth: fang and small teeth
 (W, 'M130 250 C134 266 138 280 145 292 C149 280 151 268 151 256 Z'),
 (W, 'M154 256 L158 268 L163 257 Z'), (W, 'M164 257 L168 269 L172 258 Z'),
 # tongue with its fold
 (W, 'M172 290 C164 284 156 286 152 292 C150 314 154 338 172 356 Z'),
 (K, 'M172 296 L170 298 L170 334 L172 338 Z'),
 # lower teeth
 (W, 'M140 332 L148 316 C150 330 154 344 162 356 L156 362 C149 354 144 344 140 332 Z'),
 # chin: line under the lip
 (K, 'M172 396 C160 394 148 386 138 374 L134 378 C144 394 158 402 172 404 Z'),
 # strands of the mane
 (K, 'M28 232 L44 226 L40 246 Z'), (K, 'M40 272 L52 278 L46 296 Z'), (K, 'M64 146 L78 152 L66 160 Z')]


def svg():
    s = 146/404; half = ''.join(f'<path {c} d="{d}"/>' for c, d in HALF)
    return ('<svg xmlns="http://www.w3.org/2000/svg" width="256" height="160" viewBox="0 0 256 160"><!-- Blood Wolves: drawn by tools/pla-specs/blood_wolf_front.py -->'
            f'<defs><g id="h">{half}</g><mask id="m" maskUnits="userSpaceOnUse" x="0" y="0" width="256" height="160"><g transform="translate(128 7) scale({s:.5f}) translate(-172 -22)"><use href="#h"/><use href="#h" transform="translate(344 0) scale(-1 1)"/></g></mask></defs>'
            '<rect width="256" height="160" fill="#fff" mask="url(#m)"/></svg>\n')


if __name__ == '__main__': open(sys.argv[1], 'w').write(svg())
