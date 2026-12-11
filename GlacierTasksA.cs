// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Eigene Minispiele: Glacier Lodge, Gruppe A. Apply schaltet sie auf der Karte ein (WinterTaskKit.Use prueft, ob Atlas die Art kennt)
// und traegt Bilder und Texte ein.
// Die Bilder liegen als Resources/maps/glacier/task_glacier_<art>_<teil>.png; erzeugt mit tools/glacier_tasks_a (Prompts,
// Rohbilder in _rework/winter/roh/GA, bau_bilder.py schneidet und passt sie ein). Kennt das installierte Atlas eine Art nicht,
// bleibt der bisherige Baustein aus map.json (customTasks) stehen.

using UnknownsAtlas;

namespace UnknownsColdCase;

internal static class GlacierTasksA
{
    internal static void Apply(AtlasMapDef d)
    {
        if (WinterTaskKit.Use(d, TaskTypes.SwipeCard, "skipass", "Validate the Ski Pass"))
            Own(d, "skipass", "reader", "card", "post", "arm", "scene");

        if (WinterTaskKit.Use(d, TaskTypes.UnlockManifolds, "cablebrake", "Release the Cable Brakes"))
            Own(d, "cablebrake", "caliper", "open", "lever", "base", "scene");

        if (WinterTaskKit.Use(d, TaskTypes.StartReactor, "geartrain", "Restart the Lift"))
        {
            Own(d, "geartrain", "plate", "gear0", "gear1", "gear2", "button", "pulley");
            // kleine Gondeln am Seil: das Bild der Gondel aus "swing" (Feinschliff 11.12.)
            WinterTaskKit.Art(d, "geartrain", ("task_geartrain_cabin.png", "task_glacier_swing_cabin.png"));
        }

        if (WinterTaskKit.Use(d, TaskTypes.StabilizeSteering, "swing", "Steady the Gondola"))
            Own(d, "swing", "sky", "cabin");

        if (WinterTaskKit.Use(d, TaskTypes.ClearAsteroids, "snowcannon", "Fire the Snow Cannons"))
            Own(d, "snowcannon", "slope", "base", "barrel", "patch", "snow");

        if (WinterTaskKit.Use(d, TaskTypes.CleanO2Filter, "shovel", "Clear the Snow Grates"))
            Own(d, "shovel", "grate", "pile", "shovel", "steam");

        if (WinterTaskKit.Use(d, TaskTypes.ResetReactor, "brakewheel", "Runaway Gondola"))
            Own(d, "brakewheel", "wheel", "gauge", "scene");

        if (WinterTaskKit.Use(d, TaskTypes.RestoreOxy, "siren", "Avalanche Warning"))
            Own(d, "siren", "body", "crank", "lever", "scene");

        if (WinterTaskKit.Use(d, TaskTypes.FixWiring, "thaw", "Thaw the Junction Boxes"))
            Own(d, "thaw", "box", "switch", "gun", "ice");

        if (WinterTaskKit.Use(d, TaskTypes.PolishRuby, "windgauge", "Free the Wind Gauge"))
            Own(d, "windgauge", "cup", "hub", "ice", "crack", "vane", "mast", "scene");
    }

    /// <summary>Bilder eines Bausteins: task_&lt;art&gt;_&lt;teil&gt;.png -> task_glacier_&lt;art&gt;_&lt;teil&gt;.png (Resources/maps/glacier).</summary>
    private static void Own(AtlasMapDef d, string kind, params string[] parts)
    {
        foreach (var p in parts) WinterTaskKit.Art(d, kind, ($"task_{kind}_{p}.png", $"task_glacier_{kind}_{p}.png"));
    }
}
