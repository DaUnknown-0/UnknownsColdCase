// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AUTOMATISCH ERZEUGT von tools/winter_xmas.py - NICHT VON HAND AENDERN.
// Weihnachtsdeko fuer Hollowmere im Winter: Atlas villa_props_10.png, Eintraege wie WinterManorData.Props.

using UnityEngine;

namespace UnknownsColdCase;

internal static class WinterManorXmas
{
    public static readonly (string Kind, int Atlas, int X, int Y, int W, int H, float WorldX, float WorldY, float BaseY, float FootX0, float FootX1)[] Props =
    {
        ("xmas_baum", 10, 162, 573, 338, 451, 3.844f, 1.281f, 1.400f, 3.963f, 5.838f),
        ("xmas_geschenke", 10, 983, 901, 157, 123, 3.109f, 0.381f, 0.500f, 3.228f, 3.972f),
        ("xmas_nussknacker", 10, 1581, 717, 135, 307, -5.622f, 2.281f, 2.400f, -5.503f, -4.897f),
        ("xmas_baum_klein", 10, 504, 765, 201, 259, 4.372f, 12.481f, 12.600f, 4.491f, 5.509f),
        ("xmas_lebkuchenhaus", 10, 1349, 829, 228, 195, -12.312f, 12.281f, 12.400f, -12.194f, -11.006f),
        ("xmas_adventskranz", 10, 0, 845, 158, 179, -14.994f, -6.719f, -6.600f, -14.875f, -14.125f),
        ("xmas_festtafel", 10, 709, 805, 270, 219, 10.156f, -5.719f, -5.600f, 10.275f, 11.725f),
        ("xmas_geschenke", 10, 983, 901, 157, 123, 9.909f, 2.981f, 3.100f, 10.028f, 10.772f),
        ("xmas_holzkiste", 10, 1144, 853, 201, 171, 15.772f, -1.719f, -1.600f, 15.891f, 16.909f),
        ("xmas_schlitten", 10, 364, 342, 329, 227, 1.972f, -12.919f, -12.800f, 2.091f, 3.909f),
        ("xmas_rentier_a", 10, 1720, 749, 220, 275, 8.812f, -14.719f, -14.600f, 8.931f, 10.069f),
        ("xmas_rentier_b", 10, 0, 310, 360, 259, 16.675f, -18.319f, -18.200f, 16.794f, 18.806f),
        ("xmas_schneemann", 10, 697, 262, 254, 307, 20.706f, 7.081f, 7.200f, 20.825f, 22.175f),
    };

    // Glas-Sperren am Fuss der grossen Stuecke (man laeuft nicht durch den Baum)
    public static readonly Vector2[][] Glass =
    {
        new Vector2[] { new(4.350f, 1.350f), new(5.450f, 1.350f), new(5.450f, 1.750f), new(4.350f, 1.750f) },
        new Vector2[] { new(-5.400f, 2.350f), new(-5.000f, 2.350f), new(-5.000f, 2.750f), new(-5.400f, 2.750f) },
        new Vector2[] { new(4.700f, 12.550f), new(5.300f, 12.550f), new(5.300f, 12.950f), new(4.700f, 12.950f) },
        new Vector2[] { new(-12.050f, 12.350f), new(-11.150f, 12.350f), new(-11.150f, 12.750f), new(-12.050f, 12.750f) },
        new Vector2[] { new(-14.750f, -6.650f), new(-14.250f, -6.650f), new(-14.250f, -6.250f), new(-14.750f, -6.250f) },
        new Vector2[] { new(10.200f, -5.650f), new(11.800f, -5.650f), new(11.800f, -5.250f), new(10.200f, -5.250f) },
        new Vector2[] { new(2.200f, -12.850f), new(3.800f, -12.850f), new(3.800f, -12.450f), new(2.200f, -12.450f) },
        new Vector2[] { new(9.100f, -14.650f), new(9.900f, -14.650f), new(9.900f, -14.250f), new(9.100f, -14.250f) },
        new Vector2[] { new(17.400f, -18.250f), new(18.200f, -18.250f), new(18.200f, -17.850f), new(17.400f, -17.850f) },
        new Vector2[] { new(21.150f, 7.150f), new(21.850f, 7.150f), new(21.850f, 7.550f), new(21.150f, 7.550f) },
    };
}
