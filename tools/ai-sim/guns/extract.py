"""The real gun code of the Commander for the check beside it (fuzz.sh): Guns, Barrage, CheckGuns, RepairSpot, the re-arm part of Artillery and all of CommanderGuns.cs but GunGround, cut out of the source as they stand; everything they ask the game for is in Stub.cs. The way TARS did it in #920.
usage: extract.py SOURCE_FOLDER OUT_FOLDER"""
import sys,shutil;from pathlib import Path
S,O=map(Path,sys.argv[1:3]);R=lambda n:(S/n).read_text();c,g,a=R('Commander.cs'),R('CommanderGuns.cs'),R('CommanderBarrage.cs')
def m(s,n):i=s.index(n);return s[i:s.index('\n    }',i)+6]+'\n'
g=g[g.index('    static GunBook'):].replace(m(g,'static bool GunGround('),'static bool GunGround(float x, float z) => ground(x, z);\n');r=m(c,'static void Artillery(');r=r[:r.index('            if (tf.Units.Count == 0')]+'        }\n    }\n'
(O/'Actual.cs').write_text('using Role = FreedomArrow.AiRole; namespace FreedomArrow; static partial class Commander {\n'+m(a,'static bool Guns(')+m(c,'static Vector3 RepairSpot(')+r+m(a,'static bool Barrage(')+m(a,'static void CheckGuns(')+('' if 'GunsLook(EcsEventBus' in g else 'static void GunsLook(EcsEventBus bus, List<Bot> team, float now) => GunsLook(team, now);\n')+g)
for f in 'AiGuns AiRules AiTune AiFacts AiDeck AiBuy AiClass AiGeneral AiOps AiForces AiMarks AiPicture AiDirect AiLanes AiPlaneRules AiWord'.split():shutil.copy(S/(f+'.cs'),O)
