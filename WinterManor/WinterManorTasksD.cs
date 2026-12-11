// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Eigene Minispiele: Hollowmere Winter, Gruppe D (Auftrag CR, 11.12.): "Shoo the Crows". Apply schaltet den Baustein "crows"
// ein, wenn Atlas ihn kennt (sonst bleibt der alte Eintrag "moths" aus WinterManor.cs), und traegt die Bilder ein:
// Resources/wmanor/task_wm_crows_*.png (tools/winter_crows/make_images.py). Die ganze Aufgabe (im Spiel 20 Zaehlschritte)
// schliesst Atlas wie bei "moths" in einem Minispiel ab (AtlasMinigame.WholeTaskInOneGame).

using UnknownsAtlas;

namespace UnknownsColdCase;

internal static class WinterManorTasksD
{
    // Konsole der Aufgabe: Vogelscheuche mit Glockenpfosten im Brunnenhof (Atlas villa_consoles_9.png aus
    // tools/winter_crows/make_console.py). Die Kartendaten der grossen Hollowmere-Fassung kennen keine Weapons-Konsole;
    // ohne diesen Eintrag parkt Atlas sie ausserhalb der Karte und die Aufgabe ist nicht loesbar.
    public static readonly (string Key, int Atlas, int X, int Y, int W, int H, float PivotX, float PivotY) CrowsConsole =
        ("Weapons/WeaponConsole/0", 9, 0, 0, 312, 256, 0.5000f, 0.0234f);
    public static readonly UnityEngine.Vector2 CrowsConsoleAt = new(19.700f, -14.900f);

    internal static void Apply(AtlasMapDef d)
    {
        if (WinterTaskKit.Use(d, TaskTypes.ClearAsteroids, "crows", "Shoo the Crows"))
            foreach (var p in new[] { "scene", "glide", "flare", "sit", "flap", "scarecrow", "feeder", "post", "bell" })
                WinterTaskKit.Art(d, "crows", ($"task_crows_{p}.png", $"task_wm_crows_{p}.png"));
    }
}
