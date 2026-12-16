// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AUTOMATISCH ERZEUGT von tools/winter_deco.py - NICHT VON HAND AENDERN.
// Winter- und Weihnachtsdeko fuer Hollowmere im Winter (innen und aussen): Atlas villa_props_13..14.png, Eintraege wie WinterManorData.Props.
// Platzierung und Pruefung: tools/wm_deco/plan.py.

using UnityEngine;

namespace UnknownsColdCase;

internal static class WinterManorDeco
{
    public static readonly (string Kind, int Atlas, int X, int Y, int W, int H, float WorldX, float WorldY, float BaseY, float FootX0, float FootX1)[] Props =
    {
        ("deko_obstkiste", 13, 1313, 90, 169, 109, -16.728f, 10.081f, 10.200f, -16.580f, -15.820f),   // kitchen
        ("deko_punschtopf", 13, 150, 65, 135, 134, -12.022f, 10.181f, 10.300f, -11.870f, -11.330f),   // kitchen
        ("deko_weihnachtsstern", 13, 0, 65, 146, 134, -11.206f, 13.081f, 13.200f, -10.975f, -10.525f),   // kitchen
        ("deko_kaminholz", 13, 621, 74, 147, 125, -16.709f, 11.431f, 11.550f, -16.560f, -15.940f),   // kitchen
        ("deko_adventskalender", 13, 1497, 421, 171, 171, -12.384f, 8.781f, 8.900f, -12.240f, -11.460f),   // kitchen
        ("deko_schlitten_holz", 13, 778, 373, 184, 219, -8.675f, 9.581f, 9.700f, -8.500f, -7.700f),   // laundry
        ("deko_stiefel", 14, 944, 419, 107, 93, -7.834f, 11.081f, 11.200f, -7.716f, -7.284f),   // laundry
        ("deko_deckenkorb_fest", 13, 1177, 87, 132, 112, -7.162f, 10.881f, 11.000f, -6.975f, -6.525f),   // laundry
        ("deko_geschenkberg", 13, 1385, 220, 160, 147, -5.250f, 6.381f, 6.500f, -5.100f, -4.400f),   // seance
        ("deko_weihnachtsstern", 13, 0, 65, 146, 134, 4.744f, 11.481f, 11.600f, 4.975f, 5.425f),   // seance
        ("deko_kerzenstaender", 13, 648, 636, 135, 259, -5.722f, 7.281f, 7.400f, -5.550f, -5.050f),   // seance
        ("deko_zapfenkorb", 14, 490, 413, 126, 99, 7.906f, 9.481f, 9.600f, 8.025f, 8.575f),   // radio
        ("deko_laterne", 13, 948, 81, 97, 118, 7.697f, 7.781f, 7.900f, 7.816f, 8.184f),   // radio
        ("deko_schlitten_holz", 13, 778, 373, 184, 219, 10.025f, 13.081f, 13.200f, 10.200f, 11.000f),   // boxroom
        ("deko_deckenkorb", 13, 1177, 87, 132, 112, 11.188f, 10.331f, 10.450f, 11.306f, 11.894f),   // boxroom
        ("deko_kerzenstaender", 13, 648, 636, 135, 259, 14.978f, 7.481f, 7.600f, 15.150f, 15.650f),   // observatory
        ("deko_girlande_sterne", 14, 1302, 192, 336, 57, 10.300f, 9.800f, 9.800f, 10.300f, 12.400f),   // observatory
        ("deko_kaminholz", 13, 621, 74, 147, 125, -11.459f, 4.081f, 4.200f, -11.310f, -10.690f),   // boiler
        ("deko_zapfenkorb", 14, 490, 413, 126, 99, -15.594f, 1.181f, 1.300f, -15.475f, -14.925f),   // boiler
        ("deko_holzstapel", 13, 1134, 397, 219, 195, -16.634f, 1.831f, 1.950f, -16.450f, -15.450f),   // boiler
        ("deko_girlande", 14, 920, 135, 216, 38, -16.455f, -0.180f, -0.200f, -16.455f, -15.105f),   // library
        ("deko_girlande", 14, 420, 135, 496, 38, -12.400f, -0.180f, -0.200f, -12.400f, -9.300f),   // library
        ("deko_geschenkberg", 13, 1385, 220, 160, 147, -10.800f, -1.119f, -1.000f, -10.650f, -9.950f),   // library
        ("deko_deckenkorb", 13, 1177, 87, 132, 112, -7.862f, -0.919f, -0.800f, -7.744f, -7.156f),   // library
        ("deko_weihnachtsstern", 13, 0, 65, 146, 134, -16.056f, -1.019f, -0.900f, -15.825f, -15.375f),   // library
        ("deko_krippe", 13, 557, 373, 217, 219, -13.678f, -7.119f, -7.000f, -13.550f, -12.450f),   // chapel
        ("deko_kerzenstaender", 13, 648, 636, 135, 259, -15.672f, -6.069f, -5.950f, -15.500f, -15.000f),   // chapel
        ("deko_weihnachtsstern", 13, 0, 65, 146, 134, -15.056f, -8.019f, -7.900f, -14.825f, -14.375f),   // chapel
        ("deko_kranz", 14, 942, 185, 61, 64, -14.741f, -5.300f, -5.200f, -14.741f, -14.359f),   // chapel
        ("deko_girlande_bogen", 14, 1750, 435, 256, 77, -4.000f, 5.700f, 5.200f, -4.000f, -2.400f),   // hall
        ("deko_girlande_bogen", 14, 620, 415, 320, 97, 2.700f, 5.700f, 5.200f, 2.700f, 4.700f),   // hall
        ("deko_lichter_treppe", 13, 0, 203, 453, 164, -1.419f, 4.950f, 5.796f, -1.950f, 1.950f),   // hall
        ("deko_geschenkberg", 13, 1385, 220, 160, 147, -3.900f, 3.831f, 3.950f, -3.750f, -3.050f),   // hall
        ("deko_weihnachtsstern_frei", 13, 0, 65, 146, 134, -2.906f, 3.181f, 3.300f, -2.788f, -2.113f),   // hall
        ("deko_pyramide", 13, 1357, 405, 136, 187, 4.175f, -1.119f, -1.000f, 4.350f, 4.850f),   // hall
        ("deko_kranz", 14, 1334, 429, 79, 83, 5.053f, 5.600f, 5.200f, 5.053f, 5.547f),   // hall
        ("deko_mistel", 14, 1564, 432, 49, 80, 5.847f, 3.900f, 2.500f, 5.847f, 6.153f),   // hall
        ("deko_fussmatte", 14, 1417, 432, 143, 80, -0.447f, -9.700f, -9.180f, -0.447f, 0.447f),   // hall
        ("deko_skier", 13, 0, 596, 179, 299, -1.859f, -7.119f, -7.000f, -1.741f, -0.859f),   // hall
        ("deko_obstkiste", 13, 1313, 90, 169, 109, -5.978f, -7.569f, -7.450f, -5.830f, -5.070f),   // booth
        ("deko_geschenkberg_frei", 13, 1385, 220, 160, 147, -5.000f, -7.419f, -7.300f, -4.881f, -4.119f),   // booth
        ("deko_laterne", 13, 948, 81, 97, 118, 4.297f, -7.819f, -7.700f, 4.416f, 4.784f),   // makeup
        ("deko_girlande", 14, 1140, 138, 248, 35, 4.145f, -6.150f, -6.200f, 4.145f, 5.695f),   // makeup
        ("deko_weihnachtsstern", 13, 0, 65, 146, 134, 7.994f, -0.619f, -0.500f, 8.225f, 8.675f),   // gallery
        ("deko_weihnachtsstern", 13, 0, 65, 146, 134, 6.094f, -6.419f, -6.300f, 6.325f, 6.775f),   // gallery
        ("deko_girlande", 14, 0, 127, 416, 46, 11.700f, 5.920f, 5.200f, 11.700f, 14.300f),   // trophy
        ("deko_eisenbahn", 13, 462, 71, 155, 128, 12.516f, 1.131f, 1.250f, 12.634f, 13.366f),   // trophy
        ("deko_zapfenkorb", 14, 490, 413, 126, 99, 11.606f, 4.281f, 4.400f, 11.725f, 12.275f),   // trophy
        ("deko_strumpf_l", 14, 1230, 191, 34, 58, 13.884f, 0.190f, -0.460f, 13.884f, 14.096f),   // fireplace
        ("deko_strumpf_r", 14, 1268, 191, 30, 58, 15.196f, 0.190f, -0.460f, 15.196f, 15.384f),   // fireplace
        ("deko_girlande", 14, 0, 99, 672, 24, 9.400f, 0.200f, 0.200f, 9.400f, 13.600f),   // fireplace
        ("deko_schwibbogen", 14, 0, 329, 88, 77, 13.875f, 0.530f, -0.460f, 13.875f, 14.425f),   // fireplace
        ("deko_geschenkberg", 13, 1385, 220, 160, 147, 11.800f, -2.019f, -1.900f, 11.950f, 12.650f),   // fireplace
        ("deko_schaukelpferd", 13, 1000, 212, 175, 155, 10.453f, -2.719f, -2.600f, 10.600f, 11.400f),   // fireplace
        ("deko_kerzenstaender", 13, 648, 636, 135, 259, 12.678f, -3.469f, -3.350f, 12.850f, 13.350f),   // fireplace
        ("deko_kranz", 14, 1334, 429, 79, 83, 16.053f, 0.500f, 0.200f, 16.053f, 16.547f),   // fireplace
        ("deko_plaetzchen", 14, 1728, 141, 49, 32, 14.497f, -1.290f, -2.180f, 14.497f, 14.803f),   // fireplace
        ("deko_girlande", 14, 1392, 138, 208, 35, 12.600f, -4.170f, -4.200f, 12.600f, 13.900f),   // study
        ("deko_weihnachtsstern", 13, 0, 65, 146, 134, 9.144f, -5.219f, -5.100f, 9.375f, 9.825f),   // study
        ("deko_geschenkberg", 13, 1385, 220, 160, 147, 12.000f, -6.619f, -6.500f, 12.150f, 12.850f),   // study
        ("deko_schneehaufen", 13, 1701, 228, 222, 139, 17.306f, -6.619f, -6.500f, 17.475f, 18.525f),   // terrace
        ("deko_tanne", 13, 1694, 1039, 338, 323, 21.244f, 4.781f, 4.900f, 21.850f, 22.750f),   // terrace
        ("deko_schneeschaufel", 13, 966, 381, 164, 211, 17.887f, 4.681f, 4.800f, 18.006f, 18.794f),   // terrace
        ("deko_spuren", 13, 0, 899, 804, 463, 17.406f, -4.206f, -1.292f, 17.406f, 22.431f),   // terrace terrasse
        ("deko_weihnachtsstern", 13, 0, 65, 146, 134, 23.744f, 10.481f, 10.600f, 23.975f, 24.425f),   // greenhouse
        ("deko_weihnachtsstern_frei", 13, 0, 65, 146, 134, 27.544f, 2.981f, 3.100f, 27.663f, 28.337f),   // greenhouse
        ("deko_eiszapfen", 14, 225, 334, 1504, 72, 23.300f, 1.750f, 2.200f, 23.300f, 32.700f),   // -
        ("deko_schneemann_klein", 13, 1191, 652, 263, 243, 4.278f, -13.519f, -13.400f, 4.850f, 5.350f),   // driveway
        ("deko_schneehaufen", 13, 1701, 228, 222, 139, -1.294f, -15.519f, -15.400f, -1.125f, -0.075f),   // driveway
        ("deko_schubkarre", 13, 1179, 220, 202, 147, -3.631f, -14.319f, -14.200f, -3.450f, -2.550f),   // driveway
        ("deko_eiszapfen", 14, 1336, 253, 416, 72, -16.700f, -10.650f, -10.200f, -16.700f, -14.100f),   // crewcamp
        ("deko_eiszapfen", 14, 852, 253, 480, 72, -11.400f, -10.650f, -10.200f, -11.400f, -8.400f),   // crewcamp
        ("deko_eiszapfen", 14, 388, 177, 304, 72, -7.200f, -10.650f, -10.200f, -7.200f, -5.300f),   // crewcamp
        ("deko_spuren", 13, 1326, 1570, 123, 478, -12.713f, -13.319f, -10.311f, -12.713f, -11.944f),   // crewcamp lager
        ("deko_eis_brunnen", 13, 1486, 92, 306, 107, 13.037f, -17.131f, -18.204f, 12.850f, 15.150f),   // fountain
        ("deko_futterkrippe", 13, 1458, 668, 244, 227, 18.838f, -17.719f, -17.600f, 19.050f, 20.150f),   // fountain
        ("deko_tanne", 13, 1694, 1039, 338, 323, 9.444f, -21.119f, -21.000f, 10.050f, 10.950f),   // fountain
        ("deko_tanne", 13, 1694, 1039, 338, 323, 15.444f, -21.119f, -21.000f, 16.050f, 16.950f),   // fountain
        ("deko_schneelaterne", 13, 1549, 223, 148, 144, 11.137f, -18.519f, -18.400f, 11.280f, 11.920f),   // fountain
        ("deko_schneelaterne", 13, 1549, 223, 148, 144, 15.737f, -18.519f, -18.400f, 15.880f, 16.520f),   // fountain
        ("deko_schneeengel", 13, 745, 207, 251, 160, 15.216f, -14.600f, -13.580f, 15.216f, 16.784f),   // fountain
        ("deko_schneewehe", 14, 0, 410, 486, 102, 14.081f, -12.869f, -12.750f, 14.200f, 17.000f),   // fountain
        ("deko_spuren", 13, 0, 1366, 631, 682, 16.137f, -16.788f, -12.505f, 16.137f, 20.081f),   // fountain brunnenhof
        ("deko_schneelaterne", 13, 1549, 223, 148, 144, 23.538f, -2.119f, -2.000f, 23.680f, 24.320f),   // graveyard
        ("deko_tanne", 13, 1694, 1039, 338, 323, 31.244f, -1.319f, -1.200f, 31.850f, 32.750f),   // graveyard
        ("deko_schneehaufen", 13, 1701, 228, 222, 139, 31.106f, -12.919f, -12.800f, 31.275f, 32.325f),   // graveyard
        ("deko_laterne", 13, 948, 81, 97, 118, 29.897f, -15.519f, -15.400f, 30.016f, 30.384f),   // crypt
        ("deko_weihnachtsstern_frei", 13, 0, 65, 146, 134, 27.244f, -19.119f, -19.000f, 27.363f, 28.037f),   // crypt
        ("deko_eiszapfen", 14, 225, 334, 1504, 72, 7.300f, -10.650f, -10.200f, 7.300f, 16.700f),   // -
        ("deko_eiszapfen", 14, 0, 177, 384, 72, -3.800f, -10.650f, -10.200f, -3.800f, -1.400f),   // driveway
        ("deko_eiszapfen", 14, 0, 253, 848, 72, 1.400f, -10.650f, -10.200f, 1.400f, 6.700f),   // driveway
        ("deko_schnee_aggregat", 13, 787, 649, 400, 246, -15.956f, -20.156f, -21.404f, -16.350f, -13.450f),   // crewcamp aggregat #13
        ("deko_schnee_zelt", 13, 635, 1525, 687, 523, -10.900f, -18.869f, -19.004f, -10.450f, -7.050f),   // crewcamp zelt #14
        ("deko_schnee_zelt_aufgeschlitzt", 13, 808, 922, 576, 440, -16.300f, -14.469f, -14.804f, -15.950f, -13.050f),   // crewcamp zelt_aufgeschlitzt #17
        ("deko_schnee_urne", 14, 1203, 425, 127, 87, 19.600f, 4.500f, 3.596f, 19.650f, 20.350f),   // terrace urne #40
        ("deko_schnee_gartenbank", 13, 1049, 82, 124, 117, 21.637f, -6.656f, -6.504f, 21.650f, 22.450f),   // terrace gartenbank #41
        ("deko_schnee_gartentisch", 14, 696, 179, 242, 70, 19.225f, 0.294f, -0.604f, 19.450f, 20.550f),   // terrace gartentisch #82
        ("deko_schnee_kuebelpflanze", 14, 1055, 425, 144, 87, 17.250f, 7.162f, 5.996f, 17.350f, 17.850f),   // terrace kuebelpflanze #83
        ("deko_schnee_kuebelpflanze", 14, 1055, 425, 144, 87, 17.250f, -7.838f, -9.004f, 17.350f, 17.850f),   // terrace kuebelpflanze #84
        ("deko_schnee_lichtstativ", 14, 92, 330, 129, 76, 4.881f, -10.425f, -11.804f, 5.250f, 5.750f),   // driveway lichtstativ #85
        ("deko_schnee_lichtstativ", 14, 1617, 433, 129, 79, -1.388f, -13.544f, -14.904f, -1.450f, -0.950f),   // driveway lichtstativ #86
        ("deko_schnee_campingtisch", 13, 772, 75, 172, 124, -10.638f, -12.506f, -13.004f, -10.950f, -9.250f),   // crewcamp campingtisch #87
        ("deko_schnee_jeep", 13, 0, 371, 553, 221, -16.087f, -17.050f, -17.904f, -16.050f, -12.750f),   // crewcamp jeep #88
        ("deko_schnee_kabeltrommel", 13, 289, 71, 169, 128, -12.188f, -20.675f, -21.054f, -12.400f, -11.600f),   // crewcamp kabeltrommel #89
        ("deko_schnee_sonnenuhr", 14, 1604, 141, 120, 32, 9.125f, -18.344f, -19.354f, 9.200f, 9.800f),   // fountain sonnenuhr #93
        ("deko_schnee_statue_schleier", 13, 1512, 998, 178, 364, 21.544f, -10.875f, -10.004f, 21.650f, 22.550f),   // terrace statue_schleier #105
        ("deko_schnee_van", 13, 183, 604, 461, 291, -4.438f, -11.988f, -12.304f, -4.350f, -1.650f),   // driveway van #106
        ("deko_schnee_dixi", 14, 1007, 188, 219, 61, -6.288f, -9.931f, -11.604f, -6.150f, -5.350f),   // crewcamp dixi #107
        ("deko_schnee_getraenketisch", 13, 457, 206, 284, 161, 3.512f, -15.406f, -15.754f, 3.450f, 5.350f),   // driveway getraenketisch #131
        ("deko_schnee_laternenpfahl", 13, 1388, 988, 120, 374, 17.631f, 0.582f, 0.416f, 17.870f, 18.130f),   // terrace laternenpfahl #132
        ("deko_schnee_laternenpfahl", 13, 1388, 988, 120, 374, 17.631f, -3.618f, -3.784f, 17.870f, 18.130f),   // terrace laternenpfahl #133
        ("deko_schnee_laternenpfahl", 13, 1388, 988, 120, 374, 21.931f, -2.418f, -2.584f, 22.170f, 22.430f),   // terrace laternenpfahl #134
        ("deko_schnee_laternenpfahl", 13, 1388, 988, 120, 374, 21.931f, -6.318f, -6.484f, 22.170f, 22.430f),   // terrace laternenpfahl #135
        ("deko_schnee_laternenpfahl", 13, 1388, 988, 120, 374, 8.231f, -12.618f, -12.784f, 8.470f, 8.730f),   // fountain laternenpfahl #136
        ("deko_schnee_laternenpfahl", 13, 1388, 988, 120, 374, 8.231f, -15.918f, -16.084f, 8.470f, 8.730f),   // fountain laternenpfahl #137
        ("deko_schnee_laternenpfahl", 13, 1388, 988, 120, 374, 17.831f, -12.618f, -12.784f, 18.070f, 18.330f),   // fountain laternenpfahl #138
        ("deko_schnee_laternenpfahl", 13, 1388, 988, 120, 374, 21.431f, -12.618f, -12.784f, 21.670f, 21.930f),   // fountain laternenpfahl #139
        ("deko_schnee_laternenpfahl", 13, 1388, 988, 120, 374, 21.231f, -15.618f, -15.784f, 21.470f, 21.730f),   // fountain laternenpfahl #140
        ("deko_schnee_laternenpfahl", 13, 1388, 988, 120, 374, 21.231f, -19.618f, -19.784f, 21.470f, 21.730f),   // fountain laternenpfahl #141
    };

    // Sperren am Fuss der grossen Stuecke (genau unter der Grundflaeche: Atlas sortiert sie dann an der Hinterkante)
    public static readonly Vector2[][] Glass =
    {
        new Vector2[] { new(-16.580f, 10.200f), new(-15.820f, 10.200f), new(-15.820f, 10.550f), new(-16.580f, 10.550f) },   // deko_obstkiste
        new Vector2[] { new(-11.870f, 10.300f), new(-11.330f, 10.300f), new(-11.330f, 10.650f), new(-11.870f, 10.650f) },   // deko_punschtopf
        new Vector2[] { new(-10.975f, 13.200f), new(-10.525f, 13.200f), new(-10.525f, 13.550f), new(-10.975f, 13.550f) },   // deko_weihnachtsstern
        new Vector2[] { new(-16.560f, 11.550f), new(-15.940f, 11.550f), new(-15.940f, 11.900f), new(-16.560f, 11.900f) },   // deko_kaminholz
        new Vector2[] { new(-12.240f, 8.900f), new(-11.460f, 8.900f), new(-11.460f, 9.250f), new(-12.240f, 9.250f) },   // deko_adventskalender
        new Vector2[] { new(-8.500f, 9.700f), new(-7.700f, 9.700f), new(-7.700f, 10.050f), new(-8.500f, 10.050f) },   // deko_schlitten_holz
        new Vector2[] { new(-6.975f, 11.000f), new(-6.525f, 11.000f), new(-6.525f, 11.350f), new(-6.975f, 11.350f) },   // deko_deckenkorb_fest
        new Vector2[] { new(-5.100f, 6.500f), new(-4.400f, 6.500f), new(-4.400f, 6.850f), new(-5.100f, 6.850f) },   // deko_geschenkberg
        new Vector2[] { new(4.975f, 11.600f), new(5.425f, 11.600f), new(5.425f, 11.950f), new(4.975f, 11.950f) },   // deko_weihnachtsstern
        new Vector2[] { new(-5.550f, 7.400f), new(-5.050f, 7.400f), new(-5.050f, 7.750f), new(-5.550f, 7.750f) },   // deko_kerzenstaender
        new Vector2[] { new(10.200f, 13.200f), new(11.000f, 13.200f), new(11.000f, 13.550f), new(10.200f, 13.550f) },   // deko_schlitten_holz
        new Vector2[] { new(15.150f, 7.600f), new(15.650f, 7.600f), new(15.650f, 7.950f), new(15.150f, 7.950f) },   // deko_kerzenstaender
        new Vector2[] { new(-11.310f, 4.200f), new(-10.690f, 4.200f), new(-10.690f, 4.550f), new(-11.310f, 4.550f) },   // deko_kaminholz
        new Vector2[] { new(-16.450f, 1.950f), new(-15.450f, 1.950f), new(-15.450f, 2.300f), new(-16.450f, 2.300f) },   // deko_holzstapel
        new Vector2[] { new(-10.650f, -1.000f), new(-9.950f, -1.000f), new(-9.950f, -0.650f), new(-10.650f, -0.650f) },   // deko_geschenkberg
        new Vector2[] { new(-15.825f, -0.900f), new(-15.375f, -0.900f), new(-15.375f, -0.550f), new(-15.825f, -0.550f) },   // deko_weihnachtsstern
        new Vector2[] { new(-13.550f, -7.000f), new(-12.450f, -7.000f), new(-12.450f, -6.650f), new(-13.550f, -6.650f) },   // deko_krippe
        new Vector2[] { new(-15.500f, -5.950f), new(-15.000f, -5.950f), new(-15.000f, -5.600f), new(-15.500f, -5.600f) },   // deko_kerzenstaender
        new Vector2[] { new(-14.825f, -7.900f), new(-14.375f, -7.900f), new(-14.375f, -7.550f), new(-14.825f, -7.550f) },   // deko_weihnachtsstern
        new Vector2[] { new(-3.750f, 3.950f), new(-3.050f, 3.950f), new(-3.050f, 4.300f), new(-3.750f, 4.300f) },   // deko_geschenkberg
        new Vector2[] { new(4.350f, -1.000f), new(4.850f, -1.000f), new(4.850f, -0.650f), new(4.350f, -0.650f) },   // deko_pyramide
        new Vector2[] { new(-5.830f, -7.450f), new(-5.070f, -7.450f), new(-5.070f, -7.100f), new(-5.830f, -7.100f) },   // deko_obstkiste
        new Vector2[] { new(8.225f, -0.500f), new(8.675f, -0.500f), new(8.675f, -0.150f), new(8.225f, -0.150f) },   // deko_weihnachtsstern
        new Vector2[] { new(6.325f, -6.300f), new(6.775f, -6.300f), new(6.775f, -5.950f), new(6.325f, -5.950f) },   // deko_weihnachtsstern
        new Vector2[] { new(11.950f, -1.900f), new(12.650f, -1.900f), new(12.650f, -1.550f), new(11.950f, -1.550f) },   // deko_geschenkberg
        new Vector2[] { new(10.600f, -2.600f), new(11.400f, -2.600f), new(11.400f, -2.250f), new(10.600f, -2.250f) },   // deko_schaukelpferd
        new Vector2[] { new(12.850f, -3.350f), new(13.350f, -3.350f), new(13.350f, -3.000f), new(12.850f, -3.000f) },   // deko_kerzenstaender
        new Vector2[] { new(9.375f, -5.100f), new(9.825f, -5.100f), new(9.825f, -4.750f), new(9.375f, -4.750f) },   // deko_weihnachtsstern
        new Vector2[] { new(12.150f, -6.500f), new(12.850f, -6.500f), new(12.850f, -6.150f), new(12.150f, -6.150f) },   // deko_geschenkberg
        new Vector2[] { new(17.475f, -6.500f), new(18.525f, -6.500f), new(18.525f, -6.150f), new(17.475f, -6.150f) },   // deko_schneehaufen
        new Vector2[] { new(21.850f, 4.900f), new(22.750f, 4.900f), new(22.750f, 5.300f), new(21.850f, 5.300f) },   // deko_tanne
        new Vector2[] { new(23.975f, 10.600f), new(24.425f, 10.600f), new(24.425f, 10.950f), new(23.975f, 10.950f) },   // deko_weihnachtsstern
        new Vector2[] { new(4.850f, -13.400f), new(5.350f, -13.400f), new(5.350f, -13.050f), new(4.850f, -13.050f) },   // deko_schneemann_klein
        new Vector2[] { new(-1.125f, -15.400f), new(-0.075f, -15.400f), new(-0.075f, -15.050f), new(-1.125f, -15.050f) },   // deko_schneehaufen
        new Vector2[] { new(-3.450f, -14.200f), new(-2.550f, -14.200f), new(-2.550f, -13.850f), new(-3.450f, -13.850f) },   // deko_schubkarre
        new Vector2[] { new(19.050f, -17.600f), new(20.150f, -17.600f), new(20.150f, -17.250f), new(19.050f, -17.250f) },   // deko_futterkrippe
        new Vector2[] { new(10.050f, -21.000f), new(10.950f, -21.000f), new(10.950f, -20.600f), new(10.050f, -20.600f) },   // deko_tanne
        new Vector2[] { new(16.050f, -21.000f), new(16.950f, -21.000f), new(16.950f, -20.600f), new(16.050f, -20.600f) },   // deko_tanne
        new Vector2[] { new(11.280f, -18.400f), new(11.920f, -18.400f), new(11.920f, -18.050f), new(11.280f, -18.050f) },   // deko_schneelaterne
        new Vector2[] { new(15.880f, -18.400f), new(16.520f, -18.400f), new(16.520f, -18.050f), new(15.880f, -18.050f) },   // deko_schneelaterne
        new Vector2[] { new(23.680f, -2.000f), new(24.320f, -2.000f), new(24.320f, -1.650f), new(23.680f, -1.650f) },   // deko_schneelaterne
        new Vector2[] { new(31.850f, -1.200f), new(32.750f, -1.200f), new(32.750f, -0.800f), new(31.850f, -0.800f) },   // deko_tanne
        new Vector2[] { new(31.275f, -12.800f), new(32.325f, -12.800f), new(32.325f, -12.450f), new(31.275f, -12.450f) },   // deko_schneehaufen
    };
}
