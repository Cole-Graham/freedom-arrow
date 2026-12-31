using HarmonyLib;
using Il2CppBrokenArrow.Client.Ecs.UI;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;
namespace FreedomArrow;
// Card icons (Lateralus batch, 8 November 2026). BARS Kornet (unit 721) carries a KPVT, so its card icon shows the KPV
// gun body and barrel where the vanilla icon has the SPG-9 tube. IconsLoader.LoadSprite and LoadSpriteAsync look up
// IconsLoader._sprites by address ("outline\" + address for the outline copy) before they load from the asset
// bundles, so FA puts its own sprites under the vanilla addresses. Only unit 721 uses DLC3_BARS_KORNET-Label in FA
// (BARS FS shows the SPG-9 icon since dev.48). Scouts Stryker (277) and Razvedka Mech (123) use FA-only addresses
// (scouts-contract.json "thumbnails"), so the 3-man Scouts and Razvedka copies keep the vanilla icons; ValidatePath
// treats an unknown address as Vanilla content. The PNGs are embedded in this DLL; icons/*.png in runtime-qa.
// Aircraft portraits use the supplied PNGs verbatim; numeric card fields remain native.
// Portrait, _BASIC and _HOVER aliases share one Sprite/Texture per resource.
// PLA infantry portraits (Osama, 13 Nov 2026): conscripts and sniper pair are original generated art; the other six are Osama's supplied images.
// China vehicle portraits (Osama, 24 Nov 2026): his Armory side shots, card-shaped by work/mk-card-art-1124/make.py (vehicle pixels unchanged).
// 12 more PLA infantry portraits (Osama, 20 Nov 2026): Chinese community art with the BROKEN ARROW mark removed (work/osama-art-20261120).
static class CardIcons
{
    static readonly (string address,string resource)[] Icons=
    {
        ("DLC3_BARS_KORNET-Label","DLC3_BARS_KORNET-Label.png"),
        ("outline\\DLC3_BARS_KORNET-Label","outline_DLC3_BARS_KORNET-Label.png"),
        ("FA_US_SCOUTS_STRYKER-Label","FA_US_SCOUTS_STRYKER-Label.png"),
        ("outline\\FA_US_SCOUTS_STRYKER-Label","outline_FA_US_SCOUTS_STRYKER-Label.png"),
        ("FA_RU_RAZVEDKA_MECH-Label","FA_RU_RAZVEDKA_MECH-Label.png"),
        ("outline\\FA_RU_RAZVEDKA_MECH-Label","outline_FA_RU_RAZVEDKA_MECH-Label.png"),
        ("FA_SU75-Portrait","FA_SU75-Portrait.png"),
        ("FA_SU75-Portrait_BASIC","FA_SU75-Portrait.png"),
        ("FA_SU75-Portrait_HOVER","FA_SU75-Portrait.png"),
        ("FA_SU47-Portrait","FA_SU47-Portrait.png"),
        ("FA_SU47-Portrait_BASIC","FA_SU47-Portrait.png"),
        ("FA_SU47-Portrait_HOVER","FA_SU47-Portrait.png"),
        ("FA_SU57D-Portrait","FA_SU57D-Portrait.png"),
        ("FA_SU57D-Portrait_BASIC","FA_SU57D-Portrait.png"),
        ("FA_SU57D-Portrait_HOVER","FA_SU57D-Portrait.png"),
        ("FA_YF23-Portrait","FA_YF23-Portrait.png"),
        ("FA_YF23-Portrait_BASIC","FA_YF23-Portrait.png"),
        ("FA_YF23-Portrait_HOVER","FA_YF23-Portrait.png"),
        ("FA_F14-Portrait","FA_F14-Portrait.png"),
        ("FA_F14-Portrait_BASIC","FA_F14-Portrait.png"),
        ("FA_F14-Portrait_HOVER","FA_F14-Portrait.png"),
        // J-50 card label (Osama 29 Nov 2026 00:0x "the unit ICON"): white silhouette from its battle model, tools/icons-src/make_j50_label.py.
        ("FA_CN_J50-Label","FA_CN_J50-Label.png"),
        ("outline\\FA_CN_J50-Label","FA_CN_J50-Label.png"),
        // XQ-58A, F-111F, VU-T10, PHZ-11 card labels (Osama 1 Dec 20:4x "Unit ICONS for all of these", 23:0x "you also didn't make the unit icons and add them?"):
        // white silhouettes from each unit's model (work/pla-unit-icons-20261114), nose already facing right.
        ("FA_US_XQ58A-Label","FA_US_XQ58A-Label.png"),
        ("outline\\FA_US_XQ58A-Label","outline_FA_US_XQ58A-Label.png"),
        ("FA_US_F111-Label","FA_US_F111-Label.png"),
        ("outline\\FA_US_F111-Label","outline_FA_US_F111-Label.png"),
        ("FA_CN_VUT10-Label","FA_CN_VUT10-Label.png"),
        ("outline\\FA_CN_VUT10-Label","outline_FA_CN_VUT10-Label.png"),
        ("FA_CN_PHZ11-Label","FA_CN_PHZ11-Label.png"),
        ("outline\\FA_CN_PHZ11-Label","outline_FA_CN_PHZ11-Label.png"),
        ("FA_SU75-Label","FA_SU75-Label.png"),
        ("outline\\FA_SU75-Label","FA_SU75-Label.png"),
        ("FA_SU47-Label","FA_SU47-Label.png"),
        ("outline\\FA_SU47-Label","FA_SU47-Label.png"),
        ("FA_SU57D-Label","FA_SU57D-Label.png"),
        ("outline\\FA_SU57D-Label","FA_SU57D-Label.png"),
        ("FA_YF23-Label","FA_YF23-Label.png"),
        ("outline\\FA_YF23-Label","FA_YF23-Label.png"),
        ("FA_F14-Label","FA_F14-Label.png"),
        ("outline\\FA_F14-Label","FA_F14-Label.png"),
        ("FA_KARATEL-Portrait","FA_KARATEL-Portrait.png"),
        ("FA_KARATEL-Portrait_BASIC","FA_KARATEL-Portrait.png"),
        ("FA_KARATEL-Portrait_HOVER","FA_KARATEL-Portrait.png"),
        ("FA_KARATEL-Label","FA_KARATEL-Label.png"),
        ("outline\\FA_KARATEL-Label","FA_KARATEL-Label.png"),
        ("FA_CN_ZTD05-Portrait","FA_CN_ZTD05-Portrait.png"),
        ("FA_CN_ZTD05-Portrait_BASIC","FA_CN_ZTD05-Portrait.png"),
        ("FA_CN_ZTD05-Portrait_HOVER","FA_CN_ZTD05-Portrait.png"),
        ("FA_CN_ZSD05-Portrait","FA_CN_ZSD05-Portrait.png"),
        ("FA_CN_ZSD05-Portrait_BASIC","FA_CN_ZSD05-Portrait.png"),
        ("FA_CN_ZSD05-Portrait_HOVER","FA_CN_ZSD05-Portrait.png"),
        ("FA_CN_ZRZ100-Portrait","FA_CN_ZRZ100-Portrait.png"),
        ("FA_CN_ZRZ100-Portrait_BASIC","FA_CN_ZRZ100-Portrait.png"),
        ("FA_CN_ZRZ100-Portrait_HOVER","FA_CN_ZRZ100-Portrait.png"),
        ("FA_CN_ZBD05-Portrait","FA_CN_ZBD05-Portrait.png"),
        ("FA_CN_ZBD05-Portrait_BASIC","FA_CN_ZBD05-Portrait.png"),
        ("FA_CN_ZBD05-Portrait_HOVER","FA_CN_ZBD05-Portrait.png"),
        ("FA_CN_VN3-Portrait","FA_CN_VN3-Portrait.png"),
        ("FA_CN_VN3-Portrait_BASIC","FA_CN_VN3-Portrait.png"),
        ("FA_CN_VN3-Portrait_HOVER","FA_CN_VN3-Portrait.png"),
        ("FA_CN_ZBL08R-Portrait","FA_CN_ZBL08R-Portrait.png"),
        ("FA_CN_ZBL08R-Portrait_BASIC","FA_CN_ZBL08R-Portrait.png"),
        ("FA_CN_ZBL08R-Portrait_HOVER","FA_CN_ZBL08R-Portrait.png"),
        ("FA_CN_ZSL191-Portrait","FA_CN_ZSL191-Portrait.png"),
        ("FA_CN_ZSL191-Portrait_BASIC","FA_CN_ZSL191-Portrait.png"),
        ("FA_CN_ZSL191-Portrait_HOVER","FA_CN_ZSL191-Portrait.png"),
        ("FA_US_XQ58A-Portrait","FA_US_XQ58A-Portrait.png"),
        ("FA_US_XQ58A-Portrait_BASIC","FA_US_XQ58A-Portrait.png"),
        ("FA_US_XQ58A-Portrait_HOVER","FA_US_XQ58A-Portrait.png"),
        ("FA_CN_ZZC06-Portrait","FA_CN_ZZC06-Portrait.png"),
        ("FA_CN_ZZC06-Portrait_BASIC","FA_CN_ZZC06-Portrait.png"),
        ("FA_CN_ZZC06-Portrait_HOVER","FA_CN_ZZC06-Portrait.png"),
        // J-50 (Osama 28 Nov 2026 22:2x, #Website: "make a new unit card for the J-50"): his indoor-hangar shot, work/j50-card-1128/make.py.
        ("FA_CN_J50-Portrait","FA_CN_J50-Portrait.png"),
        ("FA_CN_J50-Portrait_BASIC","FA_CN_J50-Portrait.png"),
        ("FA_CN_J50-Portrait_HOVER","FA_CN_J50-Portrait.png"),
        ("FA_XM30-Portrait","FA_XM30-Portrait.png"),
        ("FA_XM30-Portrait_BASIC","FA_XM30-Portrait.png"),
        ("FA_XM30-Portrait_HOVER","FA_XM30-Portrait.png"),
        ("FA_XM30-Label","FA_XM30-Label.png"),
        ("outline\\FA_XM30-Label","FA_XM30-Label.png"),
        ("FA_ABRAMSX-Portrait","FA_ABRAMSX-Portrait.png"),
        ("FA_ABRAMSX-Portrait_BASIC","FA_ABRAMSX-Portrait.png"),
        ("FA_ABRAMSX-Portrait_HOVER","FA_ABRAMSX-Portrait.png"),
        ("FA_ABRAMSX-Label","FA_ABRAMSX-Label.png"),
        ("outline\\FA_ABRAMSX-Label","FA_ABRAMSX-Label.png"),
        ("FA_X47-Portrait","FA_X47-Portrait.png"),
        ("FA_X47-Portrait_BASIC","FA_X47-Portrait.png"),
        ("FA_X47-Portrait_HOVER","FA_X47-Portrait.png"),
        ("FA_X47-Label","FA_X47-Label.png"),
        ("outline\\FA_X47-Label","FA_X47-Label.png"),
        ("FA_LOSAT-Portrait","FA_LOSAT-Portrait.png"),
        ("FA_LOSAT-Portrait_BASIC","FA_LOSAT-Portrait.png"),
        ("FA_LOSAT-Portrait_HOVER","FA_LOSAT-Portrait.png"),
        ("FA_LOSAT-Label","FA_LOSAT-Label.png"),
        ("outline\\FA_LOSAT-Label","FA_LOSAT-Label.png"),
        ("FA_BLACK_EAGLE-Portrait","FA_BLACK_EAGLE-Portrait.png"),
        ("FA_BLACK_EAGLE-Portrait_BASIC","FA_BLACK_EAGLE-Portrait.png"),
        ("FA_BLACK_EAGLE-Portrait_HOVER","FA_BLACK_EAGLE-Portrait.png"),
        ("FA_BLACK_EAGLE_STUDIO-Portrait","FA_BLACK_EAGLE-Portrait.png"),
        ("FA_BLACK_EAGLE_STUDIO-Portrait_BASIC","FA_BLACK_EAGLE-Portrait.png"),
        ("FA_BLACK_EAGLE_STUDIO-Portrait_HOVER","FA_BLACK_EAGLE-Portrait.png"),
        ("FA_BLACK_EAGLE_USER-Portrait","FA_BLACK_EAGLE-Portrait.png"),
        ("FA_BLACK_EAGLE_USER-Portrait_BASIC","FA_BLACK_EAGLE-Portrait.png"),
        ("FA_BLACK_EAGLE_USER-Portrait_HOVER","FA_BLACK_EAGLE-Portrait.png"),
        ("FA_BLACK_EAGLE-Label","FA_BLACK_EAGLE-Label.png"),
        ("FA_CN_INF_CONSCRIPTS-Portrait","FA_CN_INF_CONSCRIPTS-Portrait.png"),
        ("FA_CN_INF_CONSCRIPTS-Portrait_BASIC","FA_CN_INF_CONSCRIPTS-Portrait.png"),
        ("FA_CN_INF_CONSCRIPTS-Portrait_HOVER","FA_CN_INF_CONSCRIPTS-Portrait.png"),
        ("FA_CN_INF_SNIPER_PAIR-Portrait","FA_CN_INF_SNIPER_PAIR-Portrait.png"),
        ("FA_CN_INF_SNIPER_PAIR-Portrait_BASIC","FA_CN_INF_SNIPER_PAIR-Portrait.png"),
        ("FA_CN_INF_SNIPER_PAIR-Portrait_HOVER","FA_CN_INF_SNIPER_PAIR-Portrait.png"),
        ("FA_CN_INF_SF_HIGH_TECH-Portrait","FA_CN_INF_SF_HIGH_TECH-Portrait.png"),
        ("FA_CN_INF_SF_HIGH_TECH-Portrait_BASIC","FA_CN_INF_SF_HIGH_TECH-Portrait.png"),
        ("FA_CN_INF_SF_HIGH_TECH-Portrait_HOVER","FA_CN_INF_SF_HIGH_TECH-Portrait.png"),
        ("FA_CN_INF_SF_JUNGLE-Portrait","FA_CN_INF_SF_JUNGLE-Portrait.png"),
        ("FA_CN_INF_SF_JUNGLE-Portrait_BASIC","FA_CN_INF_SF_JUNGLE-Portrait.png"),
        ("FA_CN_INF_SF_JUNGLE-Portrait_HOVER","FA_CN_INF_SF_JUNGLE-Portrait.png"),
        ("FA_CN_INF_AIRBORNE-Portrait","FA_CN_INF_AIRBORNE-Portrait.png"),
        ("FA_CN_INF_AIRBORNE-Portrait_BASIC","FA_CN_INF_AIRBORNE-Portrait.png"),
        ("FA_CN_INF_AIRBORNE-Portrait_HOVER","FA_CN_INF_AIRBORNE-Portrait.png"),
        ("FA_CN_INF_MARINES-Portrait","FA_CN_INF_MARINES-Portrait.png"),
        ("FA_CN_INF_MARINES-Portrait_BASIC","FA_CN_INF_MARINES-Portrait.png"),
        ("FA_CN_INF_MARINES-Portrait_HOVER","FA_CN_INF_MARINES-Portrait.png"),
        ("FA_CN_INF_SF_CQC-Portrait","FA_CN_INF_SF_CQC-Portrait.png"),
        ("FA_CN_INF_SF_CQC-Portrait_BASIC","FA_CN_INF_SF_CQC-Portrait.png"),
        ("FA_CN_INF_SF_CQC-Portrait_HOVER","FA_CN_INF_SF_CQC-Portrait.png"),
        ("FA_CN_INF_MOTORIZED-Portrait","FA_CN_INF_MOTORIZED-Portrait.png"),
        ("FA_CN_INF_MOTORIZED-Portrait_BASIC","FA_CN_INF_MOTORIZED-Portrait.png"),
        ("FA_CN_INF_MOTORIZED-Portrait_HOVER","FA_CN_INF_MOTORIZED-Portrait.png"),
        ("FA_CN_INF_AIRBORNE_HELO-Portrait","FA_CN_INF_AIRBORNE_HELO-Portrait.png"),
        ("FA_CN_INF_AIRBORNE_HELO-Portrait_BASIC","FA_CN_INF_AIRBORNE_HELO-Portrait.png"),
        ("FA_CN_INF_AIRBORNE_HELO-Portrait_HOVER","FA_CN_INF_AIRBORNE_HELO-Portrait.png"),
        ("FA_CN_INF_AIRBORNE_SOF-Portrait","FA_CN_INF_AIRBORNE_SOF-Portrait.png"),
        ("FA_CN_INF_AIRBORNE_SOF-Portrait_BASIC","FA_CN_INF_AIRBORNE_SOF-Portrait.png"),
        ("FA_CN_INF_AIRBORNE_SOF-Portrait_HOVER","FA_CN_INF_AIRBORNE_SOF-Portrait.png"),
        ("FA_CN_INF_HJ12-Portrait","FA_CN_INF_HJ12-Portrait.png"),
        ("FA_CN_INF_HJ12-Portrait_BASIC","FA_CN_INF_HJ12-Portrait.png"),
        ("FA_CN_INF_HJ12-Portrait_HOVER","FA_CN_INF_HJ12-Portrait.png"),
        ("FA_CN_INF_HJ73-Portrait","FA_CN_INF_HJ73-Portrait.png"),
        ("FA_CN_INF_HJ73-Portrait_BASIC","FA_CN_INF_HJ73-Portrait.png"),
        ("FA_CN_INF_HJ73-Portrait_HOVER","FA_CN_INF_HJ73-Portrait.png"),
        ("FA_CN_INF_MANPAD-Portrait","FA_CN_INF_MANPAD-Portrait.png"),
        ("FA_CN_INF_MANPAD-Portrait_BASIC","FA_CN_INF_MANPAD-Portrait.png"),
        ("FA_CN_INF_MANPAD-Portrait_HOVER","FA_CN_INF_MANPAD-Portrait.png"),
        ("FA_CN_INF_MARINE_JUNGLE-Portrait","FA_CN_INF_MARINE_JUNGLE-Portrait.png"),
        ("FA_CN_INF_MARINE_JUNGLE-Portrait_BASIC","FA_CN_INF_MARINE_JUNGLE-Portrait.png"),
        ("FA_CN_INF_MARINE_JUNGLE-Portrait_HOVER","FA_CN_INF_MARINE_JUNGLE-Portrait.png"),
        ("FA_CN_INF_JIAO_LONG-Portrait","FA_CN_INF_JIAO_LONG-Portrait.png"),
        ("FA_CN_INF_JIAO_LONG-Portrait_BASIC","FA_CN_INF_JIAO_LONG-Portrait.png"),
        ("FA_CN_INF_JIAO_LONG-Portrait_HOVER","FA_CN_INF_JIAO_LONG-Portrait.png"),
        ("FA_CN_INF_MECH_INF-Portrait","FA_CN_INF_MECH_INF-Portrait.png"),
        ("FA_CN_INF_MECH_INF-Portrait_BASIC","FA_CN_INF_MECH_INF-Portrait.png"),
        ("FA_CN_INF_MECH_INF-Portrait_HOVER","FA_CN_INF_MECH_INF-Portrait.png"),
        ("FA_CN_INF_PF98-Portrait","FA_CN_INF_PF98-Portrait.png"),
        ("FA_CN_INF_PF98-Portrait_BASIC","FA_CN_INF_PF98-Portrait.png"),
        ("FA_CN_INF_PF98-Portrait_HOVER","FA_CN_INF_PF98-Portrait.png"),
        ("FA_CN_INF_QJZ171-Portrait","FA_CN_INF_QJZ171-Portrait.png"),
        ("FA_CN_INF_QJZ171-Portrait_BASIC","FA_CN_INF_QJZ171-Portrait.png"),
        ("FA_CN_INF_QJZ171-Portrait_HOVER","FA_CN_INF_QJZ171-Portrait.png"),
        ("FA_CN_INF_SCOUT_SNIPER-Portrait","FA_CN_INF_SCOUT_SNIPER-Portrait.png"),
        ("FA_CN_INF_SCOUT_SNIPER-Portrait_BASIC","FA_CN_INF_SCOUT_SNIPER-Portrait.png"),
        ("FA_CN_INF_SCOUT_SNIPER-Portrait_HOVER","FA_CN_INF_SCOUT_SNIPER-Portrait.png"),
        ("FA_CN_INF_PAP-Portrait","FA_CN_INF_PAP-Portrait.png"),
        ("FA_CN_INF_PAP-Portrait_BASIC","FA_CN_INF_PAP-Portrait.png"),
        ("FA_CN_INF_PAP-Portrait_HOVER","FA_CN_INF_PAP-Portrait.png"),
        // ROC (Shawn 27 Nov 19:4x): card art from his Drive folder, 816x549 with the vanilla bottom fade.
        ("FA_ROC_INF_RESERVER-Portrait","FA_ROC_INF_RESERVER-Portrait.png"),
        ("FA_ROC_INF_RESERVER-Portrait_BASIC","FA_ROC_INF_RESERVER-Portrait.png"),
        ("FA_ROC_INF_RESERVER-Portrait_HOVER","FA_ROC_INF_RESERVER-Portrait.png"),
        ("FA_ROC_INF_MARINE-Portrait","FA_ROC_INF_MARINE-Portrait.png"),
        ("FA_ROC_INF_MARINE-Portrait_BASIC","FA_ROC_INF_MARINE-Portrait.png"),
        ("FA_ROC_INF_MARINE-Portrait_HOVER","FA_ROC_INF_MARINE-Portrait.png"),
        ("FA_ROC_INF_SF_SNIPERS-Portrait","FA_ROC_INF_SF_SNIPERS-Portrait.png"),
        ("FA_ROC_INF_SF_SNIPERS-Portrait_BASIC","FA_ROC_INF_SF_SNIPERS-Portrait.png"),
        ("FA_ROC_INF_SF_SNIPERS-Portrait_HOVER","FA_ROC_INF_SF_SNIPERS-Portrait.png"),
        ("FA_ROC_INF_SF_SECTION-Portrait","FA_ROC_INF_SF_SECTION-Portrait.png"),
        ("FA_ROC_INF_SF_SECTION-Portrait_BASIC","FA_ROC_INF_SF_SECTION-Portrait.png"),
        ("FA_ROC_INF_SF_SECTION-Portrait_HOVER","FA_ROC_INF_SF_SECTION-Portrait.png"),
        ("FA_ROC_INF_SF_SCOUT-Portrait","FA_ROC_INF_SF_SCOUT-Portrait.png"),
        ("FA_ROC_INF_SF_SCOUT-Portrait_BASIC","FA_ROC_INF_SF_SCOUT-Portrait.png"),
        ("FA_ROC_INF_SF_SCOUT-Portrait_HOVER","FA_ROC_INF_SF_SCOUT-Portrait.png"),
        ("FA_ROC_INF_MARINE_FROGMEN-Portrait","FA_ROC_INF_MARINE_FROGMEN-Portrait.png"),
        ("FA_ROC_INF_MARINE_FROGMEN-Portrait_BASIC","FA_ROC_INF_MARINE_FROGMEN-Portrait.png"),
        ("FA_ROC_INF_MARINE_FROGMEN-Portrait_HOVER","FA_ROC_INF_MARINE_FROGMEN-Portrait.png"),
        // ROC vehicle/aircraft cards (Shawn 28 Nov 16:1x "continue", 16:18 scale consistent with vanilla): Blender renders of the shipped ROC models on a vanilla
        // hangar plate, one fixed ground camera at in-game scale (work/roc-20261125/cards/veh, tools/roc/models/pipeline/cards). 816x548 opaque like vanilla.
        ("FA_ROC_VEH_M41D-Portrait","FA_ROC_VEH_M41D-Portrait.png"),
        ("FA_ROC_VEH_M41D-Portrait_BASIC","FA_ROC_VEH_M41D-Portrait.png"),
        ("FA_ROC_VEH_M41D-Portrait_HOVER","FA_ROC_VEH_M41D-Portrait.png"),
        ("FA_ROC_VEH_ROCLT-Portrait","FA_ROC_VEH_ROCLT-Portrait.png"),   // Virgil V509, 30 Dec 2026: it showed the M41D
        ("FA_ROC_VEH_ROCLT-Portrait_BASIC","FA_ROC_VEH_ROCLT-Portrait.png"),
        ("FA_ROC_VEH_ROCLT-Portrait_HOVER","FA_ROC_VEH_ROCLT-Portrait.png"),
        ("FA_ROC_VEH_M60A3-Portrait","FA_ROC_VEH_M60A3-Portrait.png"),
        ("FA_ROC_VEH_M60A3-Portrait_BASIC","FA_ROC_VEH_M60A3-Portrait.png"),
        ("FA_ROC_VEH_M60A3-Portrait_HOVER","FA_ROC_VEH_M60A3-Portrait.png"),
        ("FA_ROC_VEH_CHEETAH105-Portrait","FA_ROC_VEH_CHEETAH105-Portrait.png"),   // Shawn1989 10 Dec 2026
        ("FA_ROC_VEH_CHEETAH105-Portrait_BASIC","FA_ROC_VEH_CHEETAH105-Portrait.png"),
        ("FA_ROC_VEH_CHEETAH105-Portrait_HOVER","FA_ROC_VEH_CHEETAH105-Portrait.png"),
        ("FA_ROC_VEH_CM11-Portrait","FA_ROC_VEH_CM11-Portrait.png"),
        ("FA_ROC_VEH_CM11-Portrait_BASIC","FA_ROC_VEH_CM11-Portrait.png"),
        ("FA_ROC_VEH_CM11-Portrait_HOVER","FA_ROC_VEH_CM11-Portrait.png"),
        ("FA_ROC_VEH_CM12-Portrait","FA_ROC_VEH_CM12-Portrait.png"),
        ("FA_ROC_VEH_CM12-Portrait_BASIC","FA_ROC_VEH_CM12-Portrait.png"),
        ("FA_ROC_VEH_CM12-Portrait_HOVER","FA_ROC_VEH_CM12-Portrait.png"),
        ("FA_ROC_VEH_CM21-Portrait","FA_ROC_VEH_CM21-Portrait.png"),
        ("FA_ROC_VEH_CM21-Portrait_BASIC","FA_ROC_VEH_CM21-Portrait.png"),
        ("FA_ROC_VEH_CM21-Portrait_HOVER","FA_ROC_VEH_CM21-Portrait.png"),
        ("FA_ROC_VEH_CM32-Portrait","FA_ROC_VEH_CM32-Portrait.png"),
        ("FA_ROC_VEH_CM32-Portrait_BASIC","FA_ROC_VEH_CM32-Portrait.png"),
        ("FA_ROC_VEH_CM32-Portrait_HOVER","FA_ROC_VEH_CM32-Portrait.png"),
        ("FA_ROC_VEH_CM33-Portrait","FA_ROC_VEH_CM33-Portrait.png"),
        ("FA_ROC_VEH_CM33-Portrait_BASIC","FA_ROC_VEH_CM33-Portrait.png"),
        ("FA_ROC_VEH_CM33-Portrait_HOVER","FA_ROC_VEH_CM33-Portrait.png"),
        ("FA_ROC_VEH_CM34-Portrait","FA_ROC_VEH_CM34-Portrait.png"),
        ("FA_ROC_VEH_CM34-Portrait_BASIC","FA_ROC_VEH_CM34-Portrait.png"),
        ("FA_ROC_VEH_CM34-Portrait_HOVER","FA_ROC_VEH_CM34-Portrait.png"),
        ("FA_ROC_VEH_ANTELOPE-Portrait","FA_ROC_VEH_ANTELOPE-Portrait.png"),
        ("FA_ROC_VEH_ANTELOPE-Portrait_BASIC","FA_ROC_VEH_ANTELOPE-Portrait.png"),
        ("FA_ROC_VEH_ANTELOPE-Portrait_HOVER","FA_ROC_VEH_ANTELOPE-Portrait.png"),
        ("FA_ROC_VEH_HF2E-Portrait","FA_ROC_VEH_HF2E-Portrait.png"),
        ("FA_ROC_VEH_HF2E-Portrait_BASIC","FA_ROC_VEH_HF2E-Portrait.png"),
        ("FA_ROC_VEH_HF2E-Portrait_HOVER","FA_ROC_VEH_HF2E-Portrait.png"),
        ("FA_ROC_VEH_KF6-Portrait","FA_ROC_VEH_KF6-Portrait.png"),
        ("FA_ROC_VEH_KF6-Portrait_BASIC","FA_ROC_VEH_KF6-Portrait.png"),
        ("FA_ROC_VEH_KF6-Portrait_HOVER","FA_ROC_VEH_KF6-Portrait.png"),
        ("FA_ROC_VEH_LSW2-Portrait","FA_ROC_VEH_LSW2-Portrait.png"),
        ("FA_ROC_VEH_LSW2-Portrait_BASIC","FA_ROC_VEH_LSW2-Portrait.png"),
        ("FA_ROC_VEH_LSW2-Portrait_HOVER","FA_ROC_VEH_LSW2-Portrait.png"),
        ("FA_ROC_VEH_M110A2-Portrait","FA_ROC_VEH_M110A2-Portrait.png"),
        ("FA_ROC_VEH_M110A2-Portrait_BASIC","FA_ROC_VEH_M110A2-Portrait.png"),
        ("FA_ROC_VEH_M110A2-Portrait_HOVER","FA_ROC_VEH_M110A2-Portrait.png"),
        ("FA_ROC_VEH_MTWV-Portrait","FA_ROC_VEH_MTWV-Portrait.png"),
        ("FA_ROC_VEH_MTWV-Portrait_BASIC","FA_ROC_VEH_MTWV-Portrait.png"),
        ("FA_ROC_VEH_MTWV-Portrait_HOVER","FA_ROC_VEH_MTWV-Portrait.png"),
        ("FA_ROC_VEH_TB2000-Portrait","FA_ROC_VEH_TB2000-Portrait.png"),
        ("FA_ROC_VEH_TB2000-Portrait_BASIC","FA_ROC_VEH_TB2000-Portrait.png"),
        ("FA_ROC_VEH_TB2000-Portrait_HOVER","FA_ROC_VEH_TB2000-Portrait.png"),
        ("FA_ROC_VEH_TK3-Portrait","FA_ROC_VEH_TK3-Portrait.png"),
        ("FA_ROC_VEH_TK3-Portrait_BASIC","FA_ROC_VEH_TK3-Portrait.png"),
        ("FA_ROC_VEH_TK3-Portrait_HOVER","FA_ROC_VEH_TK3-Portrait.png"),
        ("FA_ROC_VEH_TK3V2-Portrait","FA_ROC_VEH_TK3V2-Portrait.png"),
        ("FA_ROC_VEH_TK3V2-Portrait_BASIC","FA_ROC_VEH_TK3V2-Portrait.png"),
        ("FA_ROC_VEH_TK3V2-Portrait_HOVER","FA_ROC_VEH_TK3V2-Portrait.png"),
        ("FA_ROC_VEH_F16A-Portrait","FA_ROC_VEH_F16A-Portrait.png"),
        ("FA_ROC_VEH_F16A-Portrait_BASIC","FA_ROC_VEH_F16A-Portrait.png"),
        ("FA_ROC_VEH_F16A-Portrait_HOVER","FA_ROC_VEH_F16A-Portrait.png"),
        ("FA_ROC_VEH_F5F-Portrait","FA_ROC_VEH_F5F-Portrait.png"),
        ("FA_ROC_VEH_F5F-Portrait_BASIC","FA_ROC_VEH_F5F-Portrait.png"),
        ("FA_ROC_VEH_F5F-Portrait_HOVER","FA_ROC_VEH_F5F-Portrait.png"),
        ("FA_ROC_VEH_FCK1-Portrait","FA_ROC_VEH_FCK1-Portrait.png"),
        ("FA_ROC_VEH_FCK1-Portrait_BASIC","FA_ROC_VEH_FCK1-Portrait.png"),
        ("FA_ROC_VEH_FCK1-Portrait_HOVER","FA_ROC_VEH_FCK1-Portrait.png"),
        ("FA_ROC_VEH_MIRAGE-Portrait","FA_ROC_VEH_MIRAGE-Portrait.png"),
        ("FA_ROC_VEH_MIRAGE-Portrait_BASIC","FA_ROC_VEH_MIRAGE-Portrait.png"),
        ("FA_ROC_VEH_MIRAGE-Portrait_HOVER","FA_ROC_VEH_MIRAGE-Portrait.png"),
        ("FA_ROC_VEH_C130-Portrait","FA_ROC_VEH_C130-Portrait.png"),
        ("FA_ROC_VEH_C130-Portrait_BASIC","FA_ROC_VEH_C130-Portrait.png"),
        ("FA_ROC_VEH_C130-Portrait_HOVER","FA_ROC_VEH_C130-Portrait.png"),
        ("FA_ROC_VEH_EC225-Portrait","FA_ROC_VEH_EC225-Portrait.png"),
        ("FA_ROC_VEH_EC225-Portrait_BASIC","FA_ROC_VEH_EC225-Portrait.png"),
        ("FA_ROC_VEH_EC225-Portrait_HOVER","FA_ROC_VEH_EC225-Portrait.png"),
        ("FA_ROC_VEH_CHX2-Portrait","FA_ROC_VEH_CHX2-Portrait.png"),
        ("FA_ROC_VEH_CHX2-Portrait_BASIC","FA_ROC_VEH_CHX2-Portrait.png"),
        ("FA_ROC_VEH_CHX2-Portrait_HOVER","FA_ROC_VEH_CHX2-Portrait.png"),
        // Shawn 28 Nov 16:5x: FGM-148 and SMAW team art (Drive 1HwYYFV2...), 816x549, right-aligned crop (no BROKEN ARROW mark), vanilla bottom fade.
        ("FA_ROC_INF_FGM148_TEAM-Portrait","FA_ROC_INF_FGM148_TEAM-Portrait.png"),
        ("FA_ROC_INF_FGM148_TEAM-Portrait_BASIC","FA_ROC_INF_FGM148_TEAM-Portrait.png"),
        ("FA_ROC_INF_FGM148_TEAM-Portrait_HOVER","FA_ROC_INF_FGM148_TEAM-Portrait.png"),
        ("FA_ROC_INF_SMAW_TEAM-Portrait","FA_ROC_INF_SMAW_TEAM-Portrait.png"),
        ("FA_ROC_INF_TOW2A_TEAM-Portrait","FA_ROC_INF_TOW2A_TEAM-Portrait.png"),
        ("FA_ROC_INF_TOW2A_TEAM-Portrait_BASIC","FA_ROC_INF_TOW2A_TEAM-Portrait.png"),
        ("FA_ROC_INF_TOW2A_TEAM-Portrait_HOVER","FA_ROC_INF_TOW2A_TEAM-Portrait.png"),
        ("FA_ROC_INF_DMS_TEAM-Portrait","FA_ROC_INF_DMS_TEAM-Portrait.png"),
        ("FA_ROC_INF_DMS_TEAM-Portrait_BASIC","FA_ROC_INF_DMS_TEAM-Portrait.png"),
        ("FA_ROC_INF_DMS_TEAM-Portrait_HOVER","FA_ROC_INF_DMS_TEAM-Portrait.png"),
        ("FA_ROC_INF_ASSC-Portrait","FA_ROC_INF_ASSC-Portrait.png"),
        ("FA_ROC_INF_ASSC-Portrait_BASIC","FA_ROC_INF_ASSC-Portrait.png"),
        ("FA_ROC_INF_ASSC-Portrait_HOVER","FA_ROC_INF_ASSC-Portrait.png"),
        ("FA_ROC_INF_SMAW_TEAM-Portrait_BASIC","FA_ROC_INF_SMAW_TEAM-Portrait.png"),
        ("FA_ROC_INF_SMAW_TEAM-Portrait_HOVER","FA_ROC_INF_SMAW_TEAM-Portrait.png"),
        ("FA_ROC_INF_RESERVE_MARINE-Portrait","FA_ROC_INF_RESERVE_MARINE-Portrait.png"),
        ("FA_ROC_INF_RESERVE_MARINE-Portrait_BASIC","FA_ROC_INF_RESERVE_MARINE-Portrait.png"),
        ("FA_ROC_INF_RESERVE_MARINE-Portrait_HOVER","FA_ROC_INF_RESERVE_MARINE-Portrait.png"),
        ("FA_ROC_INF_MECH_RIFLEMEN-Portrait","FA_ROC_INF_MECH_RIFLEMEN-Portrait.png"),
        ("FA_ROC_INF_MECH_RIFLEMEN-Portrait_BASIC","FA_ROC_INF_MECH_RIFLEMEN-Portrait.png"),
        ("FA_ROC_INF_MECH_RIFLEMEN-Portrait_HOVER","FA_ROC_INF_MECH_RIFLEMEN-Portrait.png"),
        ("outline\\FA_BLACK_EAGLE-Label","FA_BLACK_EAGLE-Label.png"),
        // A distinct address avoids a native UI item retaining the previous gray sprite.
        ("FA_BLACK_EAGLE_WHITE-Label","FA_BLACK_EAGLE-Label.png"),
        ("outline\\FA_BLACK_EAGLE_WHITE-Label","FA_BLACK_EAGLE-Label.png"),
    };
    static readonly Dictionary<string,byte[]> png=new();
    static readonly Dictionary<string,Sprite> made=new();
    static readonly Dictionary<string,string> onDemand=new();   // address -> embedded picture (focolate cards, European squads)
    static int onDemandMade;
    static bool broken,logged;
    public static void Install(HarmonyLib.Harmony harmony)
    {
        var asm=typeof(CardIcons).Assembly;
        foreach(var (address,resource) in Icons)
        {
            if(png.ContainsKey(resource))continue;
            using var s=asm.GetManifestResourceStream("FreedomArrow.icons."+resource)??throw new InvalidOperationException("missing embedded icon "+resource);
            using var m=new MemoryStream();s.CopyTo(m);png[resource]=m.ToArray();
        }
        // focolate's unit cards (Osama 28 Nov 2026 18:0x "implement them into the game"): 172 JPEGs, FA_FOC_<unit id>-Portrait. Each is decoded only when
        // a card asks for it and is kept DXT-compressed (about 0.2 MB, not 1.8 MB), so 172 cards do not add ~300 MB to every session.
        // FA_EU_INF_<name>-Portrait.png: the European squads (Osama 29 Dec 2026 03:02 "need to make some unit cards"), with the soft fade at the bottom; loaded the same way.
        const string FocPrefix="FreedomArrow.icons.FA_FOC_",SquadPrefix="FreedomArrow.icons.FA_EU_INF_";
        foreach(var name in asm.GetManifestResourceNames())
            if(name.StartsWith(FocPrefix)&&name.EndsWith("-Portrait.jpg")||name.StartsWith(SquadPrefix)&&name.EndsWith("-Portrait.png"))
            {
                var addr=name.Substring("FreedomArrow.icons.".Length,name.Length-"FreedomArrow.icons.".Length-4);
                foreach(var suffix in new[]{"","_BASIC","_HOVER"})onDemand[addr+suffix]=name;
                CardArt.Register(name,addr+"_BASIC",addr+"_HOVER");
            }
        // Battle card cut-out and hover art (CardArt.cs, Lateralus 10 Dec 2026): every card picture with a mask gets its own _BASIC/_HOVER.
        foreach(var (address,resource) in Icons)
            // Black Eagle's portrait is a crop of a larger screenshot (Rect in Make), so it keeps the card picture.
            if(address.EndsWith("_BASIC")&&resource!="FA_BLACK_EAGLE-Portrait.png")CardArt.Register("FreedomArrow.icons."+resource,address,address.Substring(0,address.Length-6)+"_HOVER");
        var seed=new HarmonyMethod(typeof(CardIcons),nameof(Seed));
        harmony.Patch(AccessTools.Method(typeof(IconsLoader),nameof(IconsLoader.LoadSprite)),prefix:seed);
        harmony.Patch(AccessTools.Method(typeof(IconsLoader),nameof(IconsLoader.LoadSpriteAsync)),prefix:seed);
        MelonLogger.Msg($"FREEDOM_ARROW_CARD_ICONS installed: {Icons.Length} sprite addresses; 19 portraits, 10 right-facing cutouts, existing ground icons; {onDemand.Count/3} focolate and European cards on demand; battle card cut-out/hover art for {CardArt.Variants/2} card pictures (CardArt.cs)");
    }
    public static void Seed(string __0)
    {
        if(broken||!Runtime.IsApplied)return;
        try
        {
            var cache=IconsLoader._sprites;
            if(cache==null)return;
            // The game empties this cache only as a whole, so the first icon stands for all of them; the one asked for is checked too (see ChinaUi.SeedFor).
            if(!Holds(cache,Icons[0].address)||__0!=null&&resources.ContainsKey(__0)&&!CardArt.Has(__0)&&!Holds(cache,__0))
            foreach(var (address,resource) in Icons)
            {
                if(CardArt.Has(address))continue;   // built on demand below
                // IconsLoader.Dispose can destroy cached sprites; make a new one when ours is gone.
                if(!made.TryGetValue(resource,out var sprite)||sprite==null)made[resource]=sprite=Make(resource);
                if(cache.TryGetValue(address,out var have)&&have!=null&&have.Pointer==sprite.Pointer)continue;
                cache[address]=sprite;
            }
            if(CardArt.Has(__0))
            {
                var art=CardArt.Get(__0);
                if(art!=null){if(!cache.TryGetValue(__0,out var was)||was==null||was.Pointer!=art.Pointer)cache[__0]=art;}
                else Seed(__0);   // CardArt turned itself off: fall back to the card picture
            }
            else if(__0!=null&&onDemand.TryGetValue(__0,out var jpg))
            {
                if(!made.TryGetValue(jpg,out var card)||card==null)
                {
                    made[jpg]=card=MakeOnDemand(jpg);
                    if(++onDemandMade<=3||onDemandMade%25==0)MelonLogger.Msg($"FREEDOM_ARROW_CARD_ICONS focolate card {__0} made ({onDemandMade} so far)");
                }
                if(!cache.TryGetValue(__0,out var had)||had==null||had.Pointer!=card.Pointer)cache[__0]=card;
            }
            if(!logged){logged=true;MelonLogger.Msg("FREEDOM_ARROW_CARD_ICONS cached: ground icons plus Su-75, Su-47, Su-57D, YF-23, F-21, Karatel, XM30, Abrams X and X-47B portraits, 8 PLA infantry portraits and right-facing cutouts");}
        }
        catch(Exception x)
        {
            broken=true;
            MelonLogger.Error("FREEDOM_ARROW_CARD_ICONS_FAILED: off for this session; custom images unavailable; inspect installation. "+x.Message);
        }
    }
    static readonly Dictionary<string,string> resources=Icons.GroupBy(i=>i.address).ToDictionary(g=>g.Key,g=>g.Last().resource);
    static bool Holds(Il2CppSystem.Collections.Generic.Dictionary<string,Sprite> cache,string address)
        =>made.TryGetValue(resources[address],out var ours)&&ours!=null&&cache.TryGetValue(address,out var have)&&have!=null&&have.Pointer==ours.Pointer;
    static Sprite MakeOnDemand(string resource)
    {
        byte[] bytes;
        using(var st=typeof(CardIcons).Assembly.GetManifestResourceStream(resource)??throw new InvalidOperationException("missing embedded card "+resource))
        using(var m=new MemoryStream()){st.CopyTo(m);bytes=m.ToArray();}
        var tex=new Texture2D(2,2,TextureFormat.RGB24,false){name=resource,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
        if(!ImageConversion.LoadImage(tex,(Il2CppStructArray<byte>)bytes,false))throw new InvalidOperationException("card did not decode: "+resource);
        int w=tex.width,h=tex.height;
        // Lateralus 19 Dec 2026 (thread 1583991972694196339, "maintain aspect ratios"): the cards are 816x550 and Unity compresses only sizes that are
        // multiples of 4 ("not multiples of 4. Compress will not work": 7,872 log lines 15-19 Dec, each card kept at ~1.8 MB). The picture is copied into
        // the next multiple of 4 (816x552) with its edge pixels repeated, and the sprite shows only the original 816x550, so nothing is scaled or cut.
        if((w&3)!=0||(h&3)!=0)
        {
            int pw=(w+3)&~3,ph=(h+3)&~3;
            var src=tex.GetPixels32();var dst=new Color32[pw*ph];
            for(int y=0;y<ph;y++){int sy=Math.Min(y,h-1);for(int x=0;x<pw;x++)dst[y*pw+x]=src[sy*w+Math.Min(x,w-1)];}
            UnityEngine.Object.Destroy(tex);
            tex=new Texture2D(pw,ph,TextureFormat.RGB24,false){name=resource,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            tex.SetPixels32(dst);tex.Apply(false);
        }
        tex.Compress(true);tex.Apply(false,true);tex.hideFlags=HideFlags.HideAndDontSave;
        // Unity rows run bottom-up: rows 0..h-1 are the picture, the repeated rows sit above it.
        var sprite=Sprite.Create(tex,new Rect(0,0,w,h),new Vector2(0.5f,0.5f),100f);
        sprite.name=resource.Substring("FreedomArrow.icons.".Length);sprite.hideFlags=HideFlags.HideAndDontSave;
        return sprite;
    }
    static Sprite Make(string address)
    {
        bool cutout=address is "FA_SU75-Label.png" or "FA_US_XQ58A-Label.png" or "FA_US_F111-Label.png" or "FA_CN_VUT10-Label.png" or "FA_CN_PHZ11-Label.png" or "FA_CN_J50-Label.png" or "FA_SU47-Label.png" or "FA_SU57D-Label.png" or "FA_YF23-Label.png" or "FA_F14-Label.png" or "FA_X47-Label.png" or "FA_KARATEL-Label.png" or "FA_XM30-Label.png" or "FA_ABRAMSX-Label.png" or "FA_LOSAT-Label.png" or "FA_BLACK_EAGLE-Label.png";
        var tex=new Texture2D(2,2,TextureFormat.RGBA32,cutout){name=address,wrapMode=TextureWrapMode.Clamp,filterMode=cutout?FilterMode.Trilinear:FilterMode.Bilinear};
        // Preserve the approved source PNGs exactly. Mirror only these aircraft label textures for native right-facing UI.
        bool mirror=address is "FA_SU75-Label.png" or "FA_CN_J50-Label.png" or "FA_SU47-Label.png" or "FA_SU57D-Label.png" or "FA_YF23-Label.png" or "FA_F14-Label.png";
        if(!ImageConversion.LoadImage(tex,(Il2CppStructArray<byte>)png[address],!cutout))throw new InvalidOperationException("icon did not decode: "+address);
        if(cutout)
        {
            var source=tex.GetPixels32();var flipped=new Il2CppStructArray<Color32>(source.Length);int w=tex.width,h=tex.height;
            var alpha=new byte[source.Length];for(int i=0;i<alpha.Length;i++)alpha[i]=source[i].a;
            var clean=CutoutMask.Clean(alpha,w,h);
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                int from=y*w+(mirror?w-1-x:x);var pixel=source[from];
                // White hidden RGB avoids a dark fringe when mip levels average transparent pixels.
                flipped[y*w+x]=clean[from]==0?new Color32(255,255,255,0):new Color32(pixel.r,pixel.g,pixel.b,255);
            }
            tex.SetPixels32(flipped);tex.Apply(true,true);
        }
        if(address=="FA_BLACK_EAGLE-Label.png")
            MelonLogger.Msg($"FREEDOM_ARROW_BLACK_EAGLE_CARD made: {tex.width}x{tex.height}; cutout={cutout}; png_sha256={Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(png[address])).ToLowerInvariant()}");
        if(address=="FA_BLACK_EAGLE-Portrait.png")
            MelonLogger.Msg($"FREEDOM_ARROW_BLACK_EAGLE_PORTRAIT made: {tex.width}x{tex.height}; png_sha256={Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(png[address])).ToLowerInvariant()}");
        tex.hideFlags=HideFlags.HideAndDontSave;
        // Sam's supplied screenshot is embedded verbatim. Frame the full tank in the UI;
        // these are source-image pixels (Unity's rectangle origin is bottom-left).
        var rect=address=="FA_BLACK_EAGLE-Portrait.png" ? new Rect(220,269,1600,800) : new Rect(0,0,tex.width,tex.height);
        var sprite=Sprite.Create(tex,rect,new Vector2(0.5f,0.5f),100f);
        sprite.name=address.Substring(address.LastIndexOf('\\')+1);
        sprite.hideFlags=HideFlags.HideAndDontSave;
        return sprite;
    }
}
