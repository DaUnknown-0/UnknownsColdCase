// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Eigene Minispiele: Hollowmere Winter, Gruppe C. Apply schaltet sie auf der Karte ein (WinterTaskKit.Use prueft, ob Atlas die Art kennt)
// und traegt Bilder und Texte ein. Bilder: Resources/wmanor/task_wm_<art>_*.png (tools/wm_tasks_c/make_images.py).
// "warmup" (Warm-Up Check) ist kein eigenes Minispiel: Atlas kleidet das Scan-Minispiel des Spiels um, sobald der TaskArt-Eintrag
// "warmup:task_warmup_scene.png" steht; der Scan, den die anderen Spieler sehen, bleibt der des Spiels.
// Feinschliff 11.12.: je Minispiel ein Szenenbild (scene), Fuellbilder (fill, wet) und gezeichnete Teile (trivet, gloss, window,
// dial, needle). Generatorraum und Gewaechshaus teilen sich ein Bild (Shared).

using UnknownsAtlas;

namespace UnknownsColdCase;

internal static class WinterManorTasksC
{
    internal static void Apply(AtlasMapDef d)
    {
        if (WinterTaskKit.Use(d, TaskTypes.InspectSample, "recipe", "Mix the Mulled Wine"))
            Files(d, "recipe", "pot", "card", "ing0", "ing1", "ing2", "ladle", "spoon", "scene", "fill", "gloss", "trivet");
        if (WinterTaskKit.Use(d, TaskTypes.FuelEngines, "handpump", "Refuel the Generators"))
        {
            // der Generator-Schritt laeuft unter der Art "handpump" (Fabrik: ungerade Schritte), daher beide Bildsaetze dort
            Files(d, "handpump", "pump", "handle", "can", "ice", "scene");
            FilesFrom(d, "handpump", "funnel", "can", "generator", "funnel");
            Shared(d, "handpump", "funnel", "handpump_scene");
        }
        if (WinterTaskKit.Knows("funnel")) { Files(d, "funnel", "can", "generator", "funnel"); Shared(d, "funnel", "funnel", "handpump_scene"); }
        if (WinterTaskKit.Use(d, TaskTypes.FixShower, "measure", "Water the Winter Plants"))
            Files(d, "measure", "tap", "can", "pot", "plant0", "plant1", "plant2", "scene", "window", "wet");
        if (WinterTaskKit.Use(d, TaskTypes.PickUpTowels, "snap", "Feed the Plant"))
        {
            Files(d, "snap", "stem", "head_open", "head_shut", "tongs", "meat", "plate");
            Shared(d, "snap", "snap", "measure_scene");
        }
        if (WinterTaskKit.Use(d, TaskTypes.CleanToilet, "chestnuts", "Roast Chestnuts"))
            Files(d, "chestnuts", "fire", "pan", "raw", "open", "burnt", "bowl", "scene");
        // "Tune the Generator" hat auf dieser Karte zwei Traeger (geliehenes PutAwayPistols und AlignEngineOutput)
        bool pull = WinterTaskKit.Use(d, TaskTypes.PutAwayPistols, "pullstart", "Tune the Generator");
        pull |= WinterTaskKit.Use(d, TaskTypes.AlignEngineOutput, "pullstart", "Tune the Generator");
        if (pull)
        {
            Files(d, "pullstart", "engine", "grip", "choke", "gauge", "lever", "dial", "needle");
            Shared(d, "pullstart", "pullstart", "handpump_scene");
        }
        if (WinterTaskKit.Use(d, TaskTypes.PolishRuby, "orders", "Grab Hot Cocoa"))
            Files(d, "orders", "dispenser", "lever", "cup", "top0", "top1", "top2", "slip", "tray", "scene", "fill");
        // Light the Advent Candles: der Welt-Effekt (TaskFx in WinterManor.cs) bleibt unveraendert
        if (WinterTaskKit.Use(d, TaskTypes.PrimeShields, "matchlight", "Light the Advent Candles"))
            Files(d, "matchlight", "wreath", "candle", "box", "match", "flame", "scene");
        // Warm-Up Check: Kleid fuer das Scan-Minispiel des Spiels (Atlas ab dem Stand mit WmWarmupSkin; aelteres Atlas
        // liest den Eintrag nicht)
        if (typeof(AtlasMapDef).Assembly.GetType("UnknownsAtlas.WmWarmupSkin") != null)
            Files(d, "warmup", "scene", "frost");
    }

    /// <summary>"kind:task_&lt;src&gt;_&lt;teil&gt;.png" -> "task_wm_&lt;src&gt;_&lt;teil&gt;.png"; src ist der Bildsatz (bei "handpump" auch "funnel").</summary>
    private static void Files(AtlasMapDef d, string kind, params string[] parts) => FilesFrom(d, kind, kind, parts);

    /// <summary>Szenenbild, das sich mehrere Minispiele teilen: "kind:task_&lt;src&gt;_scene.png" -> "task_wm_&lt;file&gt;.png".</summary>
    private static void Shared(AtlasMapDef d, string kind, string src, string file) =>
        WinterTaskKit.Art(d, kind, ($"task_{src}_scene.png", $"task_wm_{file}.png"));

    private static void FilesFrom(AtlasMapDef d, string kind, string src, params string[] parts)
    {
        foreach (var p in parts) WinterTaskKit.Art(d, kind, ($"task_{src}_{p}.png", $"task_wm_{src}_{p}.png"));
    }
}
