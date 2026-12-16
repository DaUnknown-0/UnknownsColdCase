// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AUTOMATISCH ERZEUGT von tools/winter_xmas.py - NICHT VON HAND AENDERN.
// Weihnachtsdeko fuer Hollowmere im Winter: Atlas villa_props_11.png, Eintraege wie WinterManorData.Props.

using UnityEngine;

namespace UnknownsColdCase;

internal static class WinterManorXmas
{
    public static readonly (string Kind, int Atlas, int X, int Y, int W, int H, float WorldX, float WorldY, float BaseY, float FootX0, float FootX1)[] Props =
    {
        ("xmas_baum", 11, 162, 573, 338, 451, 2.344f, 1.781f, 1.900f, 2.462f, 4.338f),
        ("xmas_geschenke", 11, 983, 901, 157, 123, 3.409f, 1.281f, 1.400f, 3.528f, 4.272f),
        ("xmas_nussknacker", 11, 1349, 717, 135, 307, -4.922f, 2.281f, 2.400f, -4.803f, -4.197f),
        ("xmas_baum_klein", 11, 504, 765, 201, 259, -3.628f, 12.881f, 13.000f, -3.509f, -2.491f),
        ("xmas_adventskranz", 11, 0, 845, 158, 179, -14.994f, -6.719f, -6.600f, -14.875f, -14.125f),
        ("xmas_festtafel", 11, 709, 805, 270, 219, 10.156f, -5.719f, -5.600f, 10.275f, 11.725f),
        ("xmas_geschenke", 11, 983, 901, 157, 123, 9.909f, 2.981f, 3.100f, 10.028f, 10.772f),
        ("xmas_holzkiste", 11, 1144, 853, 201, 171, 15.772f, -1.719f, -1.600f, 15.891f, 16.909f),
        ("xmas_schlitten", 11, 364, 342, 329, 227, 1.972f, -12.919f, -12.800f, 2.091f, 3.909f),
        ("xmas_rentier_a", 11, 1488, 749, 220, 275, 8.812f, -14.719f, -14.600f, 8.931f, 10.069f),
        ("xmas_rentier_b", 11, 0, 310, 360, 259, 16.675f, -18.319f, -18.200f, 16.794f, 18.806f),
        ("xmas_schneemann", 11, 697, 262, 254, 307, 20.706f, 7.081f, 7.200f, 20.825f, 22.175f),
        ("herd", 11, 955, 257, 352, 312, -16.500f, 12.585f, 12.650f, -16.390f, -14.410f),
    };

    // Konsole von "Bake Cookies" am Lebkuchentisch (Atlas villa_consoles_8.png) und ihr Platz
    public static readonly (string Key, int Atlas, int X, int Y, int W, int H, float PivotX, float PivotY) BakeConsole =
        ("LowerEngine/MakeBurger/0", 8, 0, 61, 228, 195, 0.5000f, 0.0974f);
    public static readonly Vector2 BakeConsoleAt = new(-11.500f, 12.000f);

    // Glas-Sperren am Fuss der grossen Stuecke (man laeuft nicht durch den Baum)
    public static readonly Vector2[][] Glass =
    {
        new Vector2[] { new(2.850f, 1.850f), new(3.950f, 1.850f), new(3.950f, 2.250f), new(2.850f, 2.250f) },
        new Vector2[] { new(3.550f, 1.350f), new(4.250f, 1.350f), new(4.250f, 1.750f), new(3.550f, 1.750f) },
        new Vector2[] { new(-4.700f, 2.350f), new(-4.300f, 2.350f), new(-4.300f, 2.750f), new(-4.700f, 2.750f) },
        new Vector2[] { new(-3.300f, 12.950f), new(-2.700f, 12.950f), new(-2.700f, 13.350f), new(-3.300f, 13.350f) },
        new Vector2[] { new(-14.750f, -6.650f), new(-14.250f, -6.650f), new(-14.250f, -6.250f), new(-14.750f, -6.250f) },
        new Vector2[] { new(10.200f, -5.650f), new(11.800f, -5.650f), new(11.800f, -5.250f), new(10.200f, -5.250f) },
        new Vector2[] { new(10.050f, 3.050f), new(10.750f, 3.050f), new(10.750f, 3.450f), new(10.050f, 3.450f) },
        new Vector2[] { new(15.930f, -1.600f), new(16.870f, -1.600f), new(16.870f, -1.100f), new(15.930f, -1.100f) },
        new Vector2[] { new(2.200f, -12.850f), new(3.800f, -12.850f), new(3.800f, -12.450f), new(2.200f, -12.450f) },
        new Vector2[] { new(9.100f, -14.650f), new(9.900f, -14.650f), new(9.900f, -14.250f), new(9.100f, -14.250f) },
        new Vector2[] { new(17.400f, -18.250f), new(18.200f, -18.250f), new(18.200f, -17.850f), new(17.400f, -17.850f) },
        new Vector2[] { new(21.150f, 7.150f), new(21.850f, 7.150f), new(21.850f, 7.550f), new(21.150f, 7.550f) },
        new Vector2[] { new(-16.390f, 12.650f), new(-14.410f, 12.650f), new(-14.410f, 13.250f), new(-16.390f, 13.250f) },
    };
}
