// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Eigene Minispiele: Glacier Lodge, Gruppe C (11.12.). Neun Aufgaben, die bisher auf alten Bausteinen aus map.json (customTasks)
// oder auf dem Minispiel des Spiels liefen, bekommen Bausteine aus Hollowmere Winter (Unknown's Atlas, AtlasManorA/B/C_*.cs)
// in einem eigenen Kleid: Bilder und Texte der Berghuette statt des Herrenhauses. Die Bausteine selbst bleiben unveraendert.
// WinterTaskKit.Use prueft, ob das installierte Atlas die Art kennt; sonst bleibt der bisherige Eintrag aus map.json stehen.
// Bilder: Resources/maps/glacier/task_glacier_<art>_<teil>.png (tools/glacier_tasks_c/make_images.py: H3-Rohbilder in
// _rework/winter/roh/GD, dazu Kopien der Hollowmere-Teile, die auch zur Huette passen, und Umfaerbungen). Die Karte laedt nur
// aus ihrem eigenen Paket, deshalb steht jeder Teil als Glacier-Datei da. Szenen, die es auf der Karte schon gibt, werden
// ohne Kopie zugeordnet (Generator: Schuppenwand des Holzplatzes, Muell: Huette der Bergwacht).

using UnknownsAtlas;

namespace UnknownsColdCase;

internal static class GlacierTasksC
{
    private static readonly string[] PatchRooms =
        { "Weapons", "Shields", "LifeSupp", "Nav", "Security", "Comms", "UpperEngine", "LowerEngine" };

    internal static void Apply(AtlasMapDef d)
    {
        // Tune the Generator (Generator Hut): Notstromaggregat im Schnee vor der Schuppenwand
        if (WinterTaskKit.Use(d, TaskTypes.CalibrateDistributor, "pullstart", "Tune the Generator"))
        {
            Own(d, "pullstart", "engine", "grip", "choke", "gauge", "lever", "dial", "needle");
            WinterTaskKit.Art(d, "pullstart", ("task_pullstart_scene.png", "task_glacier_chop_scene.png"));
        }

        // Route the Power: Stecktafel im Generatorhaus, Ziele sind die Raeume der Huette (Raumbilder aus Glacier-Teilen)
        if (WinterTaskKit.Use(d, TaskTypes.DivertPower, "patchboard", "Route the Power"))
        {
            Own(d, "patchboard", "board", "jack", "plug", "card", "lever", "plate");
            foreach (var s in PatchRooms)
                WinterTaskKit.Art(d, "patchboard", ($"task_patchboard_icon_{s}.png", $"task_glacier_patchboard_icon_{s}.png"));
        }

        // Light the Slope Torches: vier Wachsfackeln im Schneewall auf der naechtlichen Piste (TaskFx der Karte bleibt)
        if (WinterTaskKit.Use(d, TaskTypes.PrimeShields, "matchlight", "Light the Slope Torches"))
        {
            Own(d, "matchlight", "wreath", "candle", "box", "match", "flame", "scene");
            WinterTaskKit.Text(d, "matchlight", ("ALL FOUR ARE BURNING", "ALL FOUR TORCHES BURN"));
        }

        // Take Out the Trash: Huettenmuell in den Muellsack, dann der Sack in die Tonne im Schnee
        if (WinterTaskKit.Use(d, TaskTypes.EmptyGarbage, "sack", "Take Out the Trash"))
        {
            Own(d, "sack", "open", "closed", "item0", "item1", "item2", "item3", "item4", "chute");
            WinterTaskKit.Art(d, "sack", ("task_sack_scene.png", "task_glacier_siren_scene.png"));
            WinterTaskKit.Text(d, "sack", ("PUT THE PAPER IN THE SACK", "PUT THE TRASH IN THE BAG"), ("SACK TIED", "BAG TIED"),
                ("HEAVE!", "INTO THE BIN!"));
        }

        // Brew the Rescue Tea (Mountain Rescue): Beerensirup, Orangensaft und Zimt in die Kanne, ziehen lassen, Farbe pruefen
        if (WinterTaskKit.Use(d, TaskTypes.InspectSample, "recipe", "Brew the Rescue Tea"))
        {
            Own(d, "recipe", "pot", "card", "ing0", "ing1", "ing2", "ladle", "spoon", "scene", "fill", "gloss", "trivet");
            WinterTaskKit.Text(d, "recipe", ("PERFECT BATCH", "PERFECT BREW"), ("MATCH THE SAMPLE", "MATCH THE TEA COLOUR"));
        }

        // See the Rescue Team: Kleid ueber dem Scan des Spiels (Rettungsdecke, Waermelampe); nur mit Atlas ab WmWarmupSkin
        if (typeof(AtlasMapDef).Assembly.GetType("UnknownsAtlas.WmWarmupSkin") != null)
            Own(d, "warmup", "scene", "frost");

        // Blackout: Sicherungskasten der Lodge im Dunkeln; Kerzenflamme wie am Lagerfeuer
        if (WinterTaskKit.Use(d, TaskTypes.FixLights, "darksearch"))
        {
            Own(d, "darksearch", "box", "fuse", "fuse_sooty", "spare_tray", "plate", "lever", "candle");
            WinterTaskKit.Art(d, "darksearch", ("task_darksearch_flame.png", "task_glacier_stickroast_flame.png"));
        }

        // Frozen Antenna: vereiste Antenne freiklopfen, dann am Funkgeraet der Bergwacht die Stimme suchen
        if (WinterTaskKit.Use(d, TaskTypes.FixComms, "tuner"))
            Own(d, "tuner", "antenna", "ice", "radio", "knob");

        // Aim the Telescope (Summit Station): Fernrohr auf der Terrasse, Komet im Fadenkreuz halten
        if (WinterTaskKit.Use(d, TaskTypes.ChartCourse, "scope", "Aim the Telescope"))
            Own(d, "scope", "ring", "comet", "sleigh", "knob");
    }

    /// <summary>Bilder: "kind:task_&lt;kind&gt;_&lt;teil&gt;.png" -> task_glacier_&lt;kind&gt;_&lt;teil&gt;.png (Resources/maps/glacier).</summary>
    private static void Own(AtlasMapDef d, string kind, params string[] parts)
    {
        foreach (var p in parts) WinterTaskKit.Art(d, kind, ($"task_{kind}_{p}.png", $"task_glacier_{kind}_{p}.png"));
    }
}
