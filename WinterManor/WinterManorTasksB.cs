// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Eigene Minispiele: Hollowmere Winter, Gruppe B. Apply schaltet sie auf der Karte ein (WinterTaskKit.Use prueft, ob Atlas die Art kennt)
// und traegt Bilder und Texte ein.
//
//   Cold Snap (RestoreOxy)              hearth      zwei Kamine anheizen: Scheite, Streichholz, Blasebalg
//   Lights Out (FixLights)              darksearch  im Kerzenschein die verrusste Sicherung tauschen
//   The Ritual Freezes Over (Reactor)   seals       Eis von fuenf Siegeln reiben, zwei Stationen gleichzeitig
//   Snowed-In Radio (FixComms)          tuner       Antenne freiklopfen, dann die Stimme im Rauschen suchen
//   Chart the Winter Stars              dome        Himmel im Kuppelspalt verschieben, drei Hauptsterne antippen
//   Focus the Telescope                 scope       scharf stellen, dann den Kometen im Fadenkreuz halten
//   Sweep the Chimney                   sweep       Buerste in drei Zuegen den Schacht hoch
//   Open the Puzzle Box                 slidebox    vier Riegel in der richtigen Reihenfolge
//
// Bilder: Resources/wmanor/task_wm_<art>_<teil>.png (tools/wm_tasks_b/build_b.py). Der Baustein fragt task_<art>_<teil>.png,
// die Zuordnung unten leitet auf die Kartendatei um; fehlt eine Datei, zeichnet der Baustein eine schlichte Flaeche.

using UnknownsAtlas;

namespace UnknownsColdCase;

internal static class WinterManorTasksB
{
    // Teile je Baustein (Dateiname im Baustein ohne "task_<art>_" und ".png")
    private static readonly (TaskTypes Task, string Kind, string[] Parts)[] Games =
    {
        (TaskTypes.RestoreOxy, "hearth", new[] { "fireplace", "grate", "log", "basket", "matchbox", "strip", "match", "bellows", "flame" }),
        (TaskTypes.FixLights, "darksearch", new[] { "box", "fuse", "fuse_sooty", "spare_tray", "plate", "lever", "candle" }),
        (TaskTypes.ResetReactor, "seals", new[] { "circle", "seal", "ice" }),
        (TaskTypes.FixComms, "tuner", new[] { "antenna", "ice", "radio", "knob" }),
        (TaskTypes.ChartCourse, "dome", new[] { "dome", "card" }),
        (TaskTypes.StabilizeSteering, "scope", new[] { "ring", "comet", "sleigh", "knob" }),
        (TaskTypes.CleanO2Filter, "sweep", new[] { "shaft", "soot", "brush", "ash", "boot", "wishlist" }),
        (TaskTypes.UnlockManifolds, "slidebox", new[] { "box", "lid", "bolt", "figure" }),
    };

    internal static void Apply(AtlasMapDef d)
    {
        foreach (var (task, kind, parts) in Games)
        {
            if (!WinterTaskKit.Use(d, task, kind)) continue;
            foreach (var part in parts) d.TaskArt[$"{kind}:task_{kind}_{part}.png"] = $"task_wm_{kind}_{part}.png";
        }
        // Gravuren: die Runen der Karte (dieselben wie bei "Open the Puzzle Box" bisher)
        for (int i = 0; i < 5; i++) d.TaskArt[$"seals:task_seals_rune{i}.png"] = $"task_villa_rune{i * 2 + 1}.png";
        for (int i = 0; i < 4; i++) d.TaskArt[$"slidebox:task_slidebox_rune{i}.png"] = $"task_villa_rune{i * 2}.png";
        // Kerze und Kamin teilen sich die Flamme
        d.TaskArt["darksearch:task_darksearch_flame.png"] = "task_wm_hearth_flame.png";
    }
}
